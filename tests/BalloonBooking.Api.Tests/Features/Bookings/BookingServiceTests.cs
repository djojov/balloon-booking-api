using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Entities;
using BalloonBooking.Api.Features.Bookings;
using BalloonBooking.Api.Features.Flights;
using BalloonBooking.Api.Tests.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace BalloonBooking.Api.Tests.Features.Bookings;

/// <summary>
/// Runs against a real Postgres, because the double booking guarantee is a Postgres index.
/// Every test adds its own balloon and customer, so tests sharing the database don't affect each other.
/// </summary>
public class BookingServiceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Now = new(2027, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FlightDate = new(2027, 6, 15);

    private readonly FakeTimeProvider _clock = new(Now);

    [Fact]
    public async Task Creates_a_pending_booking_that_holds_the_day()
    {
        var flight = await AddFlightAsync(price: 150m);
        var email = NewEmail();

        var result = await CreateAsync(Request(flight.Id, email.ToUpperInvariant(), passengers: 3));

        var response = Assert.IsType<CreateBookingResult.Created>(result).Booking;
        await using var dbContext = postgres.CreateDbContext(_clock);
        var booking = await dbContext.Bookings.Include(b => b.Customer).SingleAsync(b => b.Id == response.Id);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Equal(Now.UtcDateTime.AddMinutes(15), booking.ExpiresAt);
        Assert.Equal(450m, booking.TotalPrice);
        Assert.Equal(flight.BalloonId, booking.BalloonId);
        Assert.Equal(email, booking.Customer.Email); // stored lowercase
    }

    [Fact]
    public async Task Unknown_flight_is_not_found()
    {
        Assert.IsType<CreateBookingResult.FlightNotFound>(await CreateAsync(Request(int.MaxValue)));
    }

    [Fact]
    public async Task Unavailable_flight_returns_every_reason_and_saves_nothing()
    {
        var flight = await AddFlightAsync(dayOff: FlightDate);
        var email = NewEmail();

        var result = await CreateAsync(Request(flight.Id, email, passengers: 7));

        AssertUnavailable(result, UnavailabilityReason.PilotDayOff, UnavailabilityReason.GroupTooLarge);
        await using var dbContext = postgres.CreateDbContext(_clock);
        Assert.False(await dbContext.Customers.AnyAsync(c => c.Email == email));
    }

    [Fact]
    public async Task Active_hold_blocks_the_day()
    {
        var flight = await AddFlightAsync();
        await CreateAsync(Request(flight.Id));

        _clock.Advance(TimeSpan.FromMinutes(14));

        AssertUnavailable(await CreateAsync(Request(flight.Id)), UnavailabilityReason.AlreadyBooked);
    }

    [Fact]
    public async Task Expired_hold_frees_the_day()
    {
        var flight = await AddFlightAsync();
        var first = Assert.IsType<CreateBookingResult.Created>(await CreateAsync(Request(flight.Id)));

        _clock.Advance(TimeSpan.FromMinutes(15));

        Assert.IsType<CreateBookingResult.Created>(await CreateAsync(Request(flight.Id)));
        await using var dbContext = postgres.CreateDbContext(_clock);
        var firstBooking = await dbContext.Bookings.SingleAsync(b => b.Id == first.Booking.Id);
        Assert.Equal(BookingStatus.Expired, firstBooking.Status);
    }

    [Fact]
    public async Task Same_email_reuses_the_customer_and_keeps_the_new_contact_on_the_booking()
    {
        var flight = await AddFlightAsync();
        var email = NewEmail();
        await CreateAsync(Request(flight.Id, email, phoneNumber: "111"));

        var second = Assert.IsType<CreateBookingResult.Created>(await CreateAsync(
            Request(flight.Id, email, phoneNumber: "222") with { FlightDate = FlightDate.AddDays(1) }));

        await using var dbContext = postgres.CreateDbContext(_clock);
        var customer = await dbContext.Customers.Include(c => c.Bookings).SingleAsync(c => c.Email == email);
        Assert.Equal("111", customer.PhoneNumber);
        Assert.Equal(2, customer.Bookings.Count);
        Assert.Equal("222", customer.Bookings.Single(b => b.Id == second.Booking.Id).ContactPhoneNumber);
    }

    // The day is taken between our availability check and our insert, so only the index can catch it.
    [Fact]
    public async Task Losing_the_race_for_a_day_returns_already_booked()
    {
        var flight = await AddFlightAsync();
        var email = NewEmail();

        // The rival has inserted a booking but not committed: our check can't see it yet.
        await using var rival = postgres.CreateDbContext(_clock);
        await using var rivalTransaction = await rival.Database.BeginTransactionAsync();
        rival.Bookings.Add(new Booking
        {
            Customer = new Customer { FirstName = "Rival", LastName = "R", Email = NewEmail(), PhoneNumber = "1" },
            FlightId = flight.Id,
            BalloonId = flight.BalloonId,
            FlightDate = FlightDate,
            Passengers = 2,
            TotalPrice = 100m,
            ContactFirstName = "Rival",
            ContactLastName = "R",
            ContactPhoneNumber = "1",
            Status = BookingStatus.Confirmed,
        });
        await rival.SaveChangesAsync();

        var ourBooking = CreateAsync(Request(flight.Id, email));
        await WaitUntilBlockedAsync(rival, ourBooking);
        await rivalTransaction.CommitAsync();

        AssertUnavailable(await ourBooking, UnavailabilityReason.AlreadyBooked);
        await using var dbContext = postgres.CreateDbContext(_clock);
        Assert.False(await dbContext.Customers.AnyAsync(c => c.Email == email)); // rolled back too
    }

    [Fact]
    public async Task Simultaneous_first_bookings_with_one_email_share_one_customer()
    {
        var email = NewEmail();
        var flights = new List<Flight>();
        for (var i = 0; i < 8; i++)
        {
            flights.Add(await AddFlightAsync());
        }

        var results = await Task.WhenAll(flights.Select(f => CreateAsync(Request(f.Id, email))));

        Assert.All(results, r => Assert.IsType<CreateBookingResult.Created>(r));
        await using var dbContext = postgres.CreateDbContext(_clock);
        Assert.Equal(8, await dbContext.Bookings.CountAsync(b => b.Customer.Email == email));
    }

    // A context per call, like one HTTP request.
    private async Task<CreateBookingResult> CreateAsync(CreateBookingRequest request)
    {
        await using var dbContext = postgres.CreateDbContext(_clock);
        var service = new BookingService(dbContext, _clock, Options.Create(new BookingOptions { HoldMinutes = 15 }));
        return await service.CreateAsync(request, CancellationToken.None);
    }

    private async Task<Flight> AddFlightAsync(decimal price = 100m, DateOnly? dayOff = null)
    {
        var flight = new Flight
        {
            Title = "Test flight",
            Price = price,
            PricingMode = PricingMode.PerPassenger,
            MinPassengers = 1,
            MaxPassengers = 6,
            FlightType = FlightType.Regular,
            Balloon = new Balloon
            {
                Title = "Test balloon",
                Pilot = new Pilot
                {
                    FirstName = "Test",
                    LastName = "Pilot",
                    Email = "pilot@example.com",
                    PhoneNumber = "1",
                    DaysOff = dayOff is { } day ? [new PilotDayOff { DayOff = day }] : [],
                },
            },
        };

        await using var dbContext = postgres.CreateDbContext(_clock);
        dbContext.Flights.Add(flight);
        await dbContext.SaveChangesAsync();
        return flight;
    }

    // Waits until our insert is stuck behind the rival's uncommitted one.
    private async Task WaitUntilBlockedAsync(AppDbContext rival, Task ourBooking)
    {
        var rivalPid = ((NpgsqlConnection)rival.Database.GetDbConnection()).ProcessID;
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE @pid = ANY (pg_blocking_pids(pid)))", connection);
        command.Parameters.AddWithValue("pid", rivalPid);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!(bool)(await command.ExecuteScalarAsync(timeout.Token))!)
        {
            Assert.False(ourBooking.IsCompleted, "The booking finished without waiting for the rival.");
            await Task.Delay(20, timeout.Token);
        }
    }

    private static CreateBookingRequest Request(
        int flightId, string? email = null, int passengers = 2, string phoneNumber = "111") =>
        new(flightId, FlightDate, passengers, "Ana", "Anić", email ?? NewEmail(), phoneNumber);

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static void AssertUnavailable(CreateBookingResult result, params UnavailabilityReason[] reasons) =>
        Assert.Equal(reasons, Assert.IsType<CreateBookingResult.Unavailable>(result).Reasons);
}
