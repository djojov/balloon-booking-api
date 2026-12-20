using BalloonBooking.Api.Data;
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
}