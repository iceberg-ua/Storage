namespace Storage.App.ViewModels;

/// <summary>
/// "64 items · 4 sub-locations": what a location holds, in the words the cards and the
/// location picker share. The numbers are each caller's: a card counts every item below
/// it, the picker only those stored directly in the row's location. The mockups say
/// "sub-places"; the app says "location" throughout until VOL-75 settles the word.
/// </summary>
public static class LocationCounts
{
    /// <summary>Null when it holds nothing at all, so each caller can say that its own way.</summary>
    public static string? Describe(int items, int subLocations)
    {
        var parts = new List<string>(2);
        if (items > 0)
            parts.Add(items == 1 ? "1 item" : $"{items} items");
        if (subLocations > 0)
            parts.Add(subLocations == 1 ? "1 sub-location" : $"{subLocations} sub-locations");
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }
}
