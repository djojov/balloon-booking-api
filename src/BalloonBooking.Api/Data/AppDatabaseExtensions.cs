using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace BalloonBooking.Api.Data;

public static class AppDatabaseExtensions
{
    /// <summary>The Postgres setup, shared by the app and the database tests so they can't differ.</summary>
    public static DbContextOptionsBuilder UseAppDatabase(this DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString, npgsql => npgsql
                // Native Postgres enums; labels become snake_case ('per_passenger').
                .MapEnum<PricingMode>("pricing_mode")
                .MapEnum<FlightType>("flight_type")
                .MapEnum<BookingStatus>("booking_status")
                .MapEnum<PaymentStatus>("payment_status"))
            .UseSnakeCaseNamingConvention();
}
