using System.Net;
using System.Text.Json;

namespace BalloonBooking.Api.Integrations.Payments;

/// <summary>
/// Typed HTTP client for the payment provider. Never throws for a provider problem, and never
/// guesses: anything that doesn't clearly say what happened to the money is Unknown.
/// It doesn't retry by itself; the caller repeats the charge with the same key.
/// </summary>
public class PaymentClient(HttpClient httpClient, ILogger<PaymentClient> logger)
{
    private const string KeyReusedErrorCode = "idempotency_key_reused";

    // Strict, like in ReviewsClient: a missing required value is an error, not a silent null.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public async Task<ChargeResult> ChargeAsync(
        string token, decimal amount, Guid idempotencyKey, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "v1/charges")
        {
            Content = JsonContent.Create(new ChargeRequestPayload(token, amount), options: JsonOptions),
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey.ToString());

        try
        {
            using var response = await httpClient.SendAsync(request, ct);

            return response.StatusCode switch
            {
                HttpStatusCode.OK or HttpStatusCode.PaymentRequired =>
                    await ReadChargeAsync(response, idempotencyKey, ct),

                // "Took too long" and "conflicts with a request in progress" don't rule out a charge.
                HttpStatusCode.RequestTimeout or HttpStatusCode.Conflict =>
                    UnknownStatus(response, idempotencyKey),

                >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError =>
                    await ReadRefusalAsync(response, idempotencyKey, ct),

                _ => UnknownStatus(response, idempotencyKey),
            };
        }
        // A timeout, not the caller cancelling (see ReviewsClient).
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(
                "Payment provider timed out after {Timeout} for payment {IdempotencyKey}",
                httpClient.Timeout, idempotencyKey);
            return new ChargeResult.Unknown();
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Payment provider unreachable for payment {IdempotencyKey}", idempotencyKey);
            return new ChargeResult.Unknown();
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Payment provider sent invalid JSON for payment {IdempotencyKey}", idempotencyKey);
            return new ChargeResult.Unknown();
        }
    }

    // The status code and the body must agree; if they don't, we don't pick one.
    private async Task<ChargeResult> ReadChargeAsync(
        HttpResponseMessage response, Guid idempotencyKey, CancellationToken ct)
    {
        var charge = await response.Content.ReadFromJsonAsync<ChargePayload>(JsonOptions, ct);

        switch (response.StatusCode, charge?.Status)
        {
            case (HttpStatusCode.OK, "succeeded"):
                return new ChargeResult.Succeeded(charge.Id);
            case (HttpStatusCode.PaymentRequired, "declined"):
                return new ChargeResult.Declined(charge.Id, charge.DeclineCode);
            default:
                logger.LogWarning(
                    "Payment provider answered {StatusCode} with charge status {ChargeStatus} for payment {IdempotencyKey}",
                    (int)response.StatusCode, charge?.Status, idempotencyKey);
                return new ChargeResult.Unknown();
        }
    }

    private async Task<ChargeResult> ReadRefusalAsync(
        HttpResponseMessage response, Guid idempotencyKey, CancellationToken ct)
    {
        var error = await response.Content.ReadFromJsonAsync<PaymentErrorPayload>(JsonOptions, ct);

        logger.LogWarning(
            "Payment provider refused payment {IdempotencyKey} with {StatusCode} {ErrorCode}",
            idempotencyKey, (int)response.StatusCode, error?.ErrorCode);

        // This request was refused, but an earlier one with the same key wasn't,
        // and it may have charged the card.
        return error is null || error.ErrorCode == KeyReusedErrorCode
            ? new ChargeResult.Unknown()
            : new ChargeResult.Failed();
    }

    private ChargeResult.Unknown UnknownStatus(HttpResponseMessage response, Guid idempotencyKey)
    {
        logger.LogWarning(
            "Payment provider answered {StatusCode} for payment {IdempotencyKey}",
            (int)response.StatusCode, idempotencyKey);
        return new ChargeResult.Unknown();
    }
}
