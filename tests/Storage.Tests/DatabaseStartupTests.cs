using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Storage.Core.Data;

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
