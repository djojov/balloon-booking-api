namespace BalloonBooking.Api.Integrations.Reviews;

// What our client reads from the provider's JSON: only the fields we use.
// Separate from the mock's records on purpose: the provider owns its format,
// and the client shouldn't care about fields it never reads.

public record TrustpilotReviewsPayload(
    TrustpilotBusinessUnitPayload BusinessUnit,
    List<TrustpilotReviewPayload> Reviews
);

public record TrustpilotBusinessUnitPayload(
    decimal TrustScore,
    TrustpilotReviewCountPayload NumberOfReviews
);

public record TrustpilotReviewCountPayload(int Total);

public record TrustpilotReviewPayload(
    TrustpilotConsumerPayload Consumer,
    int Stars,
    string? Title,
    string Text,
    DateTimeOffset CreatedAt
);

public record TrustpilotConsumerPayload(string DisplayName);
