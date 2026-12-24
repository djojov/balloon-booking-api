using BalloonBooking.Api.Data;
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

    private static async Task<Results<Ok<List<FlightSummaryResponse>>, NotFound>> GetBalloonFlights(
        int balloonId, AppDbContext dbContext, CancellationToken ct)
    {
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
                null)) // availability: not checked yet
            .ToListAsync(ct);

        return TypedResults.Ok(flights);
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
