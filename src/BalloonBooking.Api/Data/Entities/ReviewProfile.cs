namespace BalloonBooking.Api.Data.Entities;

/// <summary>
/// Link to a balloon's profile on an external review service.
/// Reviews themselves are not stored, they are fetched from the (mocked) provider.
/// </summary>
public class ReviewProfile : Entity
{
    public required string Source { get; set; }
    public required string ProfileName { get; set; }
    public required string ProfileUrl { get; set; }
}
