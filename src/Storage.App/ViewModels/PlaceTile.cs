using Storage.Core.Models;
using Storage.App.Resources.Strings;

namespace Storage.App.ViewModels;

/// <summary>
/// A <see cref="PlaceCard"/> shaped for the cover and caption that Home, the
/// Locations tab and a location's page draw: the location's own photo when it has one,
/// else a 2×2 mosaic of item photos from inside it, else a plain placeholder.
/// </summary>
public sealed class PlaceTile
{
    public PlaceTile(PlaceCard card)
    {
        Card = card;

        var photos = card.ItemPhotos;
        Photo1 = photos.ElementAtOrDefault(0);
        Photo2 = photos.ElementAtOrDefault(1);
        Photo3 = photos.ElementAtOrDefault(2);
        Photo4 = photos.ElementAtOrDefault(3);
    }

    public PlaceCard Card { get; }

    public int LocationId => Card.Location.Id;

    public string Name => Card.Location.Name;

    public string? Description => Card.Location.Description;

    public string? OwnPhoto => Card.Location.PhotoFileName;

    public bool HasOwnPhoto => OwnPhoto is not null;

    // Four named slots rather than a list bound by index: a missing photo is a null the
    // XAML hides, not an index out of range inside a compiled binding.
    public string? Photo1 { get; }
    public string? Photo2 { get; }
    public string? Photo3 { get; }
    public string? Photo4 { get; }

    public bool HasMosaic => !HasOwnPhoto && Photo1 is not null;

    // Where each photo sits, so one to three photos still fill the cover instead of
    // leaving blank quarters: one fills it, two split it, three are one tall and two
    // stacked, four are the 2x2 grid.
    private int PhotoCount => Card.ItemPhotos.Count;
    public int Photo1RowSpan => PhotoCount <= 3 ? 2 : 1;
    public int Photo1ColumnSpan => PhotoCount == 1 ? 2 : 1;
    public int Photo2RowSpan => PhotoCount == 2 ? 2 : 1;
    public int Photo3Column => PhotoCount == 3 ? 1 : 0;

    public bool HasNoPicture => !HasOwnPhoto && Photo1 is null;

    /// <summary>
    /// "64 items · 4 sub-locations", as in the mockup: everything below it,
    /// and how many locations directly inside. "0 items" rather than nothing for an empty
    /// one, so the card's second line is never blank.
    /// </summary>
    public string Meta => LocationCounts.Describe(Card.ItemCount, Card.ChildCount) ?? Loc.Count(AppResources.Count_Items, 0);

    /// <summary>
    /// The counts for the narrow tiles on a location's page, which leave 112 dp for text:
    /// each on a line of its own, with ordinary spaces. Tied with no-break spaces, a number
    /// and a long word could be wider than the tile at large text, and Android then broke
    /// the word itself; joined by the dot, a number could be left at the end of a line at
    /// any size.
    /// </summary>
    public string TileMeta =>
        (LocationCounts.Describe(Card.ItemCount, Card.ChildCount, "\n") ?? Loc.Count(AppResources.Count_Items, 0))
            .Replace('\u00A0', ' ');
}
