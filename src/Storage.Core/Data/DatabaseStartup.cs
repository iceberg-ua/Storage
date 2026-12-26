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
            ClearStaleLock(context);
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

    // Migrate() holds a row in this table while it runs, and waits for ever on one that is
    // already there. A process killed during a migration leaves its row behind, and the app
    // would then hang at every launch. The app runs in one process and migrates only here,
    // on the UI thread, so a row found before Migrate() belongs to nobody.
    private void ClearStaleLock(StorageDbContext context)
    {
        // Checked first: opening a connection would create the file, and Migrate() sets up
        // a new database only when there is none.
        if (!context.Database.CanConnect())
            return;

        var hasTable = context.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS \"Value\" FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsLock'")
            .Single() > 0;

        if (hasTable && context.Database.ExecuteSql($"DELETE FROM \"__EFMigrationsLock\"") > 0)
            logger.LogWarning("The last database update was interrupted. Its lock was removed.");
    }
}
