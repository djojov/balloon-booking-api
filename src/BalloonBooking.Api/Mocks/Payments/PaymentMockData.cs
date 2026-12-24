namespace BalloonBooking.Api.Mocks.Payments;

/// <summary>What happens when a test card is charged.</summary>
public enum PaymentMockOutcome
{
    Succeeds,
    Declines,

    /// <summary>Answers 500 and charges nothing.</summary>
    ServerError,

    /// <summary>Charges the card, but answers slower than our client's timeout.</summary>
    SucceedsSlowly,
}

/// <summary>A test card. The token is fixed; a real provider creates a new, single-use one every time.</summary>
public record PaymentMockCard(string Number, string Token, PaymentMockOutcome Outcome, string? DeclineCode = null);

/// <summary>The cards the mocked provider "knows". Any other number is rejected, so no real card works.</summary>
public static class PaymentMockData
{
    public static readonly TimeSpan SlowResponseDelay = TimeSpan.FromSeconds(10);

    public static readonly List<PaymentMockCard> Cards =
    [
        // The first three are Stripe's public test numbers.
        new("4242424242424242", "tok_success", PaymentMockOutcome.Succeeds),
        new("4000000000000002", "tok_declined", PaymentMockOutcome.Declines, "card_declined"),
        new("4000000000009995", "tok_insufficient_funds", PaymentMockOutcome.Declines, "insufficient_funds"),
        // Our own, named after the status codes they stand for.
        new("4000000000000500", "tok_server_error", PaymentMockOutcome.ServerError),
        new("4000000000000408", "tok_timeout", PaymentMockOutcome.SucceedsSlowly),
    ];
}
