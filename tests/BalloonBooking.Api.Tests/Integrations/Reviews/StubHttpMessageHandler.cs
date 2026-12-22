namespace BalloonBooking.Api.Tests.Integrations.Reviews;

/// <summary>
/// Replaces the network: HttpClient hands it the request, and the test decides the outcome
/// (a response, an exception, or never answering). Everything above it is the real HttpClient.
/// </summary>
public class StubHttpMessageHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
{
    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        return respond(request, cancellationToken);
    }
}
