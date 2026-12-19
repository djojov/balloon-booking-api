using BalloonBooking.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace BalloonBooking.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider timeProvider)
    : DbContext(options)
{
    public DbSet<Pilot> Pilots => Set<Pilot>();
    public DbSet<PilotDayOff> PilotDaysOff => Set<PilotDayOff>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<ReviewProfile> ReviewProfiles => Set<ReviewProfile>();
    public DbSet<Balloon> Balloons => Set<Balloon>();
    public DbSet<BalloonPhoto> BalloonPhotos => Set<BalloonPhoto>();
    public DbSet<Flight> Flights => Set<Flight>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // All money is numeric(10,2); set once here so no column can forget it.
        configurationBuilder.Properties<decimal>().HavePrecision(10, 2);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SetTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        SetTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    // Note: ExecuteUpdate/ExecuteDelete bypass this, they must set UpdatedAt themselves.
    private void SetTimestamps()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Entity.CreatedAt = now;
                    entry.Entity.UpdatedAt = now;
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Property(e => e.CreatedAt).IsModified = false;
                    break;
            }
        }
    }
}
