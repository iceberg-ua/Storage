using Storage.Core.Data;

namespace Storage.App.Services;

/// <summary>
/// Whether a page's data is still what the database holds. A tab page appears on every
/// tab switch and every return from an item or a form; reloading each time would cost a
/// read of the whole inventory, so it reloads only when <see cref="DataChanges"/> moved.
/// </summary>
public sealed class LoadTracker(DataChanges changes)
{
    private long _loaded = -1;

    /// <summary>True before the first load, and after any write since the last one.</summary>
    public bool IsStale => changes.Version != _loaded;

    /// <summary>
    /// Read before loading and hand to <see cref="Loaded"/> after: a write made while the
    /// load runs, the page's own included, then still counts as unseen.
    /// </summary>
    public long Start() => changes.Version;

    public void Loaded(long version) => _loaded = version;
}
