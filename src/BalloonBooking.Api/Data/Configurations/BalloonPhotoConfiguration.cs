using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class BalloonPhotoConfiguration : IEntityTypeConfiguration<BalloonPhoto>
{
    public void Configure(EntityTypeBuilder<BalloonPhoto> builder)
    {
        builder.Property(p => p.Url).HasMaxLength(2048);

        builder.HasOne(p => p.Balloon)
            .WithMany(b => b.Photos)
            .HasForeignKey(p => p.BalloonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
