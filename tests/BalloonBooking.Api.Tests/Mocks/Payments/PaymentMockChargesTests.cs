using BalloonBooking.Api.Mocks.Payments;

namespace BalloonBooking.Api.Tests.Mocks.Payments;

/// <summary>Our payment flow will rely on the mock keeping the idempotency promise, so it's tested.</summary>
public class PaymentMockChargesTests
{
    private static readonly PaymentMockCard Success = Card("tok_success");
    private static readonly PaymentMockCard Declined = Card("tok_declined");

    private readonly PaymentMockCharges _charges = new();

    [Theory]
    [InlineData("tok_success", "succeeded")]
    [InlineData("tok_declined", "declined")]
    public void Repeated_key_returns_the_original_charge(string token, string status)
    {
        var first = _charges.Charge("key", Card(token), 100m);
        var second = _charges.Charge("key", Card(token), 100m);

        Assert.Equal(status, first!.Value.Charge.Status);
        Assert.True(first.Value.IsNew);
        Assert.Equal(first.Value.Charge, second!.Value.Charge);
        Assert.False(second.Value.IsNew);
    }

    [Fact]
    public void New_key_makes_a_new_charge()
    {
        var first = _charges.Charge("key-1", Success, 100m);
        var second = _charges.Charge("key-2", Success, 100m);

        Assert.NotEqual(first!.Value.Charge.Id, second!.Value.Charge.Id);
    }

    [Fact]
    public void Key_cannot_be_reused_for_a_different_charge()
    {
        _charges.Charge("key", Success, 100m);

        Assert.Null(_charges.Charge("key", Success, 200m));
        Assert.Null(_charges.Charge("key", Declined, 100m));
    }

    private static PaymentMockCard Card(string token) => PaymentMockData.Cards.Single(c => c.Token == token);
}
