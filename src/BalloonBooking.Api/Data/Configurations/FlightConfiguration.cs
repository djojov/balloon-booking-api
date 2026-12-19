using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class FlightConfiguration : IEntityTypeConfiguration<Flight>
{
    public void Configure(EntityTypeBuilder<Flight> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_flights_price", "price >= 0");

            t.HasCheckConstraint("ck_flights_passengers",
                "min_passengers >= 1 AND min_passengers <= max_passengers");

            // Seasonal flights need all four season fields, other flights none.
            t.HasCheckConstraint("ck_flights_season_fields", """
                (flight_type = 'seasonal'
                    AND season_start_month IS NOT NULL AND season_start_day IS NOT NULL
                    AND season_end_month IS NOT NULL AND season_end_day IS NOT NULL)
                OR (flight_type <> 'seasonal'
                    AND season_start_month IS NULL AND season_start_day IS NULL
                    AND season_end_month IS NULL AND season_end_day IS NULL)
                """);

            // Rough range only; impossible dates like Feb 30 are rejected by app validation.
            t.HasCheckConstraint("ck_flights_season_range", """
                season_start_month BETWEEN 1 AND 12 AND season_end_month BETWEEN 1 AND 12
                AND season_start_day BETWEEN 1 AND 31 AND season_end_day BETWEEN 1 AND 31
                """);
        });

        builder.Property(f => f.Title).HasMaxLength(200);

        builder.HasOne(f => f.Balloon)
            .WithMany(b => b.Flights)
            .HasForeignKey(f => f.BalloonId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
