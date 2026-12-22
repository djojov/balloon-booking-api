using System.Net;
using System.Text;
using BalloonBooking.Api.Integrations.Reviews;
using Microsoft.Extensions.Logging.Abstractions;

namespace BalloonBooking.Api.Tests.Integrations.Reviews;

public class ReviewsClientTests
{
    // Includes fields the client doesn't read (id, stars on the business unit), like the real JSON.
    private const string ValidJson = """
        {
          "businessUnit": { "id": "abc", "trustScore": 4.6, "stars": 4.5, "numberOfReviews": { "total": 128 } },
          "reviews": [
            {
              "id": "r1",
              "consumer": { "displayName": "Marija K." },
              "stars": 5,
              "title": "Unforgettable",
              "text": "Great flight.",
              "createdAt": "2026-11-28T09:14:00Z"
            }
          ]
        }
        """;

    [Fact]
    public async Task Returns_reviews_when_provider_answers_ok()
    {
        var client = CreateClient(Respond(HttpStatusCode.OK, ValidJson));

        var result = await client.GetReviewsAsync("abc", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(4.6m, result.BusinessUnit.TrustScore);
        Assert.Equal(128, result.BusinessUnit.NumberOfReviews.Total);

        var review = Assert.Single(result.Reviews);
        Assert.Equal("Marija K.", review.Consumer.DisplayName);
        Assert.Equal(5, review.Stars);
        Assert.Equal("Unforgettable", review.Title);
        Assert.Equal("Great flight.", review.Text);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 9, 14, 0, TimeSpan.Zero), review.CreatedAt);
    }

    [Fact]
    public async Task Requests_latest_reviews_under_the_base_path_with_the_id_escaped()
    {
        var handler = Respond(HttpStatusCode.OK, ValidJson);
        var client = CreateClient(handler);

        await client.GetReviewsAsync("a/b", CancellationToken.None);

        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
        Assert.Equal(
            "https://provider.test/api/v1/business-units/a%2Fb/reviews?perPage=5",
            handler.LastRequest.RequestUri!.AbsoluteUri);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task Returns_null_when_provider_answers_with_an_error_status(HttpStatusCode statusCode)
    {
        // A valid body, so only the status code can be the reason for null.
        var client = CreateClient(Respond(statusCode, ValidJson));

        Assert.Null(await client.GetReviewsAsync("abc", CancellationToken.None));
    }

    [Theory]
    [InlineData("<html>Down for maintenance</html>")] // not JSON
    [InlineData("""{ "businessUnit": { "trustScore": 4.6, "numberOfReviews": { "total": 1 } } }""")] // "reviews" missing
    [InlineData("""{ "businessUnit": null, "reviews": [] }""")] // null where a value is required
    public async Task Returns_null_when_the_body_is_not_what_we_expect(string body)
    {
        var client = CreateClient(Respond(HttpStatusCode.OK, body));

        Assert.Null(await client.GetReviewsAsync("abc", CancellationToken.None));
    }

    [Fact]
    public async Task Returns_null_when_provider_is_unreachable()
    {
        var client = CreateClient(new StubHttpMessageHandler(
            (_, _) => throw new HttpRequestException("Connection refused")));

        Assert.Null(await client.GetReviewsAsync("abc", CancellationToken.None));
    }

    [Fact]
    public async Task Returns_null_when_provider_is_slower_than_the_timeout()
    {
        var client = CreateClient(new StubHttpMessageHandler(NeverAnswer), TimeSpan.FromMilliseconds(50));

        Assert.Null(await client.GetReviewsAsync("abc", CancellationToken.None));
    }

    [Fact]
    public async Task Throws_when_the_caller_cancels()
    {
        using var caller = new CancellationTokenSource();
        var client = CreateClient(new StubHttpMessageHandler((request, ct) =>
        {
            caller.Cancel(); // the caller gives up while the request is in flight
            return NeverAnswer(request, ct);
        }));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetReviewsAsync("abc", caller.Token));
    }

    // The base address has a path, like the mock's, to prove it isn't dropped.
    // The default timeout is long, so only the timeout test can hit it.
    private static ReviewsClient CreateClient(HttpMessageHandler handler, TimeSpan? timeout = null)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://provider.test/api/"),
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
        };

        return new ReviewsClient(httpClient, NullLogger<ReviewsClient>.Instance);
    }

    private static StubHttpMessageHandler Respond(HttpStatusCode statusCode, string body) =>
        new((_, _) => Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        }));

    private static async Task<HttpResponseMessage> NeverAnswer(HttpRequestMessage request, CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException("Unreachable: the delay only ends by cancellation.");
    }
}
