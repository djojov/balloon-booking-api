namespace BalloonBooking.Api.Data.Entities;

/// <summary>
/// Base for every table: integer id plus audit timestamps.
/// Not mapped as an entity itself, EF just picks up the inherited properties.
/// CreatedAt/UpdatedAt are set in AppDbContext.SaveChangesAsync, never by hand.
/// </summary>
public abstract class Entity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
