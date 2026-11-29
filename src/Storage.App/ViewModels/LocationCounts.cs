using Storage.App.Resources.Strings;

namespace Storage.App.ViewModels;

/// <summary>
/// "64 items · 4 sub-locations": what a location holds, in the words the cards and the
/// location picker share. The numbers are each caller's: a card counts every item below
/// it, the picker only those stored directly in the row's location.
/// </summary>
public static class LocationCounts
{
    /// <summary>
    /// Null when it holds nothing at all, so each caller can say that its own way. Each
    /// number is tied to its word with a no-break space, so on a narrow card the line
    /// breaks at the dot rather than between "4" and "sub-locations".
    /// </summary>
    public static string? Describe(int items, int subLocations) => Describe(items, subLocations, " · ");

    /// <summary>
    /// The same counts joined by <paramref name="separator"/>: a line break for the narrow
    /// tiles on a location's page, where each count gets a line of its own.
    /// </summary>
    public static string? Describe(int items, int subLocations, string separator)
    {
        var parts = new List<string>(2);
        if (items > 0)
            parts.Add(Loc.Count(AppResources.Count_Items, items));
        if (subLocations > 0)
            parts.Add(Loc.Count(AppResources.Count_SubLocations, subLocations));
        return parts.Count == 0 ? null : string.Join(separator, parts);
    }
}
