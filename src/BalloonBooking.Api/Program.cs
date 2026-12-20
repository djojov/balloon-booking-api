using System.Text.Json;
using System.Text.Json.Serialization;
using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Entities;
using BalloonBooking.Api.Data.Seed;
using BalloonBooking.Api.Features.Balloons;
using BalloonBooking.Api.Features.Flights;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
{
    options
        .UseNpgsql(connectionString, npgsql => npgsql
            // Native Postgres enums; labels become snake_case ('per_passenger').
            .MapEnum<PricingMode>("pricing_mode")
            .MapEnum<FlightType>("flight_type")
            .MapEnum<BookingStatus>("booking_status")
            .MapEnum<PaymentStatus>("payment_status"))
        .UseSnakeCaseNamingConvention();

    // Demo data only in Development. EF runs these after migrations are applied:
    // the async one from MigrateAsync below, the sync one from `dotnet ef database update`.
    if (builder.Environment.IsDevelopment())
    {
        var timeProvider = serviceProvider.GetRequiredService<TimeProvider>();

        options
            .UseSeeding((context, _) =>
                SeedData.Seed((AppDbContext)context, timeProvider))
            .UseAsyncSeeding((context, _, cancellationToken) =>
                SeedData.SeedAsync((AppDbContext)context, timeProvider, cancellationToken));
    }
});

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

// Enums as snake_case strings in JSON ("per_passenger"), matching the database labels.
// The OpenAPI document picks this up too, so enum schemas list the string values.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower)));

builder.Services.AddOpenApi();

var app = builder.Build();

// Apply pending migrations on startup, so `docker compose up` is all it takes.
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // browsable API docs at /scalar
}

app.MapHealthChecks("/health");
app.MapBalloonEndpoints();
app.MapFlightEndpoints();

app.Run();
