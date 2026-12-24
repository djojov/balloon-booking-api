namespace BalloonBooking.Api.Mocks.Payments;

// The mocked provider's JSON. As with TrustPilot, these belong to the "provider":
// our payment client will have its own records for what it sends and reads.

public record PaymentMockTokenRequest(string? CardNumber, int? ExpiryMonth, int? ExpiryYear, string? Cvc);

public record PaymentMockTokenResponse(string Token, string Last4);

public record PaymentMockChargeRequest(string? Token, decimal? Amount);

/// <summary>DeclineCode is set only when Status is "declined".</summary>
public record PaymentMockCharge(string Id, string Status, decimal Amount, string? DeclineCode);

public record PaymentMockError(string ErrorCode, string Message);
