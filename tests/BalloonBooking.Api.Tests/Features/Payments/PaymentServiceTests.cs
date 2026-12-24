using System.Net;
using System.Text;
using BalloonBooking.Api.Data.Entities;
using BalloonBooking.Api.Features.Bookings;
using BalloonBooking.Api.Features.Payments;
using BalloonBooking.Api.Integrations.Payments;
using BalloonBooking.Api.Tests.Database;
using BalloonBooking.Api.Tests.Integrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace BalloonBooking.Api.Tests.Features.Payments;

/// <summary>Real Postgres and the real PaymentClient; only the provider's answers are faked.</summary>
public class PaymentServiceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly DateTimeOffset Now = new(2027, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FlightDate = new(2027, 6, 15);

    private readonly FakeTimeProvider _clock = new(Now);

    // What the provider answers next, and how often it was asked.
    private Func<Task<HttpResponseMessage>> _provider = Succeeds;
    private int _providerCalls;

    [Fact]
    public async Task Successful_payment_confirms_the_booking()
    {
        var booking = await AddBookingAsync();

        var paid = Assert.IsType<PayBookingResult.Paid>(await PayAsync(booking.Id));

        Assert.Equal(300m, paid.Payment.Amount);
        Assert.Equal(PaymentStatus.Succeeded, paid.Payment.Status);
        Assert.Equal(BookingStatus.Confirmed, paid.Payment.BookingStatus);
        var saved = await LoadAsync(booking.Id);
        Assert.Equal(BookingStatus.Confirmed, saved.Status);
        Assert.Null(saved.ExpiresAt);
        Assert.Equal("pay_1", Assert.Single(saved.Payments).ProviderReference);
    }

    [Fact]
    public async Task Declined_payment_can_be_tried_again_with_a_new_key()
    {
        var booking = await AddBookingAsync();

        _provider = Declines;
        AssertRejected(PaymentProblem.CardDeclined, await PayAsync(booking.Id));
        Assert.Equal(BookingStatus.Pending, (await LoadAsync(booking.Id)).Status);

        _provider = Succeeds;
        Assert.IsType<PayBookingResult.Paid>(await PayAsync(booking.Id));
        Assert.Equal(
            [PaymentStatus.Declined, PaymentStatus.Succeeded],
            (await LoadAsync(booking.Id)).Payments.OrderBy(p => p.Id).Select(p => p.Status));
    }

    [Fact]
    public async Task Refused_payment_is_saved_as_failed()
    {
        var booking = await AddBookingAsync();
        _provider = Refuses;

        AssertRejected(PaymentProblem.PaymentRefused, await PayAsync(booking.Id));

        Assert.Equal(PaymentStatus.Failed, Assert.Single((await LoadAsync(booking.Id)).Payments).Status);
    }

    [Fact]
    public async Task Unknown_result_is_resolved_by_repeating_the_same_key()
    {
        var booking = await AddBookingAsync();
        var key = Guid.NewGuid();
        _provider = BreaksDown;

        var unknown = Assert.IsType<PayBookingResult.ResultUnknown>(await PayAsync(booking.Id, key));
        Assert.Equal(PaymentStatus.Pending, unknown.Payment.Status);

        // Another key could charge a second time, so it isn't sent to the provider.
        AssertRejected(PaymentProblem.PaymentInProgress, await PayAsync(booking.Id));
        Assert.Equal(1, _providerCalls);

        _provider = Succeeds;
        Assert.IsType<PayBookingResult.Paid>(await PayAsync(booking.Id, key));
        Assert.Single((await LoadAsync(booking.Id)).Payments);
    }

    [Fact]
    public async Task Repeating_a_finished_payment_returns_its_result_without_charging()
    {
        var booking = await AddBookingAsync();
        var key = Guid.NewGuid();

        var first = await PayAsync(booking.Id, key);
        var second = await PayAsync(booking.Id, key);

        Assert.Equal(first, second);
        Assert.Equal(1, _providerCalls);
    }

    [Fact]
    public async Task Key_of_another_booking_is_rejected()
    {
        var key = Guid.NewGuid();
        await PayAsync((await AddBookingAsync()).Id, key);

        AssertRejected(
            PaymentProblem.IdempotencyKeyReused, await PayAsync((await AddBookingAsync()).Id, key));
    }

    [Theory]
    [InlineData(1, 5)] // extended
    [InlineData(10, 10)] // long enough already, not shortened
    public async Task Hold_has_at_least_five_minutes_during_the_charge(int minutesLeft, int expected)
    {
        var booking = await AddBookingAsync(minutesLeft: minutesLeft);
        DateTime? duringCharge = null;
        _provider = async () =>
        {
            duringCharge = (await LoadAsync(booking.Id)).ExpiresAt;
            return await Succeeds();
        };

        await PayAsync(booking.Id);

        Assert.Equal(Now.UtcDateTime.AddMinutes(expected), duringCharge);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, 15, PaymentProblem.AlreadyPaid)]
    [InlineData(BookingStatus.Cancelled, 15, PaymentProblem.BookingCancelled)]
    [InlineData(BookingStatus.Expired, 0, PaymentProblem.BookingExpired)]
    [InlineData(BookingStatus.Pending, 0, PaymentProblem.BookingExpired)] // not marked as expired yet
    public async Task Booking_that_cannot_be_paid_is_rejected_without_charging(
        BookingStatus status, int minutesLeft, PaymentProblem expected)
    {
        var booking = await AddBookingAsync(status, minutesLeft);

        AssertRejected(expected, await PayAsync(booking.Id));

        Assert.Equal(0, _providerCalls);
    }

    [Fact]
    public async Task Unknown_booking_is_not_found()
    {
        Assert.IsType<PayBookingResult.BookingNotFound>(await PayAsync(int.MaxValue));
    }

    [Fact]
    public async Task Late_success_confirms_the_booking_if_the_day_is_still_free()
    {
        var booking = await AddBookingAsync();
        var key = Guid.NewGuid();
        _provider = BreaksDown;
        await PayAsync(booking.Id, key);
        _clock.Advance(TimeSpan.FromHours(1));

        _provider = Succeeds;

        Assert.IsType<PayBookingResult.Paid>(await PayAsync(booking.Id, key));
    }

    [Fact]
    public async Task Late_success_is_kept_for_a_refund_if_someone_else_got_the_day()
    {
        var booking = await AddBookingAsync();
        var key = Guid.NewGuid();
        _provider = BreaksDown;
        await PayAsync(booking.Id, key);
        _clock.Advance(TimeSpan.FromHours(1));
        await using (var dbContext = postgres.CreateDbContext(_clock))
        {
            var rival = await new BookingService(dbContext, _clock, Options.Create(new BookingOptions())).CreateAsync(
                new CreateBookingRequest(booking.FlightId, FlightDate, 2, "Rival", "R", NewEmail(), "1"), default);
            Assert.IsType<CreateBookingResult.Created>(rival);
        }

        _provider = Succeeds;

        AssertRejected(PaymentProblem.DayLost, await PayAsync(booking.Id, key));
        AssertRejected(PaymentProblem.DayLost, await PayAsync(booking.Id, key)); // the same answer again
        var saved = await LoadAsync(booking.Id);
        Assert.Equal(BookingStatus.Expired, saved.Status);
        Assert.Equal(PaymentStatus.Succeeded, Assert.Single(saved.Payments).Status);
    }

    // Both requests reach the provider, which charges once per key; only one of them saves the result.
    [Fact]
    public async Task Double_click_makes_one_payment()
    {
        var booking = await AddBookingAsync();
        var key = Guid.NewGuid();
        _provider = SucceedsOnceAllAsked(2);

        var results = await Task.WhenAll(PayAsync(booking.Id, key), PayAsync(booking.Id, key));

        Assert.All(results, r => Assert.IsType<PayBookingResult.Paid>(r));
        Assert.Single((await LoadAsync(booking.Id)).Payments);
    }

    [Fact]
    public async Task Simultaneous_payments_with_different_keys_charge_once()
    {
        var booking = await AddBookingAsync();

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PayAsync(booking.Id)));

        Assert.Single(results.OfType<PayBookingResult.Paid>());
        Assert.Equal(1, _providerCalls);
    }

    [Fact]
    public async Task Result_is_saved_when_the_customer_disconnects_during_the_charge()
    {
        var booking = await AddBookingAsync();
        using var customer = new CancellationTokenSource();
        _provider = () =>
        {
            customer.Cancel();
            return Succeeds();
        };

        await PayAsync(booking.Id, ct: customer.Token);

        Assert.Equal(BookingStatus.Confirmed, (await LoadAsync(booking.Id)).Status);
    }

    [Fact]
    public async Task Database_refuses_a_second_active_payment()
    {
        var booking = await AddBookingAsync();
        await PayAsync(booking.Id);

        await using var dbContext = postgres.CreateDbContext(_clock);
        dbContext.Payments.Add(new Payment
        {
            BookingId = booking.Id, Amount = 300m, IdempotencyKey = Guid.NewGuid(), Status = PaymentStatus.Pending,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    // A context per call, like one HTTP request.
    private async Task<PayBookingResult> PayAsync(int bookingId, Guid? key = null, CancellationToken ct = default)
    {
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            Interlocked.Increment(ref _providerCalls);
            return _provider();
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://provider.test/") };
        await using var dbContext = postgres.CreateDbContext(_clock);

        var service = new PaymentService(
            dbContext,
            new PaymentClient(httpClient, NullLogger<PaymentClient>.Instance),
            _clock,
            Options.Create(new BookingOptions { PaymentHoldMinutes = 5 }),
            NullLogger<PaymentService>.Instance);

        return await service.PayAsync(bookingId, key ?? Guid.NewGuid(), "tok_1", ct);
    }

    private async Task<Booking> AddBookingAsync(BookingStatus status = BookingStatus.Pending, int minutesLeft = 15)
    {
        var balloon = new Balloon
        {
            Title = "Test balloon",
            Pilot = new Pilot { FirstName = "Test", LastName = "Pilot", Email = "pilot@example.com", PhoneNumber = "1" },
        };
        var booking = new Booking
        {
            Customer = new Customer { FirstName = "Ana", LastName = "Anić", Email = NewEmail(), PhoneNumber = "1" },
            Balloon = balloon,
            Flight = new Flight
            {
                Balloon = balloon,
                Title = "Test flight",
                Price = 300m,
                PricingMode = PricingMode.PerFlight,
                MinPassengers = 1,
                MaxPassengers = 6,
                FlightType = FlightType.Regular,
            },
            FlightDate = FlightDate,
            Passengers = 2,
            TotalPrice = 300m,
            ContactFirstName = "Ana",
            ContactLastName = "Anić",
            ContactPhoneNumber = "1",
            Status = status,
            ExpiresAt = Now.UtcDateTime.AddMinutes(minutesLeft),
        };

        await using var dbContext = postgres.CreateDbContext(_clock);
        dbContext.Bookings.Add(booking);
        await dbContext.SaveChangesAsync();
        return booking;
    }

    private async Task<Booking> LoadAsync(int bookingId)
    {
        await using var dbContext = postgres.CreateDbContext(_clock);
        return await dbContext.Bookings.Include(b => b.Payments).SingleAsync(b => b.Id == bookingId);
    }

    private static Task<HttpResponseMessage> Succeeds() =>
        Answer(HttpStatusCode.OK, """{ "id": "pay_1", "status": "succeeded" }""");

    private static Task<HttpResponseMessage> Declines() =>
        Answer(HttpStatusCode.PaymentRequired, """{ "id": "pay_2", "status": "declined", "declineCode": "card_declined" }""");

    private static Task<HttpResponseMessage> Refuses() =>
        Answer(HttpStatusCode.BadRequest, """{ "errorCode": "invalid_token" }""");

    private static Task<HttpResponseMessage> BreaksDown() =>
        Answer(HttpStatusCode.InternalServerError, "{}");

    // Answers only once this many requests are waiting, so they really overlap.
    private static Func<Task<HttpResponseMessage>> SucceedsOnceAllAsked(int count)
    {
        var waiting = 0;
        var everyone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return async () =>
        {
            if (Interlocked.Increment(ref waiting) == count)
            {
                everyone.SetResult();
            }

            await everyone.Task.WaitAsync(TimeSpan.FromSeconds(10));
            return await Succeeds();
        };
    }

    private static Task<HttpResponseMessage> Answer(HttpStatusCode statusCode, string body) =>
        Task.FromResult(new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static void AssertRejected(PaymentProblem expected, PayBookingResult result) =>
        Assert.Equal(new PayBookingResult.Rejected(expected), result);
}
