using System.Net;
using System.Text;
using BalloonBooking.Api.Integrations.Payments;
using Microsoft.Extensions.Logging.Abstractions;

namespace BalloonBooking.Api.Tests.Integrations.Payments;

public class PaymentClientTests
{
    private const string SucceededJson = """{ "id": "pay_1", "status": "succeeded", "amount": 300.00, "declineCode": null }""";
    private const string DeclinedJson = """{ "id": "pay_1", "status": "declined", "amount": 300.00, "declineCode": "card_declined" }""";
    private const string ErrorJson = """{ "errorCode": "invalid_token", "message": "The token is unknown." }""";

    private static readonly Guid Key = Guid.Parse("5b0f3c1e-8a52-4a5e-9d6e-2f1f0c7a9b11");

    [Fact]
    public async Task Sends_the_token_and_amount_with_the_idempotency_key()
    {
        string? body = null;
        var handler = new StubHttpMessageHandler(async (request, ct) =>
        {
            body = await request.Content!.ReadAsStringAsync(ct); // disposed once the call is over
            return Response(HttpStatusCode.OK, SucceededJson);
        });

        await ChargeAsync(handler);

        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("https://provider.test/api/v1/charges", handler.LastRequest.RequestUri!.AbsoluteUri);
        Assert.Equal([Key.ToString()], handler.LastRequest.Headers.GetValues("Idempotency-Key"));
        Assert.Equal("""{"token":"tok_1","amount":300.00}""", body);
    }

    [Fact]
    public async Task Ok_is_succeeded()
    {
        Assert.Equal(new ChargeResult.Succeeded("pay_1"), await ChargeAsync(HttpStatusCode.OK, SucceededJson));
    }

    [Fact]
    public async Task Payment_required_is_declined()
    {
        Assert.Equal(
            new ChargeResult.Declined("pay_1", "card_declined"),
            await ChargeAsync(HttpStatusCode.PaymentRequired, DeclinedJson));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Refused_request_is_failed(HttpStatusCode statusCode)
    {
        Assert.Equal(new ChargeResult.Failed(), await ChargeAsync(statusCode, ErrorJson));
    }

    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Status_that_does_not_rule_out_a_charge_is_unknown(HttpStatusCode statusCode)
    {
        Assert.Equal(new ChargeResult.Unknown(), await ChargeAsync(statusCode, ErrorJson));
    }

    // The earlier request with this key may have charged the card.
    [Fact]
    public async Task Reused_key_is_unknown()
    {
        Assert.Equal(new ChargeResult.Unknown(), await ChargeAsync(
            HttpStatusCode.BadRequest, """{ "errorCode": "idempotency_key_reused", "message": "..." }"""));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "<html>Oops</html>")] // not JSON
    [InlineData(HttpStatusCode.OK, """{ "status": "succeeded" }""")] // id missing
    [InlineData(HttpStatusCode.OK, """{ "id": "pay_1", "status": "processing" }""")] // a status we don't know
    [InlineData(HttpStatusCode.OK, DeclinedJson)] // status code and body disagree
    [InlineData(HttpStatusCode.PaymentRequired, SucceededJson)]
    [InlineData(HttpStatusCode.BadRequest, "<html>Bad request</html>")] // maybe a proxy, not the provider
    public async Task Unclear_answer_is_unknown(HttpStatusCode statusCode, string body)
    {
        Assert.Equal(new ChargeResult.Unknown(), await ChargeAsync(statusCode, body));
    }

    [Fact]
    public async Task Unreachable_provider_is_unknown()
    {
        var handler = new StubHttpMessageHandler((_, _) => throw new HttpRequestException("Connection refused"));

        Assert.Equal(new ChargeResult.Unknown(), await ChargeAsync(handler));
    }

    [Fact]
    public async Task Timeout_is_unknown()
    {
        var handler = new StubHttpMessageHandler(NeverAnswer);

        Assert.Equal(new ChargeResult.Unknown(), await ChargeAsync(handler, TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public async Task Throws_when_the_caller_cancels()
    {
        using var caller = new CancellationTokenSource();
        var handler = new StubHttpMessageHandler((request, ct) =>
        {
            caller.Cancel(); // the caller gives up while the request is in flight
            return NeverAnswer(request, ct);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ChargeAsync(handler, ct: caller.Token));
    }

    private static Task<ChargeResult> ChargeAsync(HttpStatusCode statusCode, string body) =>
        ChargeAsync(new StubHttpMessageHandler((_, _) => Task.FromResult(Response(statusCode, body))));

    private static Task<ChargeResult> ChargeAsync(
        HttpMessageHandler handler, TimeSpan? timeout = null, CancellationToken ct = default)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://provider.test/api/"),
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
        };

        return new PaymentClient(httpClient, NullLogger<PaymentClient>.Instance)
            .ChargeAsync("tok_1", 300.00m, Key, ct);
    }

    private static HttpResponseMessage Response(HttpStatusCode statusCode, string body) =>
        new(statusCode) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static async Task<HttpResponseMessage> NeverAnswer(HttpRequestMessage request, CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        throw new InvalidOperationException("Unreachable: the delay only ends by cancellation.");
    }
}
