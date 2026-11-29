namespace Storage.App.ViewModels;

/// <summary>
/// "64 items · 4 sub-locations": what a location holds, in the words the cards and the
/// location picker share. The numbers are each caller's: a card counts every item below
/// it, the picker only those stored directly in the row's location. The mockups say
/// "sub-places"; the app says "location" throughout until VOL-75 settles the word.
/// </summary>
public static class LocationCounts
{
    /// <summary>
    /// Null when it holds nothing at all, so each caller can say that its own way. Each
    /// number is tied to its word with a no-break space, so on a narrow card the line
    /// breaks at the dot rather than between "4" and "sub-locations".
    /// </summary>
    public static string? Describe(int items, int subLocations)
    {
        var parts = new List<string>(2);
        if (items > 0)
            parts.Add(items == 1 ? "1\u00A0item" : $"{items}\u00A0items");
        if (subLocations > 0)
            parts.Add(subLocations == 1 ? "1\u00A0sub-location" : $"{subLocations}\u00A0sub-locations");
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }
}
