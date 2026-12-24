using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BalloonBooking.Api.Data.Seed;

/// <summary>
/// Demo data for Development. Runs only when the database is empty;
/// `docker compose down -v` resets and reseeds.
/// </summary>
public static class SeedData
{
    // Sync version: used by tooling such as `dotnet ef database update`.
    public static void Seed(AppDbContext db, TimeProvider timeProvider)
    {
        if (db.Pilots.Any())
        {
            return;
        }

        ReloadTypes(db);
        AddData(db, timeProvider);
        db.SaveChanges();
    }

    // Async version: used by the app on startup (Database.MigrateAsync).
    public static async Task SeedAsync(
        AppDbContext db, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        if (await db.Pilots.AnyAsync(cancellationToken))
        {
            return;
        }

        await ReloadTypesAsync(db, cancellationToken);
        AddData(db, timeProvider);
        await db.SaveChangesAsync(cancellationToken);
    }

    // On a fresh database, Npgsql loads the database's types when it first connects,
    // before the migration creates our enum types. Seeding runs inside the same Migrate call,
    // so the types must be reloaded or inserting an enum value fails ("flight_type could not be found").
    private static void ReloadTypes(AppDbContext db)
    {
        db.Database.OpenConnection();
        try
        {
            ((NpgsqlConnection)db.Database.GetDbConnection()).ReloadTypes();
        }
        finally
        {
            db.Database.CloseConnection();
        }
    }

    private static async Task ReloadTypesAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await ((NpgsqlConnection)db.Database.GetDbConnection()).ReloadTypesAsync(cancellationToken);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    // Builds the whole object graph once; both versions share it.
    // Only navigations are set: EF inserts in the right order and fills in ids and FKs.
    // Dates are relative to the day of seeding, so the demo scenarios stay in the future.
    private static void AddData(AppDbContext db, TimeProvider timeProvider)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        // Review profiles: one per business. The external ids look like TrustPilot business
        // unit ids; the mocked provider (Mocks/Trustpilot) decides its answer by them.
        // Balloons 1 and 3 get reviews, 2 and 4 have no profile (not_linked),
        // and 5-7 each trigger one provider failure (unavailable).
        var sunriseValleyReviews = new ReviewProfile
        {
            Source = "trustpilot",
            ExternalId = "5f3a9c1e2b4d6a8f0c1e3a5b",
            ProfileName = "Sunrise Valley Balloons",
            ProfileUrl = "https://www.trustpilot.com/review/sunrise-valley-balloons.example",
        };
        var lavenderCloudReviews = new ReviewProfile
        {
            Source = "trustpilot",
            ExternalId = "6a1b2c3d4e5f60718293a4b5",
            ProfileName = "Lavender Cloud Flights",
            ProfileUrl = "https://www.trustpilot.com/review/lavender-cloud-flights.example",
        };
        var notFoundReviews = new ReviewProfile // provider answers 404: profile not found
        {
            Source = "trustpilot",
            ExternalId = "7b2c3d4e5f6071829304b5c6",
            ProfileName = "Golden Horizon Balloons",
            ProfileUrl = "https://www.trustpilot.com/review/golden-horizon-balloons.example",
        };
        var serverErrorReviews = new ReviewProfile // provider answers 500
        {
            Source = "trustpilot",
            ExternalId = "8c3d4e5f607182930415c6d7",
            ProfileName = "Blue Lagoon Ballooning",
            ProfileUrl = "https://www.trustpilot.com/review/blue-lagoon-ballooning.example",
        };
        var slowReviews = new ReviewProfile // provider answers slower than our timeout
        {
            Source = "trustpilot",
            ExternalId = "9d4e5f60718293041526d7e8",
            ProfileName = "Morning Mist Air Tours",
            ProfileUrl = "https://www.trustpilot.com/review/morning-mist-air-tours.example",
        };

        // Balloon 1: regular flights, per passenger and a per-flight couples flight (min 2).
        var sunriseFlight = new Flight
        {
            Title = "1-hour sunrise flight over the valley",
            Description = "Lift off at dawn and watch the sun rise over the valley.",
            Price = 150.00m,
            PricingMode = PricingMode.PerPassenger,
            MinPassengers = 1,
            MaxPassengers = 8,
            FlightType = FlightType.Regular,
        };
        var couplesFlight = new Flight
        {
            Title = "Private flight for couples",
            Description = "The whole basket just for the two of you.",
            Price = 450.00m,
            PricingMode = PricingMode.PerFlight,
            MinPassengers = 2,
            MaxPassengers = 2,
            FlightType = FlightType.Regular,
        };
        var sunriseValley = new Balloon
        {
            Title = "Sunrise Valley",
            Description = "Classic red-and-gold balloon flying over the river valley.",
            ReviewProfile = sunriseValleyReviews,
            Photos = Photos("sunrise-valley", 3),
            Flights = [sunriseFlight, couplesFlight],
        };

        // Balloon 2: same pilot as balloon 1 (a day off blocks both), no review profile.
        var champagneSkies = new Balloon
        {
            Title = "Champagne Skies",
            Description = "Evening flights with a glass of champagne after landing.",
            Photos = Photos("champagne-skies", 2),
            Flights =
            [
                new Flight
                {
                    Title = "Champagne sunset flight",
                    Description = "Sunset flight with a champagne toast on landing.",
                    Price = 220.00m,
                    PricingMode = PricingMode.PerPassenger,
                    MinPassengers = 2,
                    MaxPassengers = 6,
                    FlightType = FlightType.Regular,
                },
            ],
        };

        // Balloon 3: seasonal flights, one inside a year and one wrapping New Year.
        var lavenderCloud = new Balloon
        {
            Title = "Lavender Cloud",
            Description = "Seasonal flights over lavender fields and snowy hills.",
            ReviewProfile = lavenderCloudReviews,
            Photos = Photos("lavender-cloud", 2),
            Flights =
            [
                new Flight
                {
                    Title = "Lavender fields flight",
                    Description = "Float over blooming lavender fields. Summer only.",
                    Price = 180.00m,
                    PricingMode = PricingMode.PerPassenger,
                    MinPassengers = 1,
                    MaxPassengers = 6,
                    FlightType = FlightType.Seasonal,
                    SeasonStartMonth = 6,
                    SeasonStartDay = 1,
                    SeasonEndMonth = 7,
                    SeasonEndDay = 31,
                },
                new Flight
                {
                    Title = "Winter wonderland flight",
                    Description = "Snow-covered hills from above. Runs over New Year.",
                    Price = 600.00m,
                    PricingMode = PricingMode.PerFlight,
                    MinPassengers = 1,
                    MaxPassengers = 4,
                    FlightType = FlightType.Seasonal,
                    SeasonStartMonth = 12,
                    SeasonStartDay = 1,
                    SeasonEndMonth = 2,
                    SeasonEndDay = 28,
                },
            ],
        };

        // Balloon 4: big group charter, no review profile.
        var northernStar = new Balloon
        {
            Title = "Northern Star",
            Description = "Large basket for groups and company events.",
            Photos = Photos("northern-star", 1),
            Flights =
            [
                new Flight
                {
                    Title = "Group charter",
                    Description = "Charter the whole balloon for your group.",
                    Price = 900.00m,
                    PricingMode = PricingMode.PerFlight,
                    MinPassengers = 4,
                    MaxPassengers = 10,
                    FlightType = FlightType.Regular,
                },
            ],
        };

        // Balloons 5-7: ordinary listings whose review profile makes the provider fail.
        var goldenHorizon = new Balloon
        {
            Title = "Golden Horizon",
            Description = "Relaxed morning flights over vineyards and rolling hills.",
            ReviewProfile = notFoundReviews,
            Photos = Photos("golden-horizon", 2),
            Flights = [RegularFlight("Vineyard morning flight", "Drift over the vineyards at first light.", 170.00m)],
        };
        var blueLagoon = new Balloon
        {
            Title = "Blue Lagoon",
            Description = "Flights along the lake shore with views of the lagoon.",
            ReviewProfile = serverErrorReviews,
            Photos = Photos("blue-lagoon", 2),
            Flights = [RegularFlight("Lake shore flight", "Follow the shoreline and land by the water.", 190.00m)],
        };
        var morningMist = new Balloon
        {
            Title = "Morning Mist",
            Description = "Early flights above the mist that fills the valley at dawn.",
            ReviewProfile = slowReviews,
            Photos = Photos("morning-mist", 2),
            Flights = [RegularFlight("Above the mist flight", "Rise through the morning mist into clear sky.", 160.00m)],
        };

        var pilots = new List<Pilot>
        {
            new()
            {
                FirstName = "Ana",
                LastName = "Petrović",
                Email = "ana.petrovic@example.com",
                PhoneNumber = "+381 60 111 2233",
                Balloons = [sunriseValley, champagneSkies],
                DaysOff = [new PilotDayOff { DayOff = today.AddDays(10) }],
            },
            new()
            {
                FirstName = "Luka",
                LastName = "Ilić",
                Email = "luka.ilic@example.com",
                PhoneNumber = "+381 60 444 5566",
                Balloons = [lavenderCloud],
                DaysOff = [new PilotDayOff { DayOff = today.AddDays(20), Reason = "Balloon maintenance" }],
            },
            new()
            {
                FirstName = "Mila",
                LastName = "Novak",
                Email = "mila.novak@example.com",
                PhoneNumber = "+381 60 777 8899",
                Balloons = [northernStar],
                DaysOff = [new PilotDayOff { DayOff = today.AddDays(14), Reason = "Pilot training" }],
            },
            new()
            {
                FirstName = "Marko",
                LastName = "Jovanović",
                Email = "marko.jovanovic@example.com",
                PhoneNumber = "+381 60 222 3344",
                Balloons = [goldenHorizon, blueLagoon, morningMist],
            },
        };

        // One customer with a confirmed booking (blocks the day for the whole balloon)
        // and a cancelled one on another day (doesn't block it).
        var customer = new Customer
        {
            FirstName = "Jana",
            LastName = "Marković",
            Email = "jana.markovic@example.com",
            PhoneNumber = "+381 64 123 4567",
            Bookings =
            [
                new Booking
                {
                    Flight = sunriseFlight,
                    Balloon = sunriseValley,
                    FlightDate = today.AddDays(7),
                    Passengers = 2,
                    TotalPrice = 300.00m,
                    ContactFirstName = "Jana",
                    ContactLastName = "Marković",
                    ContactPhoneNumber = "+381 64 123 4567",
                    Status = BookingStatus.Confirmed,
                    Payments =
                    [
                        new Payment
                        {
                            Status = PaymentStatus.Succeeded,
                            Amount = 300.00m,
                            IdempotencyKey = Guid.NewGuid(),
                            ProviderReference = "pay_seed_0001",
                        },
                    ],
                },
                new Booking
                {
                    Flight = sunriseFlight,
                    Balloon = sunriseValley,
                    FlightDate = today.AddDays(5),
                    Passengers = 3,
                    TotalPrice = 450.00m,
                    ContactFirstName = "Jana",
                    ContactLastName = "Marković",
                    ContactPhoneNumber = "+381 64 123 4567",
                    Status = BookingStatus.Cancelled,
                    Payments =
                    [
                        new Payment
                        {
                            Status = PaymentStatus.Declined,
                            Amount = 450.00m,
                            IdempotencyKey = Guid.NewGuid(),
                            ProviderReference = "pay_seed_0002",
                        },
                    ],
                },
            ],
        };

        db.Pilots.AddRange(pilots);
        db.Customers.Add(customer);
    }

    // A plain per-passenger flight for balloons whose flights aren't part of a scenario.
    private static Flight RegularFlight(string title, string description, decimal price) => new()
    {
        Title = title,
        Description = description,
        Price = price,
        PricingMode = PricingMode.PerPassenger,
        MinPassengers = 1,
        MaxPassengers = 6,
        FlightType = FlightType.Regular,
    };

    // Working placeholder images; the seed in the URL keeps each picture stable.
    private static List<BalloonPhoto> Photos(string balloonSlug, int count) =>
        Enumerable.Range(1, count)
            .Select(i => new BalloonPhoto
            {
                Url = $"https://picsum.photos/seed/{balloonSlug}-{i}/800/600",
                SortOrder = i,
            })
            .ToList();
}
