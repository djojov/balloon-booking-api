namespace BalloonBooking.Api.Data.Entities;

/// <summary>A day off blocks all balloons of that pilot.</summary>
public class PilotDayOff : Entity
{
    public int PilotId { get; set; }
    public DateOnly DayOff { get; set; }
    public string? Reason { get; set; }

    public Pilot Pilot { get; set; } = null!;
}
