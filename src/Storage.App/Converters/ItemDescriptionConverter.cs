using System.Globalization;
using Storage.App.Resources.Strings;
using Storage.Core.Models;

namespace Storage.App.Converters;

/// <summary>
/// "Open Drill. Quantity: 3. Tags: Car, Winter": what a screen reader says for an item's
/// tile. A description on the tile replaces everything inside it, so it has to repeat
/// what the quantity badge and the tag dots show.
/// </summary>
public class ItemDescriptionConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Item item)
            return null;

        var parts = new List<string> { Loc.Format(AppResources.Common_Open, item.Name) };

        if (item.Quantity > 1)
            parts.Add($"{AppResources.Common_Quantity}: {item.Quantity}");

        if (item.Tags.Count > 0)
            parts.Add($"{AppResources.Common_Tags}: {string.Join(", ", item.Tags.Select(t => t.Name))}");

        return string.Join(". ", parts);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
