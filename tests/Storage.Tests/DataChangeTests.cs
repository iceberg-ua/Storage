using Microsoft.EntityFrameworkCore;
using Storage.Core.Data;
using Storage.Core.Models;
using Storage.Core.Repositories;

namespace Storage.Tests;

// The tabs reload only when DataChanges moved, so a write it misses leaves a tab stale,
// and a read it counts makes every tab reload on every appearance again.
public class DataChangeTests : IDisposable
{
    private readonly DataChanges _changes = new();
    private readonly TestDatabase _db;
    private readonly ItemRepository _items;
    private readonly LocationRepository _locations;
    private readonly TagRepository _tags;

    public DataChangeTests()
    {
        _db = new TestDatabase(new DataChangeInterceptor(_changes));
        _items = new ItemRepository(_db);
        _locations = new LocationRepository(_db);
        _tags = new TagRepository(_db);
    }

    [Fact]
    public async Task ReadsDoNotCount()
    {
        var garage = await _locations.AddAsync(new Location { Name = "Garage" });
        await _items.AddAsync(new Item { Name = "Drill", LocationId = garage.Id });
        await _tags.AddAsync("Tools", TagPalette.Default);
        var before = _changes.Version;

        await _items.GetRecentAsync(10);
        await _items.FindAsync(new ItemQuery("dri", garage.Id, []), 0, 50);
        await _items.CountMatchesAsync(new ItemQuery(null, null, []));
        await _locations.GetTopLevelCardsAsync();
        await _locations.GetContentsAsync(garage.Id);
        await _tags.GetAllWithItemCountsAsync();

        Assert.Equal(before, _changes.Version);
    }

    [Fact]
    public async Task SaveChangesCounts()
    {
        var before = _changes.Version;
        await _locations.AddAsync(new Location { Name = "Garage" });
        Assert.True(_changes.Version > before);
    }

    [Fact]
    public async Task SetBasedWritesCount()
    {
        var garage = await _locations.AddAsync(new Location { Name = "Garage" });
        var drill = await _items.AddAsync(new Item { Name = "Drill" });

        var before = _changes.Version;
        await _items.MoveAsync(drill.Id, garage.Id);       // ExecuteUpdate
        var afterMove = _changes.Version;
        await _locations.DeleteAsync(garage.Id);           // ExecuteUpdate + ExecuteDelete

        Assert.True(afterMove > before);
        Assert.True(_changes.Version > afterMove);
    }

    [Fact]
    public async Task AWriteInATransactionCountsOnlyOnceCommitted()
    {
        var garage = await _locations.AddAsync(new Location { Name = "Garage" });
        await using var context = _db.CreateDbContext();

        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            var before = _changes.Version;
            await context.Locations.ExecuteUpdateAsync(s => s.SetProperty(l => l.Name, "Shed"));

            // A page loading now reads the old name, so it must not see a new number yet.
            Assert.Equal(before, _changes.Version);

            await transaction.CommitAsync();
            Assert.True(_changes.Version > before);
        }

        await using (var transaction = await context.Database.BeginTransactionAsync())
        {
            var before = _changes.Version;
            await context.Locations.ExecuteDeleteAsync();
            await transaction.RollbackAsync();

            Assert.Equal(before, _changes.Version);
            Assert.True(await context.Locations.AnyAsync(l => l.Id == garage.Id));
        }
    }

    [Fact]
    public async Task AWriteThatTouchesNothingDoesNotCount()
    {
        var before = _changes.Version;
        Assert.False(await _items.MoveAsync(itemId: 12345, locationId: null));
        Assert.Equal(before, _changes.Version);
    }

    public void Dispose() => _db.Dispose();
}
