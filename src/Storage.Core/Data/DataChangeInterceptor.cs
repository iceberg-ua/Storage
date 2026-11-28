using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Storage.Core.Data;

/// <summary>
/// Moves <see cref="DataChanges"/> after every write EF makes: SaveChanges, and the
/// set-based ExecuteUpdate and ExecuteDelete, which bypass SaveChanges and run as plain
/// non-query commands. Here rather than in each repository method, so a new write method
/// cannot forget it. Reads never go through either hook.
/// </summary>
public sealed class DataChangeInterceptor(DataChanges changes) : DbCommandInterceptor, ISaveChangesInterceptor
{
    // Rows affected: a write that touched nothing (an update of an id that is gone, the
    // PRAGMAs EF sends when it opens a connection) changes nothing a page shows.
    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Count(result);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Count(result);
        return ValueTask.FromResult(result);
    }

    int ISaveChangesInterceptor.SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Count(result);
        return result;
    }

    ValueTask<int> ISaveChangesInterceptor.SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken)
    {
        Count(result);
        return ValueTask.FromResult(result);
    }

    private void Count(int rowsAffected)
    {
        if (rowsAffected > 0)
            changes.Notify();
    }
}
