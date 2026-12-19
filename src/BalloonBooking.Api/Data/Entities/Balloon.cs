namespace BalloonBooking.Api.Data.Entities;

/// <summary>One physical balloon: can fly only one booked flight per day.</summary>
public class Balloon : Entity
{
    public int PilotId { get; set; }
    public int? ReviewProfileId { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }

    public Pilot Pilot { get; set; } = null!;
    public ReviewProfile? ReviewProfile { get; set; }
    public List<BalloonPhoto> Photos { get; set; } = [];
    public List<Flight> Flights { get; set; } = [];
}
