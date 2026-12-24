using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace BalloonBooking.Api.Mocks.Payments;

/// <summary>
/// A stand-in for a payment provider, shaped like Stripe. Development only, and left out of the API docs.
/// The customer sends the card to /tokens (never to our API); our API charges the token at /charges.
/// </summary>
public static class PaymentMockEndpoints
{
    public static void MapPaymentMock(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/mock/payments/v1")
            .ExcludeFromDescription();

        group.MapPost("/tokens", CreateToken);
        group.MapPost("/charges", CreateCharge);
    }

    private static Results<Ok<PaymentMockTokenResponse>, BadRequest<PaymentMockError>> CreateToken(
        PaymentMockTokenRequest request, TimeProvider timeProvider)
    {
        var number = request.CardNumber?.Replace(" ", "");
        var card = PaymentMockData.Cards.Find(c => c.Number == number);
        if (card is null)
        {
            return Error("invalid_number", "The card number is not a known test card.");
        }

        // A card is valid through the last day of its expiry month.
        var today = timeProvider.GetUtcNow();
        if (request.ExpiryMonth is not (>= 1 and <= 12) || request.ExpiryYear is null
            || (request.ExpiryYear.Value, request.ExpiryMonth.Value).CompareTo((today.Year, today.Month)) < 0)
        {
            return Error("invalid_expiry", "The expiry date is invalid or in the past.");
        }

        if (request.Cvc is not { Length: 3 } cvc || !cvc.All(char.IsAsciiDigit))
        {
            return Error("invalid_cvc", "The security code must have 3 digits.");
        }

        return TypedResults.Ok(new PaymentMockTokenResponse(card.Token, card.Number[^4..]));
    }

    private static async Task<Results<
        Ok<PaymentMockCharge>,
        BadRequest<PaymentMockError>,
        JsonHttpResult<PaymentMockCharge>,
        JsonHttpResult<PaymentMockError>>> CreateCharge(
            PaymentMockChargeRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
            PaymentMockCharges charges,
            CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Error("missing_idempotency_key", "The Idempotency-Key header is required.");
        }

        if (request.Amount is not > 0)
        {
            return Error("invalid_amount", "The amount must be greater than 0.");
        }

        // Before the token is checked: "invalid token" would suggest nothing was charged with this key.
        if (charges.IsUsedForAnotherCharge(idempotencyKey, request.Token, request.Amount.Value))
        {
            return KeyReused();
        }

        var card = PaymentMockData.Cards.Find(c => c.Token == request.Token);
        if (card is null)
        {
            return Error("invalid_token", "The token is unknown.");
        }

        // Before anything is stored: no charge, and a retry fails again.
        if (card.Outcome == PaymentMockOutcome.ServerError)
        {
            return TypedResults.Json(
                new PaymentMockError("internal_error", "An unexpected error occurred."),
                statusCode: StatusCodes.Status500InternalServerError);
        }

        if (charges.Charge(idempotencyKey, card, request.Amount.Value) is not var (charge, isNew))
        {
            return KeyReused(); // a simultaneous request got in after the check above
        }

        // The card is already charged when this delay starts, so a client that gives up doesn't
        // know it. Retrying with the same key returns the stored charge at once.
        if (card.Outcome == PaymentMockOutcome.SucceedsSlowly && isNew)
        {
            await Task.Delay(PaymentMockData.SlowResponseDelay, ct);
        }

        return charge.DeclineCode is null
            ? TypedResults.Ok(charge)
            : TypedResults.Json(charge, statusCode: StatusCodes.Status402PaymentRequired);
    }

    private static BadRequest<PaymentMockError> KeyReused() =>
        Error("idempotency_key_reused", "The key was already used for a different charge.");

    private static BadRequest<PaymentMockError> Error(string code, string message) =>
        TypedResults.BadRequest(new PaymentMockError(code, message));
}
