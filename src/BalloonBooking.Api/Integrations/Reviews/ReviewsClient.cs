using System.Text.Json;

namespace BalloonBooking.Api.Integrations.Reviews;

/// <summary>
/// Typed HTTP client for the review provider. Registered with AddHttpClient, which sets
/// the base address and timeout and reuses connections.
/// Never throws for a provider problem: it logs why and returns null, so a failing
/// provider can't break the page that shows the reviews.
/// </summary>
public class ReviewsClient(HttpClient httpClient, ILogger<ReviewsClient> logger)
{
    private const int LatestReviewsCount = 5;

    // Web defaults (camelCase, case-insensitive), plus: a missing or null value for a
    // non-nullable property is an error instead of silently becoming null.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>The business unit's rating and latest reviews, or null if the provider failed.</summary>
    public async Task<TrustpilotReviewsPayload?> GetReviewsAsync(string businessUnitId, CancellationToken ct)
    {
        // Relative path (no leading slash), so it's appended to the base address's path.
        var path = $"v1/business-units/{Uri.EscapeDataString(businessUnitId)}/reviews?perPage={LatestReviewsCount}";

        try
        {
            using var response = await httpClient.GetAsync(path, ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Review provider answered {StatusCode} for business unit {BusinessUnitId}",
                    (int)response.StatusCode, businessUnitId);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<TrustpilotReviewsPayload>(JsonOptions, ct);
        }
        // HttpClient.Timeout surfaces as a TaskCanceledException. If the caller's token is
        // cancelled instead, the request was aborted: let that propagate, nobody needs a result.
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(
                "Review provider timed out after {Timeout} for business unit {BusinessUnitId}",
                httpClient.Timeout, businessUnitId);
            return null;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex,
                "Review provider unreachable for business unit {BusinessUnitId}", businessUnitId);
            return null;
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex,
                "Review provider sent invalid JSON for business unit {BusinessUnitId}", businessUnitId);
            return null;
        }
    }
}
