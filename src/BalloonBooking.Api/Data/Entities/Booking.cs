namespace BalloonBooking.Api.Data.Entities;

public class Booking : Entity
{
    public int CustomerId { get; set; }
    public int FlightId { get; set; }

    /// <summary>Copied from the flight, so the database can enforce one booking per balloon per day.</summary>
    public int BalloonId { get; set; }

    public DateOnly FlightDate { get; set; }
    public int Passengers { get; set; }

    /// <summary>Price snapshot at booking time.</summary>
    public decimal TotalPrice { get; set; }

    // Contact details as entered for this booking; the customer's own row may differ.
    public required string ContactFirstName { get; set; }
    public required string ContactLastName { get; set; }
    public required string ContactPhoneNumber { get; set; }

    public BookingStatus Status { get; set; }

    /// <summary>Hold deadline while the booking is pending.</summary>
    public DateTime? ExpiresAt { get; set; }

    public Customer Customer { get; set; } = null!;
    public Flight Flight { get; set; } = null!;
    public Balloon Balloon { get; set; } = null!;
    public List<Payment> Payments { get; set; } = [];
}
