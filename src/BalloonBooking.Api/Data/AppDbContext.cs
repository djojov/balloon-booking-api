using Microsoft.EntityFrameworkCore;

namespace BalloonBooking.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // DbSets and model configuration are added once we start on entities.
}
