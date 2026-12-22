using System.Globalization;

namespace BalloonBooking.Api.Mocks.Trustpilot;

/// <summary>
/// What the mocked provider "knows". Fixed data, so every run shows the same reviews.
/// The ids match the review profiles in the seed (Data/Seed/SeedData.cs).
/// </summary>
public static class TrustpilotMockData
{
    // Answers 500, as if the provider had an internal error.
    public const string ServerErrorId = "8c3d4e5f607182930415c6d7";

    // Answers normally, but slower than our client's timeout.
    public const string SlowId = "9d4e5f60718293041526d7e8";
    public static readonly TimeSpan SlowResponseDelay = TimeSpan.FromSeconds(10);

    // Not found (404): any id that isn't below. The seed's Golden Horizon profile
    // (7b2c3d4e5f6071829304b5c6) is deliberately missing, as are migration placeholders (unresolved-<id>).
    public static readonly Dictionary<string, TrustpilotReviewsResponse> BusinessUnits = new()
    {
        ["5f3a9c1e2b4d6a8f0c1e3a5b"] = new(
            new TrustpilotBusinessUnit("5f3a9c1e2b4d6a8f0c1e3a5b", "Sunrise Valley Balloons", 4.6m, 4.5m, new(128)),
            [
                Review("a1f0c2", "Marija K.", 5, "Unforgettable sunrise",
                    "We watched the sun come up over the valley from the basket. The pilot made us feel safe the whole time.",
                    "2026-11-28T09:14:00Z"),
                Review("a1f0c3", "Thomas B.", 5, "Worth getting up at 5am",
                    "Smooth take-off, smooth landing and a view I will never forget. Booking was easy too.",
                    "2026-11-15T17:02:00Z"),
                Review("a1f0c4", "Jelena S.", 4, "Great flight, short wait",
                    "The flight itself was amazing. We waited about half an hour for the weather to clear before take-off.",
                    "2026-10-30T08:41:00Z"),
                Review("a1f0c5", "Peter H.", 5, "Perfect anniversary gift",
                    "Booked the private flight for our anniversary. Champagne on landing was a lovely touch.",
                    "2026-10-12T19:25:00Z"),
                Review("a1f0c6", "Nikola R.", 4, "Very professional crew",
                    "Clear safety briefing and a friendly crew. Would have liked a few more minutes in the air.",
                    "2026-09-21T07:58:00Z"),
                Review("a1f0c7", "Sara L.", 5, "Magical",
                    "Floating over the river in total silence was magical. Highly recommended.",
                    "2026-09-03T06:47:00Z"),
            ]),

        ["6a1b2c3d4e5f60718293a4b5"] = new(
            new TrustpilotBusinessUnit("6a1b2c3d4e5f60718293a4b5", "Lavender Cloud Flights", 4.2m, 4.0m, new(57)),
            [
                Review("b2e1d3", "Anna M.", 5, "The lavender fields from above",
                    "Purple fields as far as the eye can see. The best way to see them.",
                    "2026-07-20T18:30:00Z"),
                Review("b2e1d4", "Marco V.", 4, "Beautiful but cold",
                    "Winter flight over the snowy hills was stunning. Dress warmer than you think!",
                    "2026-01-06T10:12:00Z"),
                Review("b2e1d5", "Ivana P.", 3, "Rescheduled twice",
                    "The flight was nice once it happened, but it was moved twice because of wind.",
                    "2026-06-14T19:05:00Z"),
            ]),

        [SlowId] = new(
            new TrustpilotBusinessUnit(SlowId, "Morning Mist Air Tours", 4.8m, 5.0m, new(12)),
            [
                Review("c3d2e4", "Luka D.", 5, "Above the clouds",
                    "Rising through the mist into clear sky felt unreal.",
                    "2026-10-02T06:20:00Z"),
            ]),
    };

    private static TrustpilotReview Review(
        string id, string author, int stars, string title, string text, string createdAt) =>
        new(id, new TrustpilotConsumer(author), stars, title, text, DateTimeOffset.Parse(createdAt, CultureInfo.InvariantCulture));
}
