using BalloonBooking.Api.Data.Entities;

namespace BalloonBooking.Api.Features.Payments;

/// <summary>Status is "pending" while the provider's result is unknown: repeat the request with the same key.</summary>
public record PaymentResponse(
    int Id,
    int BookingId,
    decimal Amount,
    PaymentStatus Status,
    BookingStatus BookingStatus
);

/// <summary>Why a payment didn't go through. Sent as "code" in the error response.</summary>
public enum PaymentProblem
{
    CardDeclined,

    /// <summary>The provider refused the request itself, e.g. an invalid token.</summary>
    PaymentRefused,

    IdempotencyKeyReused,
    BookingExpired,
    BookingCancelled,
    AlreadyPaid,

    /// <summary>Another payment of this booking has no known result yet.</summary>
    PaymentInProgress,

    /// <summary>The card was charged, but the hold had ended and someone else got the day.</summary>
    DayLost,
}
