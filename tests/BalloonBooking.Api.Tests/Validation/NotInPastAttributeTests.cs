using System.ComponentModel.DataAnnotations;
using BalloonBooking.Api.Validation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace BalloonBooking.Api.Tests.Validation;

public class NotInPastAttributeTests
{
    private static readonly DateOnly Today = new(2027, 6, 15);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void Today_and_later_are_valid(int daysFromToday, bool isValid)
    {
        Assert.Equal(isValid, IsValid(Today.AddDays(daysFromToday)));
    }

    [Fact]
    public void Missing_date_is_left_to_Required()
    {
        Assert.True(IsValid(null));
    }

    private static bool IsValid(DateOnly? date)
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 6, 15, 12, 0, 0, TimeSpan.Zero));
        using var services = new ServiceCollection().AddSingleton<TimeProvider>(clock).BuildServiceProvider();
        var context = new ValidationContext(new object(), services, items: null);

        return new NotInPastAttribute().GetValidationResult(date, context) == ValidationResult.Success;
    }
}
