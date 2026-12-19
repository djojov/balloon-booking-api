using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class ReviewProfileConfiguration : IEntityTypeConfiguration<ReviewProfile>
{
    public void Configure(EntityTypeBuilder<ReviewProfile> builder)
    {
        builder.Property(r => r.Source).HasMaxLength(50);
        builder.Property(r => r.ProfileName).HasMaxLength(200);
        builder.Property(r => r.ProfileUrl).HasMaxLength(2048);
    }
}
