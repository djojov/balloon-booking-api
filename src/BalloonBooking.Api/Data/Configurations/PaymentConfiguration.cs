using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("ck_payments_amount", "amount > 0"));

        builder.Property(p => p.ProviderReference).HasMaxLength(100);

        builder.HasOne(p => p.Booking)
            .WithMany(b => b.Payments)
            .HasForeignKey(p => p.BookingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.IdempotencyKey).IsUnique();

        // For the foreign key. Declared explicitly because the partial index below doesn't cover every row.
        builder.HasIndex(p => p.BookingId);

        // One payment per booking that charged the card or still might. Declined/failed ones don't count.
        builder.HasIndex(p => p.BookingId, "ActivePayment")
            .HasDatabaseName("ix_payments_booking_id_active")
            .IsUnique()
            .HasFilter("status IN ('pending', 'succeeded')");
    }
}
