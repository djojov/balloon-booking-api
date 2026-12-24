using BalloonBooking.Api.Data.Entities;

namespace BalloonBooking.Api.Features.Flights;

/// <summary>
/// A flight in a balloon's list: enough to compare and pick one.
/// Availability is null when the request had no date and group size to check.
/// </summary>
public record FlightSummaryResponse(
    int Id,
    string Title,
    decimal Price,
    PricingMode PricingMode,
    int MinPassengers,
    int MaxPassengers,
    FlightType FlightType,
    FlightSeasonResponse? Season,
    FlightAvailabilityResponse? Availability
);

/// <summary>Full details of a single flight.</summary>
public record FlightDetailsResponse(
    int Id,
    int BalloonId,
    string Title,
    string? Description,
    decimal Price,
    PricingMode PricingMode,
    int MinPassengers,
    int MaxPassengers,
    FlightType FlightType,
    FlightSeasonResponse? Season
);

/// <summary>A yearly season; wraps over New Year when Start is after End (e.g. Dec 1 -> Feb 28).</summary>
public record FlightSeasonResponse(MonthDayResponse Start, MonthDayResponse End);

public record MonthDayResponse(int Month, int Day);

/// <summary>Whether a flight can be booked for the requested date and group size, and if not, every reason why.</summary>
public record FlightAvailabilityResponse(List<UnavailabilityReason> Reasons)
{
    // Derived, so it can never contradict the reasons.
    public bool IsAvailable => Reasons.Count == 0;
}

/// <summary>Why a flight can't be booked for the requested date and group size.</summary>
public enum UnavailabilityReason
{
    PilotDayOff,
    AlreadyBooked,
    OutOfSeason,
    GroupTooSmall,
    GroupTooLarge,
}
