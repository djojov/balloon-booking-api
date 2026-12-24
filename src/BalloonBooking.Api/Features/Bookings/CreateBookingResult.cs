using BalloonBooking.Api.Features.Flights;

namespace BalloonBooking.Api.Features.Bookings;

/// <summary>
/// The possible outcomes of creating a booking. Expected outcomes are returned, not thrown;
/// the endpoint decides which status code each one gets.
/// </summary>
public abstract record CreateBookingResult
{
    public sealed record Created(BookingResponse Booking) : CreateBookingResult;

    public sealed record FlightNotFound : CreateBookingResult;

    public sealed record Unavailable(List<UnavailabilityReason> Reasons) : CreateBookingResult;
}
