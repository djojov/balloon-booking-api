namespace BalloonBooking.Api.Integrations.Payments;

/// <summary>What we know after asking the provider to charge a card.</summary>
public abstract record ChargeResult
{
    /// <summary>The card was charged.</summary>
    public sealed record Succeeded(string ProviderReference) : ChargeResult;

    /// <summary>The bank said no. Nothing was charged.</summary>
    public sealed record Declined(string ProviderReference, string? DeclineCode) : ChargeResult;

    /// <summary>The provider refused the request itself, e.g. a bad token. Nothing was charged.</summary>
    public sealed record Failed : ChargeResult;

    /// <summary>
    /// The card may or may not have been charged (timeout, connection error, 500, unreadable answer).
    /// Repeating the charge with the same idempotency key is safe and gives the real result.
    /// </summary>
    public sealed record Unknown : ChargeResult;
}
