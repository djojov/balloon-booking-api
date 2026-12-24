using BalloonBooking.Api.Data.Entities;

namespace BalloonBooking.Api.Features.Bookings;

/// <summary>
/// A booking, without the customer's name, email or phone: ids are sequential and there is
/// no authentication, so anyone could read them.
/// </summary>
public record BookingResponse(
    int Id,
    int FlightId,
    DateOnly FlightDate,
    int Passengers,
    decimal TotalPrice,
    BookingStatus Status,
    DateTime? ExpiresAt
);
