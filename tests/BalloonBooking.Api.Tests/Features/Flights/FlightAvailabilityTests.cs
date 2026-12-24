using BalloonBooking.Api.Features.Flights;

namespace BalloonBooking.Api.Tests.Features.Flights;

public class FlightAvailabilityTests
{
    private static readonly FlightSeasonResponse Summer = Season(6, 1, 7, 31);
    private static readonly FlightSeasonResponse Winter = Season(12, 1, 2, 28); // wraps over New Year

    [Fact]
    public void No_rule_broken_gives_no_reasons()
    {
        Assert.Empty(GetReasons());
    }

    [Fact]
    public void Pilot_day_off_makes_the_flight_unavailable()
    {
        Assert.Equal([UnavailabilityReason.PilotDayOff], GetReasons(isPilotDayOff: true));
    }

    [Fact]
    public void Existing_booking_makes_the_flight_unavailable()
    {
        Assert.Equal([UnavailabilityReason.AlreadyBooked], GetReasons(isAlreadyBooked: true));
    }

    // The default flight takes 2 to 6 passengers; both limits are allowed.
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void Group_within_the_limits_is_available(int passengers)
    {
        Assert.Empty(GetReasons(passengers: passengers));
    }

    [Fact]
    public void Group_below_the_minimum_is_too_small()
    {
        Assert.Equal([UnavailabilityReason.GroupTooSmall], GetReasons(passengers: 1));
    }

    [Fact]
    public void Group_above_the_maximum_is_too_large()
    {
        Assert.Equal([UnavailabilityReason.GroupTooLarge], GetReasons(passengers: 7));
    }

    [Theory]
    [InlineData("2027-05-31", false)]
    [InlineData("2027-06-01", true)] // first day
    [InlineData("2027-06-30", true)] // day 30 is above the start day, in the first month
    [InlineData("2027-07-01", true)]
    [InlineData("2027-07-31", true)] // last day
    [InlineData("2027-08-01", false)]
    [InlineData("2030-06-15", true)] // repeats every year
    public void Season_inside_one_year(string date, bool inSeason)
    {
        AssertSeason(Summer, date, inSeason);
    }

    [Theory]
    [InlineData("2027-11-30", false)]
    [InlineData("2027-12-01", true)] // first day
    [InlineData("2027-12-31", true)]
    [InlineData("2028-01-01", true)]
    [InlineData("2027-02-28", true)] // last day
    [InlineData("2027-03-01", false)]
    [InlineData("2027-06-15", false)]
    public void Season_wrapping_over_new_year(string date, bool inSeason)
    {
        AssertSeason(Winter, date, inSeason);
    }

    // Within one month only the day tells whether the season wraps.
    [Theory]
    [InlineData("2027-06-09", false)]
    [InlineData("2027-06-10", true)]
    [InlineData("2027-06-20", true)]
    [InlineData("2027-06-21", false)]
    public void Season_inside_one_month(string date, bool inSeason)
    {
        AssertSeason(Season(6, 10, 6, 20), date, inSeason);
    }

    [Theory]
    [InlineData("2028-02-29", true)] // leap year
    [InlineData("2028-03-01", false)]
    [InlineData("2027-02-28", true)] // not a leap year: ends on Feb 28
    [InlineData("2027-03-01", false)]
    public void Season_ending_on_feb_29(string date, bool inSeason)
    {
        AssertSeason(Season(12, 1, 2, 29), date, inSeason);
    }

    [Theory]
    [InlineData("2028-02-28", false)]
    [InlineData("2028-02-29", true)] // leap year
    [InlineData("2027-02-28", false)]
    [InlineData("2027-03-01", true)] // not a leap year: starts on Mar 1
    public void Season_starting_on_feb_29(string date, bool inSeason)
    {
        AssertSeason(Season(2, 29, 4, 30), date, inSeason);
    }

    [Fact]
    public void All_reasons_that_apply_are_returned()
    {
        var reasons = GetReasons(
            season: Summer,
            date: "2027-01-13",
            passengers: 10,
            isPilotDayOff: true,
            isAlreadyBooked: true);

        Assert.Equal(
            [
                UnavailabilityReason.PilotDayOff,
                UnavailabilityReason.AlreadyBooked,
                UnavailabilityReason.OutOfSeason,
                UnavailabilityReason.GroupTooLarge,
            ],
            reasons);
    }

    // Defaults describe an available flight, so each test sets only what it's about.
    private static List<UnavailabilityReason> GetReasons(
        FlightSeasonResponse? season = null,
        string date = "2027-06-15",
        int passengers = 4,
        bool isPilotDayOff = false,
        bool isAlreadyBooked = false) =>
        FlightAvailability.GetUnavailabilityReasons(
            minPassengers: 2,
            maxPassengers: 6,
            season: season,
            date: DateOnly.ParseExact(date, "yyyy-MM-dd"),
            passengers: passengers,
            isPilotDayOff: isPilotDayOff,
            isAlreadyBooked: isAlreadyBooked);

    private static void AssertSeason(FlightSeasonResponse season, string date, bool inSeason)
    {
        List<UnavailabilityReason> expected = inSeason ? [] : [UnavailabilityReason.OutOfSeason];

        Assert.Equal(expected, GetReasons(season: season, date: date));
    }

    private static FlightSeasonResponse Season(int startMonth, int startDay, int endMonth, int endDay) =>
        new(new MonthDayResponse(startMonth, startDay), new MonthDayResponse(endMonth, endDay));
}
