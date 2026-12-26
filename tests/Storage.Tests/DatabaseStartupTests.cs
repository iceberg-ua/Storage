using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Storage.Core.Data;
using Storage.Core.Models;

namespace Storage.Tests;

public sealed class DatabaseStartupTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("komora-startup-").FullName;

    private string DatabasePath => Path.Combine(_directory, "storage.db");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task CreatesTheDatabaseOnTheFirstRun()
    {
        var factory = new FileFactory(DatabasePath);
        var startup = Create(factory);

        Assert.True(startup.TryMigrate());
        Assert.True(startup.IsReady);
        Assert.Null(startup.Failure);

        await using var context = factory.CreateDbContext();
        Assert.Empty(await context.Items.ToListAsync());
    }

    [Fact]
    public void AFailureIsReportedAndTryingAgainCanSucceed()
    {
        File.WriteAllText(DatabasePath, new string('x', 4096));
        var startup = Create(new FileFactory(DatabasePath));

        Assert.False(startup.TryMigrate());
        Assert.False(startup.IsReady);
        Assert.NotNull(startup.Failure);
        Assert.Equal(new string('x', 4096), File.ReadAllText(DatabasePath));

        File.Delete(DatabasePath);

        Assert.True(startup.TryMigrate());
        Assert.True(startup.IsReady);
        Assert.Null(startup.Failure);
    }

    [Fact]
    public async Task ALockLeftByAnInterruptedMigrationDoesNotBlockTheNextLaunch()
    {
        var factory = new FileFactory(DatabasePath);
        Assert.True(Create(factory).TryMigrate());

        await using (var context = factory.CreateDbContext())
        {
            context.Locations.Add(new Location { Name = "Garage" });
            await context.SaveChangesAsync();
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO \"__EFMigrationsLock\" (\"Id\", \"Timestamp\") VALUES (1, '2026-12-01 00:00:00')");
        }

        // Migrate() waits for ever on a lock it finds, so without a limit a regression
        // would hang the test run instead of failing it.
        var startup = Create(factory);
        Assert.True(await Task.Run(startup.TryMigrate).WaitAsync(TimeSpan.FromSeconds(30)));

        await using var after = factory.CreateDbContext();
        Assert.Equal("Garage", (await after.Locations.SingleAsync()).Name);
    }

    [Fact]
    public void AnEmptyDatabaseFileWithoutTheLockTableIsMigrated()
    {
        File.WriteAllBytes(DatabasePath, []);

        Assert.True(Create(new FileFactory(DatabasePath)).TryMigrate());
    }

    private static DatabaseStartup Create(FileFactory factory) =>
        new(factory, NullLogger<DatabaseStartup>.Instance);

    private sealed class FileFactory(string path) : IDbContextFactory<StorageDbContext>
    {
        // Unpooled, so nothing holds the file once a context is done with it.
        public StorageDbContext CreateDbContext() => new(new DbContextOptionsBuilder<StorageDbContext>()
            .UseSqlite($"Data Source={path};Pooling=False")
            .Options);
    }
}
