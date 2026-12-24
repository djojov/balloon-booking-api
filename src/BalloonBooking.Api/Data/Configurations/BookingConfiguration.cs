using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_bookings_passengers", "passengers >= 1");
            t.HasCheckConstraint("ck_bookings_total_price", "total_price >= 0");
        });

        // Same limits as on customers.
        builder.Property(b => b.ContactFirstName).HasMaxLength(100);
        builder.Property(b => b.ContactLastName).HasMaxLength(100);
        builder.Property(b => b.ContactPhoneNumber).HasMaxLength(32);

        builder.HasOne(b => b.Customer)
            .WithMany(c => c.Bookings)
            .HasForeignKey(b => b.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Composite FK (flight_id, balloon_id) -> flights (id, balloon_id):
        // the database guarantees the copied balloon_id is the flight's real balloon.
        builder.HasOne(b => b.Flight)
            .WithMany()
            .HasForeignKey(b => new { b.FlightId, b.BalloonId })
            .HasPrincipalKey(f => new { f.Id, f.BalloonId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.Balloon)
            .WithMany()
            .HasForeignKey(b => b.BalloonId)
            .OnDelete(DeleteBehavior.Restrict);

        // One active booking per balloon per day. Cancelled/expired bookings don't block the day.
        builder.HasIndex(b => new { b.BalloonId, b.FlightDate })
            .IsUnique()
            .HasFilter("status IN ('pending', 'confirmed')");
    }
}
