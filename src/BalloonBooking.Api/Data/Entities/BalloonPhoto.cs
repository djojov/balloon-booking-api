namespace BalloonBooking.Api.Data.Entities;

public class BalloonPhoto : Entity
{
    public int BalloonId { get; set; }
    public required string Url { get; set; }
    public int? SortOrder { get; set; }

    public Balloon Balloon { get; set; } = null!;
}
