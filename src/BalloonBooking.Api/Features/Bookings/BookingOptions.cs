using System.ComponentModel.DataAnnotations;

namespace BalloonBooking.Api.Features.Bookings;

/// <summary>Booking settings, bound from the "Bookings" config section.</summary>
public class BookingOptions
{
    public const string SectionName = "Bookings";

    /// <summary>How long a pending booking holds the day while the customer pays.</summary>
    [Range(1, 1440)]
    public int HoldMinutes { get; set; } = 15;
}
