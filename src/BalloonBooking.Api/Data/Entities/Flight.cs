namespace BalloonBooking.Api.Data.Entities;

/// <summary>
/// A ride offered with a balloon.
/// Season fields are set only for seasonal flights and repeat every year;
/// when start is after end, the season wraps over New Year (e.g. Dec 1 -> Feb 28).
/// </summary>
public class Flight : Entity
{
    public int BalloonId { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public PricingMode PricingMode { get; set; }
    public int MinPassengers { get; set; }
    public int MaxPassengers { get; set; }
    public FlightType FlightType { get; set; }

    public short? SeasonStartMonth { get; set; }
    public short? SeasonStartDay { get; set; }
    public short? SeasonEndMonth { get; set; }
    public short? SeasonEndDay { get; set; }

    public Balloon Balloon { get; set; } = null!;
}
