using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BalloonBooking.Api.Data.Configurations;

public class PilotDayOffConfiguration : IEntityTypeConfiguration<PilotDayOff>
{
    public void Configure(EntityTypeBuilder<PilotDayOff> builder)
    {
        // Explicit on purpose: the class name would give "pilot_day_off", the intended name
        // only comes from the DbSet. This keeps it stable if the DbSet is renamed or removed.
        builder.ToTable("pilot_days_off");

        builder.HasOne(d => d.Pilot)
            .WithMany(p => p.DaysOff)
            .HasForeignKey(d => d.PilotId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(d => new { d.PilotId, d.DayOff }).IsUnique();
    }
}
