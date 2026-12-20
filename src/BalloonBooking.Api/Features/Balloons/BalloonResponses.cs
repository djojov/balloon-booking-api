namespace BalloonBooking.Api.Features.Balloons;

public record BalloonSummaryResponse(
    int Id,
    string Title,
    string PilotName,
    string? CoverPhotoUrl
);