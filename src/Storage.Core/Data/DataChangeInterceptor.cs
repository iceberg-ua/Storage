using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Storage.Core.Data;

/// <summary>
/// Moves <see cref="DataChanges"/> after every write EF makes: SaveChanges, and the
/// set-based ExecuteUpdate and ExecuteDelete, which bypass SaveChanges and run as plain
/// non-query commands. Here rather than in each repository method, so a new write method
/// cannot forget it. Reads never go through either hook.
/// </summary>
/// <remarks>
/// A write inside an explicit transaction counts when the transaction commits, not when
/// the command runs. Counted earlier, a page could note the new number, read through its
/// own connection before the commit, see the old rows, and then believe it was current.
/// </remarks>
public sealed class DataChangeInterceptor(DataChanges changes)
    : DbCommandInterceptor, ISaveChangesInterceptor, IDbTransactionInterceptor
{
    // Rows affected: a write that touched nothing (an update of an id that is gone, the
    // PRAGMAs EF sends when it opens a connection) changes nothing a page shows.
    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Count(result, eventData);
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Count(result, eventData);
        return ValueTask.FromResult(result);
    }

    int ISaveChangesInterceptor.SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Count(result, eventData);
        return result;
    }

    ValueTask<int> ISaveChangesInterceptor.SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken)
    {
        Count(result, eventData);
        return ValueTask.FromResult(result);
    }

    // Any committed transaction, SaveChanges' own included: one that wrote nothing costs
    // a page one needless reload, which is the safe way to be wrong.
    void IDbTransactionInterceptor.TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData) =>
        changes.Notify();

    Task IDbTransactionInterceptor.TransactionCommittedAsync(
        DbTransaction transaction, TransactionEndEventData eventData, CancellationToken cancellationToken)
    {
        changes.Notify();
        return Task.CompletedTask;
    }

    private void Count(int rowsAffected, DbContextEventData eventData)
    {
        // Left to the commit, which a rollback never reaches.
        if (eventData.Context?.Database.CurrentTransaction is not null)
            return;

        if (rowsAffected > 0)
            changes.Notify();
    }
}
