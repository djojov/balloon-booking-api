using Microsoft.AspNetCore.Http.HttpResults;

namespace BalloonBooking.Api.Mocks.Trustpilot;

/// <summary>
/// A stand-in for the TrustPilot API, served by this app so our client makes real HTTP calls.
/// Development only, and left out of the API docs: it isn't part of our API.
/// </summary>
public static class TrustpilotMockEndpoints
{
    private const int DefaultPerPage = 20;
    private const int MaxPerPage = 100;

    public static void MapTrustpilotMock(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/mock/trustpilot/v1/business-units")
            .ExcludeFromDescription();

        // One combined endpoint (business unit summary + latest reviews). The real API splits
        // these in two; one call keeps a single point of failure per balloon detail.
        group.MapGet("/{businessUnitId}/reviews", GetReviews);
    }

    private static async Task<Results<
        Ok<TrustpilotReviewsResponse>,
        BadRequest<TrustpilotError>,
        NotFound<TrustpilotError>,
        JsonHttpResult<TrustpilotError>>> GetReviews(
            string businessUnitId, int? perPage, CancellationToken ct)
    {
        var pageSize = perPage ?? DefaultPerPage;
        if (pageSize is < 1 or > MaxPerPage)
        {
            return TypedResults.BadRequest(new TrustpilotError(
                "InvalidParameter", $"perPage must be between 1 and {MaxPerPage}."));
        }

        if (businessUnitId == TrustpilotMockData.ServerErrorId)
        {
            return TypedResults.Json(
                new TrustpilotError("InternalServerError", "An unexpected error occurred."),
                statusCode: StatusCodes.Status500InternalServerError);
        }

        if (businessUnitId == TrustpilotMockData.SlowId)
        {
            // Uses the request's token: when our client gives up, the request is aborted
            // and the delay stops, instead of finishing work nobody waits for.
            await Task.Delay(TrustpilotMockData.SlowResponseDelay, ct);
        }

        if (!TrustpilotMockData.BusinessUnits.TryGetValue(businessUnitId, out var unit))
        {
            return TypedResults.NotFound(new TrustpilotError(
                "NotFound", $"Business unit '{businessUnitId}' was not found."));
        }

        var latest = unit.Reviews
            .OrderByDescending(r => r.CreatedAt)
            .Take(pageSize)
            .ToList();

        return TypedResults.Ok(unit with { Reviews = latest });
    }
}
