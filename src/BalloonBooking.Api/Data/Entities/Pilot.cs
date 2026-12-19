namespace BalloonBooking.Api.Data.Entities;

public class Pilot : Entity
{
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public required string PhoneNumber { get; set; }

    public List<Balloon> Balloons { get; set; } = [];
    public List<PilotDayOff> DaysOff { get; set; } = [];
}
