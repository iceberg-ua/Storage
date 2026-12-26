using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Storage.Core.Data;

/// <summary>
/// Brings the database up to date before anything reads it, and remembers whether that
/// worked: until it has, the app shows an error page instead of its tabs, and nothing
/// may treat what the database says as the truth.
/// </summary>
public sealed class DatabaseStartup(IDbContextFactory<StorageDbContext> contextFactory, ILogger<DatabaseStartup> logger)
{
    /// <summary>Why the last attempt failed; null once one has succeeded.</summary>
    public Exception? Failure { get; private set; }

    public bool IsReady { get; private set; }

    /// <summary>Applies any pending migrations, creating the database on the first run.</summary>
    public bool TryMigrate()
    {
        try
        {
            using var context = contextFactory.CreateDbContext();
            context.Database.Migrate();
            Failure = null;
            IsReady = true;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "The database could not be opened or updated.");
            Failure = ex;
            IsReady = false;
        }

        return IsReady;
    }
}
