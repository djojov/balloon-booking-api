using System.ComponentModel;
using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BalloonBooking.Api.Features.Flights;

public static class FlightEndpoints
{
    public static void MapFlightEndpoints(this IEndpointRouteBuilder app)
    {
        // Shallow nesting: the list is scoped to its balloon, a single flight has its own URL.
        var balloonFlights = app.MapGroup("/balloons/{balloonId:int}/flights").WithTags("Flights");

        balloonFlights.MapGet("/", GetBalloonFlights)
            .WithName("GetBalloonFlights");

        var flights = app.MapGroup("/flights").WithTags("Flights");

        flights.MapGet("/{flightId:int}", GetFlight)
            .WithName("GetFlight");
    }

    private static async Task<Results<Ok<List<FlightSummaryResponse>>, NotFound, ValidationProblem>> GetBalloonFlights(
        int balloonId,
        [Description("Day to fly (yyyy-MM-dd), today or later. Requires passengers.")] DateOnly? date,
        [Description("Group size, at least 1. Requires date.")] int? passengers,
        AppDbContext dbContext, TimeProvider timeProvider, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        var errors = ValidateAvailabilityQuery(date, passengers, today: DateOnly.FromDateTime(now));
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        // Separate check: a balloon without flights gives [], an unknown balloon gives 404.
        if (!await dbContext.Balloons.AnyAsync(b => b.Id == balloonId, ct))
        {
            return TypedResults.NotFound();
        }

        var flights = await dbContext.Flights
            .Where(f => f.BalloonId == balloonId)
            .OrderBy(f => f.Id)
            .Select(f => new FlightSummaryResponse(
                f.Id,
                f.Title,
                f.Price,
                f.PricingMode,
                f.MinPassengers,
                f.MaxPassengers,
                f.FlightType,
                f.SeasonStartMonth.HasValue && f.SeasonStartDay.HasValue && f.SeasonEndMonth.HasValue && f.SeasonEndDay.HasValue
                    ? new FlightSeasonResponse(
                        new MonthDayResponse(f.SeasonStartMonth.Value, f.SeasonStartDay.Value),
                        new MonthDayResponse(f.SeasonEndMonth.Value, f.SeasonEndDay.Value))
                    : null,
                null)) // availability: C# rules, filled in below
            .ToListAsync(ct);

        // No date and group size: a plain list, availability stays null.
        if (date is not { } flightDate || passengers is not { } groupSize)
        {
            return TypedResults.Ok(flights);
        }

        // The same for every flight of the balloon, so looked up once.
        var balloonDay = await dbContext.Balloons
            .Where(b => b.Id == balloonId)
            .Select(b => new
            {
                IsPilotDayOff = b.Pilot.DaysOff.Any(d => d.DayOff == flightDate),
                // An expired hold can still be marked pending, so its deadline is checked too.
                IsAlreadyBooked = dbContext.Bookings.Any(k =>
                    k.BalloonId == b.Id
                    && k.FlightDate == flightDate
                    && (k.Status == BookingStatus.Confirmed
                        || (k.Status == BookingStatus.Pending && k.ExpiresAt > now))),
            })
            .SingleAsync(ct);

        var checkedFlights = flights
            .Select(f => f with
            {
                Availability = new FlightAvailabilityResponse(FlightAvailability.GetUnavailabilityReasons(
                    minPassengers: f.MinPassengers,
                    maxPassengers: f.MaxPassengers,
                    season: f.Season,
                    date: flightDate,
                    passengers: groupSize,
                    isPilotDayOff: balloonDay.IsPilotDayOff,
                    isAlreadyBooked: balloonDay.IsAlreadyBooked)),
            })
            .ToList();

        return TypedResults.Ok(checkedFlights);
    }

    // Date and passengers go together: both or neither.
    private static Dictionary<string, string[]> ValidateAvailabilityQuery(
        DateOnly? date, int? passengers, DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();

        if (date is null && passengers is not null)
        {
            errors["date"] = ["Date is required when passengers is set."];
        }
        else if (date < today)
        {
            errors["date"] = ["Date can't be in the past."];
        }

        if (passengers is null && date is not null)
        {
            errors["passengers"] = ["Passengers is required when date is set."];
        }
        else if (passengers < 1)
        {
            errors["passengers"] = ["Passengers must be at least 1."];
        }

        return errors;
    }

    private static async Task<Results<Ok<FlightDetailsResponse>, NotFound>> GetFlight(
        int flightId, AppDbContext dbContext, CancellationToken ct)
    {
        var flight = await dbContext.Flights
            .Where(f => f.Id == flightId)
            .Select(f => new FlightDetailsResponse(
                f.Id,
                f.BalloonId,
                f.Title,
                f.Description,
                f.Price,
                f.PricingMode,
                f.MinPassengers,
                f.MaxPassengers,
                f.FlightType,
                f.SeasonStartMonth.HasValue && f.SeasonStartDay.HasValue && f.SeasonEndMonth.HasValue && f.SeasonEndDay.HasValue
                    ? new FlightSeasonResponse(
                        new MonthDayResponse(f.SeasonStartMonth.Value, f.SeasonStartDay.Value),
                        new MonthDayResponse(f.SeasonEndMonth.Value, f.SeasonEndDay.Value))
                    : null))
            .FirstOrDefaultAsync(ct);

        return flight is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(flight);
    }
}
