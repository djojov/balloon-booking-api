using BalloonBooking.Api.Data.Entities;
using BalloonBooking.Api.Features.Bookings;

namespace BalloonBooking.Api.Tests.Features.Bookings;

public class BookingPriceTests
{
    [Fact]
    public void Per_passenger_price_is_multiplied_by_the_group_size()
    {
        Assert.Equal(449.97m, BookingPrice.Calculate(149.99m, PricingMode.PerPassenger, passengers: 3));
    }

    [Fact]
    public void Per_flight_price_ignores_the_group_size()
    {
        Assert.Equal(600m, BookingPrice.Calculate(600m, PricingMode.PerFlight, passengers: 3));
    }
}
