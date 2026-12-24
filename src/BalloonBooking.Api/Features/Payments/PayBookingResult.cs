namespace BalloonBooking.Api.Features.Payments;

/// <summary>The possible outcomes of paying for a booking; the endpoint picks the status codes.</summary>
public abstract record PayBookingResult
{
    public sealed record Paid(PaymentResponse Payment) : PayBookingResult;

    public sealed record ResultUnknown(PaymentResponse Payment) : PayBookingResult;

    public sealed record BookingNotFound : PayBookingResult;

    public sealed record Rejected(PaymentProblem Problem) : PayBookingResult;
}
