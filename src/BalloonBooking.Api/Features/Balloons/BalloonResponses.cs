using BalloonBooking.Api.Integrations.Reviews;

namespace BalloonBooking.Api.Features.Balloons;

/// <summary>A balloon in the list: enough to recognize it and pick one.</summary>
public record BalloonSummaryResponse(
    int Id,
    string Title,
    string PilotName,
    string? CoverPhotoUrl
);

/// <summary>Everything a customer needs to see before booking, reviews included.</summary>
public record BalloonDetailResponse(
    int Id,
    string Title,
    string? Description,
    string PilotName,
    List<string> PhotoUrls,
    BalloonReviewsResponse Reviews
);

/// <summary>
/// The balloon's reviews from the external provider. Never null: Status says whether
/// reviews are shown, the balloon has no review profile, or the provider failed.
/// </summary>
public record BalloonReviewsResponse(
    ReviewsStatus Status,
    string? ProfileUrl,
    decimal? AverageRating,
    int? TotalCount,
    List<ReviewResponse> Items
)
{
    public static BalloonReviewsResponse Available(string profileUrl, TrustpilotReviewsPayload payload) =>
        new(
            ReviewsStatus.Available,
            profileUrl,
            payload.BusinessUnit.TrustScore,
            payload.BusinessUnit.NumberOfReviews.Total,
            payload.Reviews
                .Select(r => new ReviewResponse(r.Consumer.DisplayName, r.Stars, r.Title, r.Text, r.CreatedAt))
                .ToList());

    public static BalloonReviewsResponse NotLinked() =>
        new(ReviewsStatus.NotLinked, null, null, null, []);

    public static BalloonReviewsResponse Unavailable(string profileUrl) =>
        new(ReviewsStatus.Unavailable, profileUrl, null, null, []);
}

/// <summary>One review, as shown to the customer.</summary>
public record ReviewResponse(
    string Author,
    int Rating,
    string? Title,
    string Text,
    DateTimeOffset PublishedAt
);

public enum ReviewsStatus
{
    Available,
    NotLinked,
    Unavailable,
}
