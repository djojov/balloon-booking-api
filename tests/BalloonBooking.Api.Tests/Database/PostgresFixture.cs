using BalloonBooking.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace BalloonBooking.Api.Tests.Database;

/// <summary>
/// A temporary Postgres in Docker with our real migrations, started once per test class
/// and removed afterwards. Same version as docker-compose.yml.
/// </summary>
public class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18").Build();

    public string ConnectionString => _container.GetConnectionString();

    public AppDbContext CreateDbContext(TimeProvider timeProvider)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        options.UseAppDatabase(ConnectionString);
        return new AppDbContext(options.Options, timeProvider);
    }

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var dbContext = CreateDbContext(TimeProvider.System);
        await dbContext.Database.MigrateAsync();

        // Npgsql read the database's types before the migration created our enums (see SeedData).
        await dbContext.Database.OpenConnectionAsync();
        await ((NpgsqlConnection)dbContext.Database.GetDbConnection()).ReloadTypesAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
