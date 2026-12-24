using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace BalloonBooking.Api.Features.Flights;

/// <summary>
/// The database facts behind the availability rules, the same for every flight of a balloon on a day.
/// Shared by the flight list and booking creation, so both agree on what blocks a day.
/// </summary>
public record BalloonDay(bool IsPilotDayOff, bool IsAlreadyBooked)
{
    public static Task<BalloonDay> GetAsync(
        AppDbContext dbContext, int balloonId, DateOnly date, DateTime now, CancellationToken ct) =>
        dbContext.Balloons
            .Where(b => b.Id == balloonId)
            .Select(b => new BalloonDay(
                b.Pilot.DaysOff.Any(d => d.DayOff == date),
                // An expired hold can still be marked pending, so its deadline is checked too.
                dbContext.Bookings.Any(k =>
                    k.BalloonId == b.Id
                    && k.FlightDate == date
                    && (k.Status == BookingStatus.Confirmed
                        || (k.Status == BookingStatus.Pending && k.ExpiresAt > now)))))
            .SingleAsync(ct);
}
