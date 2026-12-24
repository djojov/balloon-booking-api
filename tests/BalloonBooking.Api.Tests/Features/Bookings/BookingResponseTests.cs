using BalloonBooking.Api.Data.Entities;
using BalloonBooking.Api.Features.Bookings;

namespace BalloonBooking.Api.Tests.Features.Bookings;

public class BookingResponseTests
{
    private static readonly DateTime Deadline = new(2027, 6, 1, 12, 15, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(-1, BookingStatus.Pending)]
    [InlineData(0, BookingStatus.Expired)] // the deadline itself no longer holds the day
    [InlineData(1, BookingStatus.Expired)]
    public void Pending_booking_is_expired_from_its_deadline(int secondsFromDeadline, BookingStatus expected)
    {
        Assert.Equal(expected, GetStatus(BookingStatus.Pending, Deadline, secondsFromDeadline));
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed)]
    [InlineData(BookingStatus.Cancelled)]
    public void Other_statuses_ignore_the_deadline(BookingStatus status)
    {
        Assert.Equal(status, GetStatus(status, Deadline, secondsFromDeadline: 1));
    }

    private static BookingStatus GetStatus(BookingStatus status, DateTime expiresAt, int secondsFromDeadline) =>
        new BookingResponse(1, 1, new DateOnly(2027, 6, 15), 2, 300m, status, expiresAt)
            .WithCurrentStatus(Deadline.AddSeconds(secondsFromDeadline)).Status;
}
