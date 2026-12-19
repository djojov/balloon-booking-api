using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class BalloonConfiguration : IEntityTypeConfiguration<Balloon>
{
    public void Configure(EntityTypeBuilder<Balloon> builder)
    {
        builder.Property(b => b.Title).HasMaxLength(200);

        builder.HasOne(b => b.Pilot)
            .WithMany(p => p.Balloons)
            .HasForeignKey(b => b.PilotId)
            .OnDelete(DeleteBehavior.Restrict);

        // A profile can be shared by several balloons (one business page on the review site).
        builder.HasOne(b => b.ReviewProfile)
            .WithMany()
            .HasForeignKey(b => b.ReviewProfileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
