using BalloonBooking.Api.Integrations.Payments;
using BalloonBooking.Api.Mocks.Payments;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace BalloonBooking.Api.Tests.Integrations.Payments;

/// <summary>
/// The client and the mock have separate records for the same JSON, so this runs them against
/// each other over real HTTP, on a free local port.
/// </summary>
public class PaymentClientWithMockTests : IAsyncLifetime
{
    private WebApplication _mock = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<PaymentMockCharges>();

        _mock = builder.Build();
        _mock.MapPaymentMock();
        await _mock.StartAsync();
    }

    public async Task DisposeAsync() => await _mock.DisposeAsync();

    [Fact]
    public async Task Every_test_card_gives_its_result()
    {
        Assert.IsType<ChargeResult.Succeeded>(await ChargeAsync("tok_success", Guid.NewGuid()));

        var declined = Assert.IsType<ChargeResult.Declined>(
            await ChargeAsync("tok_insufficient_funds", Guid.NewGuid()));
        Assert.Equal("insufficient_funds", declined.DeclineCode);

        Assert.IsType<ChargeResult.Failed>(await ChargeAsync("tok_nonsense", Guid.NewGuid()));
        Assert.IsType<ChargeResult.Unknown>(await ChargeAsync("tok_server_error", Guid.NewGuid()));
    }

    [Fact]
    public async Task Retry_after_a_timeout_finds_the_charge()
    {
        var key = Guid.NewGuid();

        Assert.IsType<ChargeResult.Unknown>(await ChargeAsync("tok_timeout", key, TimeSpan.FromSeconds(1)));
        Assert.IsType<ChargeResult.Succeeded>(await ChargeAsync("tok_timeout", key));
    }

    // Must not become Failed: the first request did charge the card.
    [Theory]
    [InlineData("tok_nonsense")]
    [InlineData("tok_declined")]
    [InlineData("tok_server_error")]
    public async Task Retry_with_another_token_stays_unknown(string otherToken)
    {
        var key = Guid.NewGuid();
        await ChargeAsync("tok_success", key);

        Assert.IsType<ChargeResult.Unknown>(await ChargeAsync(otherToken, key));
    }

    private async Task<ChargeResult> ChargeAsync(string token, Guid key, TimeSpan? timeout = null)
    {
        using var httpClient = new HttpClient
        {
            BaseAddress = new Uri($"{_mock.Urls.Single()}/mock/payments/"),
            Timeout = timeout ?? TimeSpan.FromSeconds(8), // below the mock's slow answer (10 s)
        };

        return await new PaymentClient(httpClient, NullLogger<PaymentClient>.Instance)
            .ChargeAsync(token, 300.00m, key, CancellationToken.None);
    }
}
