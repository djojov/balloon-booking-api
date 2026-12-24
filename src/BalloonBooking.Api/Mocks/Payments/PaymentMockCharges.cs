using System.Collections.Concurrent;

namespace BalloonBooking.Api.Mocks.Payments;

/// <summary>
/// The charges the mocked provider remembers, by idempotency key. In memory, so a restart
/// forgets them; a real provider keeps its own database.
/// </summary>
public class PaymentMockCharges
{
    private readonly ConcurrentDictionary<string, Entry> _entries = new();

    /// <summary>
    /// Charges the card once per key. A repeated key gets the original charge back, also when it
    /// was declined. Null when the key was already used for a different card or amount.
    /// </summary>
    public (PaymentMockCharge Charge, bool IsNew)? Charge(string idempotencyKey, PaymentMockCard card, decimal amount)
    {
        var charge = new PaymentMockCharge(
            Id: $"pay_{Guid.NewGuid():N}",
            Status: card.Outcome == PaymentMockOutcome.Declines ? "declined" : "succeeded",
            Amount: amount,
            DeclineCode: card.DeclineCode);
        var created = new Entry(card.Token, charge);

        // Atomic: of two simultaneous requests with the same key, both get the one stored charge.
        var stored = _entries.GetOrAdd(idempotencyKey, created);

        if (stored.Token != card.Token || stored.Charge.Amount != amount)
        {
            return null;
        }

        return (stored.Charge, IsNew: ReferenceEquals(stored, created));
    }

    /// <summary>Whether the key already belongs to a charge with a different card or amount.</summary>
    public bool IsUsedForAnotherCharge(string idempotencyKey, string? token, decimal amount) =>
        _entries.TryGetValue(idempotencyKey, out var stored)
        && (stored.Token != token || stored.Charge.Amount != amount);

    private sealed record Entry(string Token, PaymentMockCharge Charge);
}
