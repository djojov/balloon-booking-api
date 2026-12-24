using BalloonBooking.Api.Features.Flights;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BalloonBooking.Api.Features.Bookings;

public static class BookingEndpoints
{
    public static void MapBookingEndpoints(this IEndpointRouteBuilder app)
    {
        var bookings = app.MapGroup("/bookings").WithTags("Bookings");

        // ProblemHttpResult can have any status code, so the OpenAPI document needs these spelled out.
        bookings.MapPost("/", CreateBooking)
            .WithName("CreateBooking")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<Results<Created<BookingResponse>, NotFound, ProblemHttpResult>> CreateBooking(
        CreateBookingRequest request, BookingService bookingService, CancellationToken ct)
    {
        var result = await bookingService.CreateAsync(request, ct);

        return result switch
        {
            // No Location header until GET /bookings/{id} exists.
            CreateBookingResult.Created created => TypedResults.Created((string?)null, created.Booking),
            CreateBookingResult.FlightNotFound => TypedResults.NotFound(),
            CreateBookingResult.Unavailable unavailable => FlightUnavailable(unavailable.Reasons),
            _ => throw new InvalidOperationException($"Unexpected result {result.GetType().Name}."),
        };
    }

    private static ProblemHttpResult FlightUnavailable(List<UnavailabilityReason> reasons)
    {
        // 409 only if the day's current state is the whole problem. If the request also breaks
        // the flight's own rules, it would fail on a free day too, so 422 wins.
        var isOnlyConflict = reasons.All(r =>
            r is UnavailabilityReason.AlreadyBooked or UnavailabilityReason.PilotDayOff);

        return TypedResults.Problem(
            title: "The flight can't be booked for this date and group size.",
            statusCode: isOnlyConflict
                ? StatusCodes.Status409Conflict
                : StatusCodes.Status422UnprocessableEntity,
            extensions: new Dictionary<string, object?> { ["reasons"] = reasons });
    }
}
