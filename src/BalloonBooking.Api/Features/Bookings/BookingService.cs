using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Entities;
using BalloonBooking.Api.Features.Flights;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace BalloonBooking.Api.Features.Bookings;

/// <summary>The booking logic. Knows nothing about HTTP; the endpoint maps results to status codes.</summary>
public class BookingService(AppDbContext dbContext, TimeProvider timeProvider, IOptions<BookingOptions> options)
{
    // The partial unique index: one pending or confirmed booking per balloon per day.
    private const string BalloonDayIndex = "ix_bookings_balloon_id_flight_date";

    public async Task<CreateBookingResult> CreateAsync(CreateBookingRequest request, CancellationToken ct)
    {
        // Required by validation, so never null here.
        var flightId = request.FlightId!.Value;
        var flightDate = request.FlightDate!.Value;
        var passengers = request.Passengers!.Value;

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var flight = await dbContext.Flights
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == flightId, ct);

        if (flight is null)
        {
            return new CreateBookingResult.FlightNotFound();
        }

        var balloonDay = await BalloonDay.GetAsync(dbContext, flight.BalloonId, flightDate, now, ct);

        var reasons = FlightAvailability.GetUnavailabilityReasons(
            minPassengers: flight.MinPassengers,
            maxPassengers: flight.MaxPassengers,
            season: GetSeason(flight),
            date: flightDate,
            passengers: passengers,
            isPilotDayOff: balloonDay.IsPilotDayOff,
            isAlreadyBooked: balloonDay.IsAlreadyBooked);

        if (reasons.Count > 0)
        {
            return new CreateBookingResult.Unavailable(reasons);
        }

        // All or nothing: disposing without a commit rolls everything back.
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        await ExpireOldHoldsAsync(flight.BalloonId, flightDate, now, ct);

        var booking = new Booking
        {
            CustomerId = await GetOrCreateCustomerIdAsync(request, now, ct),
            FlightId = flight.Id,
            BalloonId = flight.BalloonId,
            FlightDate = flightDate,
            Passengers = passengers,
            TotalPrice = BookingPrice.Calculate(flight.Price, flight.PricingMode, passengers),
            ContactFirstName = request.FirstName.Trim(),
            ContactLastName = request.LastName.Trim(),
            ContactPhoneNumber = request.PhoneNumber.Trim(),
            Status = BookingStatus.Pending,
            ExpiresAt = now.AddMinutes(options.Value.HoldMinutes),
        };

        dbContext.Bookings.Add(booking);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        // Someone else took the day after our availability check. The index is what
        // actually prevents a double booking; the check above only gives early, complete reasons.
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: BalloonDayIndex,
        })
        {
            return new CreateBookingResult.Unavailable([UnavailabilityReason.AlreadyBooked]);
        }

        await transaction.CommitAsync(ct);

        return new CreateBookingResult.Created(new BookingResponse(
            booking.Id,
            booking.FlightId,
            booking.FlightDate,
            booking.Passengers,
            booking.TotalPrice,
            booking.Status,
            booking.ExpiresAt));
    }

    // The index can't look at the clock: an expired hold blocks the day until its status changes.
    private Task ExpireOldHoldsAsync(int balloonId, DateOnly flightDate, DateTime now, CancellationToken ct) =>
        dbContext.Bookings
            .Where(b => b.BalloonId == balloonId
                && b.FlightDate == flightDate
                && b.Status == BookingStatus.Pending
                && b.ExpiresAt <= now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(b => b.Status, BookingStatus.Expired)
                .SetProperty(b => b.UpdatedAt, now), ct); // ExecuteUpdate bypasses the automatic timestamps

    // Raw SQL because EF has no "insert if missing". Two first bookings with the same email at
    // the same time would both see no customer, and the second insert would fail on the unique email.
    private async Task<int> GetOrCreateCustomerIdAsync(CreateBookingRequest request, DateTime now, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        // The interpolated values are sent as parameters, not pasted into the SQL.
        await dbContext.Database.ExecuteSqlAsync($"""
            INSERT INTO customers (first_name, last_name, email, phone_number, created_at, updated_at)
            VALUES ({request.FirstName.Trim()}, {request.LastName.Trim()}, {email}, {request.PhoneNumber.Trim()}, {now}, {now})
            ON CONFLICT (email) DO NOTHING
            """, ct);

        return await dbContext.Customers
            .Where(c => c.Email == email)
            .Select(c => c.Id)
            .SingleAsync(ct);
    }

    private static FlightSeasonResponse? GetSeason(Flight flight) =>
        flight is
        {
            SeasonStartMonth: { } startMonth, SeasonStartDay: { } startDay,
            SeasonEndMonth: { } endMonth, SeasonEndDay: { } endDay,
        }
            ? new FlightSeasonResponse(new MonthDayResponse(startMonth, startDay), new MonthDayResponse(endMonth, endDay))
            : null;
}
