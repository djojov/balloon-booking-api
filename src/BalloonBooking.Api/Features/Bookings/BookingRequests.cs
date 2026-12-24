using System.ComponentModel.DataAnnotations;
using BalloonBooking.Api.Validation;

namespace BalloonBooking.Api.Features.Bookings;

/// <summary>
/// Validated by the built-in minimal API validation before the endpoint runs.
/// Value types are nullable so a missing one is reported as required; as a plain int or
/// DateOnly it would silently become 0 or 0001-01-01.
/// </summary>
public record CreateBookingRequest(
    [Required] int? FlightId,
    [Required, NotInPast] DateOnly? FlightDate,
    [Required, Range(1, int.MaxValue, ErrorMessage = "Passengers must be at least 1.")] int? Passengers,
    [Required, StringLength(100)] string FirstName,
    [Required, StringLength(100)] string LastName,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, Phone, StringLength(32)] string PhoneNumber
);
