namespace BalloonBooking.Api.Mocks.Trustpilot;

// The JSON the mocked provider sends, shaped like TrustPilot's business unit and review objects.
// These belong to the "provider": our client (Integrations/Reviews) has its own records for what
// it reads, as it would with a real third-party API.

public record TrustpilotReviewsResponse(
    TrustpilotBusinessUnit BusinessUnit,
    List<TrustpilotReview> Reviews
);

public record TrustpilotBusinessUnit(
    string Id,
    string DisplayName,
    decimal TrustScore,
    decimal Stars,
    TrustpilotReviewCount NumberOfReviews
);

public record TrustpilotReviewCount(int Total);

public record TrustpilotReview(
    string Id,
    TrustpilotConsumer Consumer,
    int Stars,
    string Title,
    string Text,
    DateTimeOffset CreatedAt
);

public record TrustpilotConsumer(string DisplayName);

public record TrustpilotError(string ErrorCode, string Message);
