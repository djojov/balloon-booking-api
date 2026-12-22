using System.ComponentModel.DataAnnotations;

namespace BalloonBooking.Api.Integrations.Reviews;

/// <summary>Settings for the review provider, bound from the "Reviews" config section.</summary>
public class ReviewsOptions
{
    public const string SectionName = "Reviews";

    /// <summary>Root URL of the provider's API, e.g. https://api.trustpilot.com/ (or the mock in Development).</summary>
    [Required, Url]
    public string BaseUrl { get; set; } = "";

    /// <summary>How long a balloon detail waits for reviews before showing them as unavailable.</summary>
    [Range(1, 30)]
    public int TimeoutSeconds { get; set; } = 3;
}
