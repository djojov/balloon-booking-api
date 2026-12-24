using BalloonBooking.Api.Data.Entities;

namespace BalloonBooking.Api.Features.Bookings;

/// <summary>The pricing rule. No database access, like FlightAvailability.</summary>
public static class BookingPrice
{
    public static decimal Calculate(decimal flightPrice, PricingMode pricingMode, int passengers) =>
        pricingMode switch
        {
            PricingMode.PerPassenger => flightPrice * passengers,
            PricingMode.PerFlight => flightPrice,
            _ => throw new ArgumentOutOfRangeException(nameof(pricingMode), pricingMode, null),
        };
}
