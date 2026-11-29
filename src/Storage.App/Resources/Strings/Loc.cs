using System.Globalization;
using Storage.Core.Localization;

namespace Storage.App.Resources.Strings;

/// <summary>
/// Fills in the app's text from <see cref="AppResources"/> in the language the app is
/// running in. Text with a value in it goes through here rather than a bare
/// <c>string.Format</c>, so numbers and dates take that language's format too.
/// </summary>
public static class Loc
{
    /// <summary>A resource with {0}, {1}… filled in: <c>Loc.Format(AppResources.Common_Open, name)</c>.</summary>
    public static string Format(string format, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, format, args);

    /// <summary>
    /// A counted resource in the form its number takes: <c>Loc.Count(AppResources.Count_Items, 3)</c>
    /// is "3 items" in English and "3 предмети" in Ukrainian. Further values fill {1}
    /// onwards. See <see cref="Plural"/>.
    /// </summary>
    public static string Count(string pattern, int count, params object?[] args) =>
        Plural.Format(pattern, count, CultureInfo.CurrentUICulture, args);
}
