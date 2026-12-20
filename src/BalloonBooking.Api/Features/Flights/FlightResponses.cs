using BalloonBooking.Api.Data.Entities;

namespace BalloonBooking.Api.Features.Flights;

/// <summary>A flight in a balloon's list: enough to compare and pick one.</summary>
public record FlightSummaryResponse(
    int Id,
    string Title,
    decimal Price,
    PricingMode PricingMode,
    int MinPassengers,
    int MaxPassengers,
    FlightType FlightType,
    FlightSeasonResponse? Season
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
