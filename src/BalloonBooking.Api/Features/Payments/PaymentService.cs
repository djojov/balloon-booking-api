using BalloonBooking.Api.Data;
using BalloonBooking.Api.Data.Entities;
using BalloonBooking.Api.Features.Bookings;
using BalloonBooking.Api.Integrations.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace BalloonBooking.Api.Features.Payments;

/// <summary>
/// Pays for a booking in three parts: save the payment as pending, charge the card, save the result.
/// The charge runs outside any transaction, so a slow provider never keeps database rows locked.
/// If anything breaks in between, the payment stays pending and repeating the request
/// with the same key picks it up again.
/// </summary>
public class PaymentService(
    AppDbContext dbContext,
    PaymentClient paymentClient,
    TimeProvider timeProvider,
    IOptions<BookingOptions> options,
    ILogger<PaymentService> logger)
{
    private const string IdempotencyKeyIndex = "ix_payments_idempotency_key";

    public async Task<PayBookingResult> PayAsync(
        int bookingId, Guid idempotencyKey, string token, CancellationToken ct)
    {
        var (payment, finished) = await StartAsync(bookingId, idempotencyKey, ct);
        if (payment is null)
        {
            return finished!;
        }

        // From here on the caller's cancellation is ignored: the card may be charged, so the result
        // must be saved even if the customer closes the page. The client's own timeout still applies.
        var charge = await paymentClient.ChargeAsync(
            token, payment.Amount, idempotencyKey, CancellationToken.None);

        return await FinishAsync(bookingId, payment.Id, charge, CancellationToken.None);
    }

    /// <summary>Returns a pending payment to charge, or the result if there is nothing to charge.</summary>
    private async Task<(Payment? Payment, PayBookingResult? Finished)> StartAsync(
        int bookingId, Guid idempotencyKey, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        var booking = await LockBookingAsync(bookingId, ct);
        if (booking is null)
        {
            return (null, new PayBookingResult.BookingNotFound());
        }

        // Checked before the booking's status: a repeated request must get its own result back,
        // also after the booking was confirmed or its hold ended.
        var existing = await dbContext.Payments.FirstOrDefaultAsync(p => p.IdempotencyKey == idempotencyKey, ct);
        if (existing is not null)
        {
            if (existing.BookingId != bookingId)
            {
                return (null, new PayBookingResult.Rejected(PaymentProblem.IdempotencyKeyReused));
            }

            // Still pending means we never learned the result: ask the provider again.
            return existing.Status == PaymentStatus.Pending
                ? (existing, null)
                : (null, ToResult(existing, booking));
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (await FindProblemAsync(booking, now, ct) is { } problem)
        {
            return (null, new PayBookingResult.Rejected(problem));
        }

        // The hold must outlast the charge, or someone else could take the day meanwhile.
        var minimumHold = now.AddMinutes(options.Value.PaymentHoldMinutes);
        if (booking.ExpiresAt < minimumHold)
        {
            booking.ExpiresAt = minimumHold;
        }

        var payment = new Payment
        {
            BookingId = bookingId,
            Amount = booking.TotalPrice,
            IdempotencyKey = idempotencyKey,
            Status = PaymentStatus.Pending,
        };
        dbContext.Payments.Add(payment);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        // The lock covers one booking; this is the same key used for another one at the same moment.
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: IdempotencyKeyIndex,
        })
        {
            return (null, new PayBookingResult.Rejected(PaymentProblem.IdempotencyKeyReused));
        }

        await transaction.CommitAsync(ct);
        return (payment, null);
    }

    private async Task<PaymentProblem?> FindProblemAsync(Booking booking, DateTime now, CancellationToken ct)
    {
        switch (booking.Status)
        {
            case BookingStatus.Confirmed:
                return PaymentProblem.AlreadyPaid;
            case BookingStatus.Cancelled:
                return PaymentProblem.BookingCancelled;
            case BookingStatus.Expired:
            case BookingStatus.Pending when booking.ExpiresAt <= now:
                return PaymentProblem.BookingExpired;
        }

        // Its card may already be charged, so a second payment has to wait for its result.
        var isInProgress = await dbContext.Payments.AnyAsync(
            p => p.BookingId == booking.Id && p.Status == PaymentStatus.Pending, ct);

        return isInProgress ? PaymentProblem.PaymentInProgress : null;
    }

    private async Task<PayBookingResult> FinishAsync(
        int bookingId, int paymentId, ChargeResult charge, CancellationToken ct)
    {
        // Forget what was loaded before the charge; the rows may have changed since.
        dbContext.ChangeTracker.Clear();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        var booking = await LockBookingAsync(bookingId, ct)
            ?? throw new InvalidOperationException($"Booking {bookingId} disappeared during payment.");
        var payment = await dbContext.Payments.SingleAsync(p => p.Id == paymentId, ct);

        // A simultaneous request with the same key (a double click) may have saved the result first.
        if (payment.Status == PaymentStatus.Pending)
        {
            Apply(charge, payment, booking);
            await dbContext.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return ToResult(payment, booking);
    }

    private void Apply(ChargeResult charge, Payment payment, Booking booking)
    {
        switch (charge)
        {
            case ChargeResult.Succeeded succeeded:
                payment.Status = PaymentStatus.Succeeded;
                payment.ProviderReference = succeeded.ProviderReference;

                // Still pending means the day is still ours, even if the deadline has passed:
                // it only becomes expired when someone else books the day.
                if (booking.Status == BookingStatus.Pending)
                {
                    booking.Status = BookingStatus.Confirmed;
                    booking.ExpiresAt = null;
                }
                else
                {
                    logger.LogError(
                        "Refund needed: payment {PaymentId} ({ProviderReference}) succeeded, but booking {BookingId} is {BookingStatus}",
                        payment.Id, payment.ProviderReference, booking.Id, booking.Status);
                }

                break;

            case ChargeResult.Declined declined:
                payment.Status = PaymentStatus.Declined;
                payment.ProviderReference = declined.ProviderReference;
                break;

            case ChargeResult.Failed:
                payment.Status = PaymentStatus.Failed;
                break;

            case ChargeResult.Unknown:
                break; // stays pending
        }
    }

    // Built only from what is stored, so a repeated request gets the same answer.
    private static PayBookingResult ToResult(Payment payment, Booking booking)
    {
        var response = new PaymentResponse(payment.Id, booking.Id, payment.Amount, payment.Status, booking.Status);

        return payment.Status switch
        {
            PaymentStatus.Succeeded when booking.Status == BookingStatus.Confirmed => new PayBookingResult.Paid(response),
            PaymentStatus.Succeeded => new PayBookingResult.Rejected(PaymentProblem.DayLost),
            PaymentStatus.Declined => new PayBookingResult.Rejected(PaymentProblem.CardDeclined),
            PaymentStatus.Failed => new PayBookingResult.Rejected(PaymentProblem.PaymentRefused),
            PaymentStatus.Pending => new PayBookingResult.ResultUnknown(response),
            _ => throw new InvalidOperationException($"Unexpected payment status {payment.Status}."),
        };
    }

    // FOR UPDATE locks the row until the transaction ends, so requests for the same booking take turns.
    // EF has no equivalent. ToList, because anything composed on top would wrap the SQL in a subquery.
    private async Task<Booking?> LockBookingAsync(int bookingId, CancellationToken ct)
    {
        var bookings = await dbContext.Bookings
            .FromSql($"SELECT * FROM bookings WHERE id = {bookingId} FOR UPDATE")
            .ToListAsync(ct);

        return bookings.SingleOrDefault();
    }
}
