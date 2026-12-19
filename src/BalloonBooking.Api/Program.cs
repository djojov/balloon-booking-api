using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(connectionString, npgsql => npgsql
        // Native Postgres enums; labels become snake_case ('per_passenger').
        .MapEnum<PricingMode>("pricing_mode")
        .MapEnum<FlightType>("flight_type")
        .MapEnum<BookingStatus>("booking_status")
        .MapEnum<PaymentStatus>("payment_status"))
    .UseSnakeCaseNamingConvention());

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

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
}

app.MapHealthChecks("/health");

app.Run();
