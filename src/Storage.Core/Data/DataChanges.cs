namespace Storage.Core.Data;

/// <summary>
/// A counter that moves whenever the database is written to, so a page can tell whether
/// what it loaded is still current without reading it all again.
/// <see cref="DataChangeInterceptor"/> moves it for every EF write; anything else that
/// changes what the lists show (thumbnails made at launch) calls <see cref="Notify"/>.
/// </summary>
public sealed class DataChanges
{
    private long _version;

    /// <summary>Compare with the value read before the last load: different means reload.</summary>
    public long Version => Interlocked.Read(ref _version);

    public void Notify() => Interlocked.Increment(ref _version);
}
