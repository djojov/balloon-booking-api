namespace BalloonBooking.Api.Integrations.Payments;

// The provider's JSON as our client sends and reads it: only the fields we use.

public record ChargeRequestPayload(string Token, decimal Amount);

public record ChargePayload(string Id, string Status, string? DeclineCode = null);

public record PaymentErrorPayload(string ErrorCode);
