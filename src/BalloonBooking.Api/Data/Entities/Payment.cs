namespace BalloonBooking.Api.Data.Entities;

public class Payment : Entity
{
    public int BookingId { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal Amount { get; set; }

    /// <summary>Client-generated key from the Idempotency-Key header.</summary>
    public Guid IdempotencyKey { get; set; }

    /// <summary>Id returned by the (mocked) payment provider.</summary>
    public string? ProviderReference { get; set; }

    public Booking Booking { get; set; } = null!;
}
