using Microsoft.EntityFrameworkCore;
using TravelCompanion.Infrastructure.Persistence;

namespace TravelCompanion.IntegrationTests;

public sealed class PostgresIntegrationTests
{
    [Fact]
    public async Task AppliesMigrationsWhenATestDatabaseIsConfigured()
    {
        var connectionString = Environment.GetEnvironmentVariable("TEST_DATABASE_URL");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;
        await using var database = new AppDbContext(options);
        await database.Database.MigrateAsync();

        Assert.True(await database.Database.CanConnectAsync());
    }
}
