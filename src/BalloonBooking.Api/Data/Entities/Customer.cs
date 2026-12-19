namespace BalloonBooking.Api.Data.Entities;

/// <summary>No auth: a customer is identified by email (stored lowercase).</summary>
public class Customer : Entity
{
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public required string PhoneNumber { get; set; }

    public List<Booking> Bookings { get; set; } = [];
}
