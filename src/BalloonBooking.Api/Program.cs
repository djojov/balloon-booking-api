using System.Text.Json;
using System.Text.Json.Serialization;
using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Seed;
using BalloonBooking.Api.Features.Balloons;
using BalloonBooking.Api.Features.Bookings;
using BalloonBooking.Api.Features.Flights;
using BalloonBooking.Api.Features.Payments;
using BalloonBooking.Api.Integrations.Payments;
using BalloonBooking.Api.Integrations.Reviews;
using BalloonBooking.Api.Mocks.Payments;
using BalloonBooking.Api.Mocks.Trustpilot;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");

builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContext<AppDbContext>((serviceProvider, options) =>
{
    options.UseAppDatabase(connectionString);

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

builder.Services.AddOptions<BookingOptions>()
    .BindConfiguration(BookingOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<PaymentService>();

// Review provider: options validated at startup, so a missing or broken URL fails fast
// instead of on the first balloon detail.
builder.Services.AddOptions<ReviewsOptions>()
    .BindConfiguration(ReviewsOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHttpClient<ReviewsClient>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<ReviewsOptions>>().Value;

    // A trailing slash keeps the base path: without it, "…/mock/trustpilot" + "v1/…"
    // would resolve to "…/mock/v1/…".
    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
});

// Payment provider: same setup as the review provider.
builder.Services.AddOptions<PaymentsOptions>()
    .BindConfiguration(PaymentsOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddHttpClient<PaymentClient>((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<PaymentsOptions>>().Value;

    client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
});

// The mocked payment provider's memory; its endpoints are mapped only in Development.
if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<PaymentMockCharges>();
}

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

// Enums as snake_case strings in JSON ("per_passenger"), matching the database labels.
// The OpenAPI document picks this up too, so enum schemas list the string values.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));

    // The built-in validation names fields after the C# property ("FlightDate");
    // clients should see the name they sent ("flightDate").
    options.SerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
});

// Checks the validation attributes on request bodies before the endpoint runs.
builder.Services.AddValidation();

// Error responses get a standard JSON body (RFC 9457) instead of an empty one.
builder.Services.AddProblemDetails();

builder.Services.AddOpenApi();

var app = builder.Build();

// Unhandled exceptions become a plain 500 in the same format, without internals.
// Development keeps the developer exception page, which shows the stack trace.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
}

// Adds that body to error responses without one, e.g. a 404 or an unparseable query parameter.
app.UseStatusCodePages();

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

    // Mocked third-party providers, called over HTTP like the real ones.
    app.MapTrustpilotMock();
    app.MapPaymentMock();
}

app.MapHealthChecks("/health");
app.MapBalloonEndpoints();
app.MapFlightEndpoints();
app.MapBookingEndpoints();
app.MapPaymentEndpoints();

app.Run();
