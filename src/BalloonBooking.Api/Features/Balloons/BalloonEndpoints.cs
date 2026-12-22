using BalloonBooking.Api.Data;
using BalloonBooking.Api.Integrations.Reviews;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace BalloonBooking.Api.Features.Balloons;

public static class BalloonEndpoints
{
    public static void MapBalloonEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/balloons").WithTags("Balloons");

        group.MapGet("/", GetBalloons)
            .WithName("GetBalloons");

        group.MapGet("/{balloonId:int}", GetBalloonById)
            .WithName("GetBalloonById");
    }

    private static async Task<Ok<List<BalloonSummaryResponse>>> GetBalloons(AppDbContext dbContext, CancellationToken ct)
    {
        var balloons = await dbContext.Balloons
            .OrderBy(b => b.Id)
            .Select(b => new BalloonSummaryResponse(
                b.Id,
                b.Title,
                b.Pilot.FirstName + " " + b.Pilot.LastName,
                b.Photos.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => p.Url).FirstOrDefault()
            ))
            .ToListAsync(ct);

        return TypedResults.Ok(balloons);
    }

    private static async Task<Results<Ok<BalloonDetailResponse>, NotFound>> GetBalloonById(
        int balloonId, AppDbContext dbContext, ReviewsClient reviewsClient, CancellationToken ct)
    {
        // Projected into an anonymous type, not the response: the review profile is
        // needed to fetch the reviews, which don't come from the database.
        var balloon = await dbContext.Balloons
            .Where(b => b.Id == balloonId)
            .Select(b => new
            {
                b.Id,
                b.Title,
                b.Description,
                PilotName = b.Pilot.FirstName + " " + b.Pilot.LastName,
                PhotoUrls = b.Photos.OrderBy(p => p.SortOrder).ThenBy(p => p.Id).Select(p => p.Url).ToList(),
                ReviewProfile = b.ReviewProfile == null
                    ? null
                    : new { b.ReviewProfile.ExternalId, b.ReviewProfile.ProfileUrl },
            })
            .FirstOrDefaultAsync(ct);

        if (balloon is null)
        {
            return TypedResults.NotFound();
        }

        var reviews = BalloonReviewsResponse.NotLinked();
        if (balloon.ReviewProfile is { } profile)
        {
            // Null means the provider failed (the client logged why); the balloon is still shown.
            var payload = await reviewsClient.GetReviewsAsync(profile.ExternalId, ct);
            reviews = payload is null
                ? BalloonReviewsResponse.Unavailable(profile.ProfileUrl)
                : BalloonReviewsResponse.Available(profile.ProfileUrl, payload);
        }

        return TypedResults.Ok(new BalloonDetailResponse(
            balloon.Id,
            balloon.Title,
            balloon.Description,
            balloon.PilotName,
            balloon.PhotoUrls,
            reviews));
    }
}