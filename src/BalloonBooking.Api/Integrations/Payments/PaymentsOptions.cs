using System.ComponentModel.DataAnnotations;

namespace BalloonBooking.Api.Integrations.Payments;

/// <summary>Settings for the payment provider, bound from the "Payments" config section.</summary>
public class PaymentsOptions
{
    public const string SectionName = "Payments";

    /// <summary>Root URL of the provider's API (the mock in Development).</summary>
    [Required, Url]
    public string BaseUrl { get; set; } = "";

    /// <summary>How long to wait for a charge before treating its result as unknown.</summary>
    [Range(1, 60)]
    public int TimeoutSeconds { get; set; } = 5;
}
