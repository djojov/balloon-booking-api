using System.ComponentModel;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace BalloonBooking.Api.Features.Payments;

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var payments = app.MapGroup("/bookings/{bookingId:int}/payments").WithTags("Payments");

        payments.MapPost("/", CreatePayment)
            .WithName("CreatePayment")
            .ProducesProblem(StatusCodes.Status402PaymentRequired)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<Results<
        Created<PaymentResponse>,
        Accepted<PaymentResponse>,
        NotFound,
        ValidationProblem,
        ProblemHttpResult>> CreatePayment(
            int bookingId,
            [FromHeader(Name = "Idempotency-Key")]
            [Description("A new UUID per payment attempt. Repeat it to retry after a 202 or a lost response.")]
            Guid? idempotencyKey,
            CreatePaymentRequest request,
            PaymentService paymentService,
            CancellationToken ct)
    {
        if (idempotencyKey is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["idempotencyKey"] = ["The Idempotency-Key header is required."],
            });
        }

        var result = await paymentService.PayAsync(bookingId, idempotencyKey.Value, request.Token, ct);

        return result switch
        {
            PayBookingResult.Paid paid => TypedResults.Created((string?)null, paid.Payment),
            PayBookingResult.ResultUnknown unknown => TypedResults.Accepted((string?)null, unknown.Payment),
            PayBookingResult.BookingNotFound => TypedResults.NotFound(),
            PayBookingResult.Rejected rejected => Problem(rejected.Problem),
            _ => throw new InvalidOperationException($"Unexpected result {result.GetType().Name}."),
        };
    }

    private static ProblemHttpResult Problem(PaymentProblem problem)
    {
        var (statusCode, title) = problem switch
        {
            PaymentProblem.CardDeclined =>
                (StatusCodes.Status402PaymentRequired, "The card was declined. Try again with a new Idempotency-Key."),
            PaymentProblem.PaymentRefused =>
                (StatusCodes.Status422UnprocessableEntity, "The payment provider refused the payment. Check the token."),
            PaymentProblem.IdempotencyKeyReused =>
                (StatusCodes.Status422UnprocessableEntity, "The Idempotency-Key was already used for another booking."),
            PaymentProblem.BookingExpired =>
                (StatusCodes.Status409Conflict, "The booking has expired."),
            PaymentProblem.BookingCancelled =>
                (StatusCodes.Status409Conflict, "The booking is cancelled."),
            PaymentProblem.AlreadyPaid =>
                (StatusCodes.Status409Conflict, "The booking is already paid."),
            PaymentProblem.PaymentInProgress =>
                (StatusCodes.Status409Conflict, "Another payment of this booking has no result yet. Repeat it with its own Idempotency-Key."),
            PaymentProblem.DayLost =>
                (StatusCodes.Status409Conflict, "The card was charged, but the day is no longer available. The payment has to be refunded."),
            _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, null),
        };

        return TypedResults.Problem(
            title: title,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = problem });
    }
}
