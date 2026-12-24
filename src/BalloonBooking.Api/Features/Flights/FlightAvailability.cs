namespace BalloonBooking.Api.Features.Flights;

/// <summary>
/// The availability rules. No database access: the caller looks up the facts, this class decides.
/// </summary>
public static class FlightAvailability
{
    /// <summary>Returns every reason the flight can't be booked; an empty list means it's available.</summary>
    /// <param name="season">Null for regular flights, which run all year.</param>
    /// <param name="isPilotDayOff">The balloon's pilot has a day off on the date.</param>
    /// <param name="isAlreadyBooked">The balloon has an active booking on the date, for any of its flights.</param>
    public static List<UnavailabilityReason> GetUnavailabilityReasons(
        int minPassengers,
        int maxPassengers,
        FlightSeasonResponse? season,
        DateOnly date,
        int passengers,
        bool isPilotDayOff,
        bool isAlreadyBooked)
    {
        var reasons = new List<UnavailabilityReason>();

        if (isPilotDayOff)
        {
            reasons.Add(UnavailabilityReason.PilotDayOff);
        }

        if (isAlreadyBooked)
        {
            reasons.Add(UnavailabilityReason.AlreadyBooked);
        }

        if (season is not null && !IsInSeason(season, date))
        {
            reasons.Add(UnavailabilityReason.OutOfSeason);
        }

        if (passengers < minPassengers)
        {
            reasons.Add(UnavailabilityReason.GroupTooSmall);
        }

        if (passengers > maxPassengers)
        {
            reasons.Add(UnavailabilityReason.GroupTooLarge);
        }

        return reasons;
    }

    // Both boundary days are part of the season. Tuples compare the month first, then the day.
    private static bool IsInSeason(FlightSeasonResponse season, DateOnly date)
    {
        var day = (date.Month, date.Day);
        var start = (season.Start.Month, season.Start.Day);
        var end = (season.End.Month, season.End.Day);

        var isAfterStart = day.CompareTo(start) >= 0;
        var isBeforeEnd = day.CompareTo(end) <= 0;

        // Jun 1 -> Jul 31: the date must satisfy both sides.
        // Dec 1 -> Feb 28 wraps over New Year: either side is enough.
        return start.CompareTo(end) <= 0
            ? isAfterStart && isBeforeEnd
            : isAfterStart || isBeforeEnd;
    }
}
