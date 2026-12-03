using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.IntegrationTests;

// Helper for tests that need a REAL SQL Server.
// It uses a separate database "ShopSphereDb_Tests", so your real data is never touched.
public static class TestDatabase
{
    // Same UserSecretsId as the API project, so the tests can read the same connection string.
    private const string ApiUserSecretsId = "0786cd08-aab8-4afa-a7ad-85745bb51f39";

    // Returns null if there is no connection string (then the test is skipped).
    // Order: environment variable SHOPSPHERE_TEST_DB (for CI) -> API user-secrets (your PC).
    public static string? GetConnectionString(string databaseName = "ShopSphereDb_Tests")
    {
        // SHOPSPHERE_TEST_DB = a connection string with "{db}" where the database name goes,
        // for example: Server=localhost;Database={db};User Id=sa;Password=...;TrustServerCertificate=True
        string? fromEnvironment = Environment.GetEnvironmentVariable("SHOPSPHERE_TEST_DB");
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return fromEnvironment.Replace("{db}", databaseName);
        }

        var config = new ConfigurationBuilder()
            .AddUserSecrets(ApiUserSecretsId)
            .Build();

        string? apiConnection = config.GetConnectionString("SQLServerConn");
        if (string.IsNullOrWhiteSpace(apiConnection))
        {
            return null;
        }

        // Same server and login, but a different database name.
        return apiConnection.Replace("Database=ShopSphereDb;", $"Database={databaseName};");
    }

    public static AppDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connectionString)
            .Options;

        return new AppDbContext(options);
    }

    // Deletes the test database and creates it again from our migrations.
    public static async Task ResetAsync(string connectionString)
    {
        await using var db = CreateContext(connectionString);
        await db.Database.EnsureDeletedAsync();
        await db.Database.MigrateAsync();
    }
}
