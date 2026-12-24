using System.ComponentModel.DataAnnotations;

namespace BalloonBooking.Api.Features.Bookings;

/// <summary>Booking settings, bound from the "Bookings" config section.</summary>
public class BookingOptions
{
    public const string SectionName = "Bookings";

    /// <summary>How long a pending booking holds the day while the customer pays.</summary>
    [Range(1, 1440)]
    public int HoldMinutes { get; set; } = 15;

    /// <summary>The hold is extended so at least this much is left when a payment starts.</summary>
    [Range(1, 60)]
    public int PaymentHoldMinutes { get; set; } = 5;
}
