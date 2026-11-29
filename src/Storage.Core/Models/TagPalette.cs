namespace Storage.Core.Models;

/// <summary>
/// The colours a tag can take. Fixed rather than free-form so every chip is legible
/// without measuring anything: every chip in the design carries white text on these.
/// Nine clear WCAG AA for small text; orange (#EF6C00) reaches about 3.1:1, enough for
/// the bold chip labels it appears in, and kept because the design draws it so.
/// </summary>
public static class TagPalette
{
    public static readonly string[] Colors =
    [
        "#C62828", // red
        "#AD1457", // pink
        "#6A1B9A", // purple
        "#283593", // indigo
        "#0277BD", // blue
        "#00695C", // teal
        "#2E7D32", // green
        "#EF6C00", // orange
        "#4E342E", // brown
        "#37474F"  // blue grey
    ];

    /// <summary>
    /// What a screen reader calls each colour, in the same order as <see cref="Colors"/>: the
    /// keys of the names in the app's resources (AppResources.resx), so they are translated.
    /// </summary>
    public static readonly string[] NameKeys =
    [
        "Colour_Red", "Colour_Pink", "Colour_Purple", "Colour_Indigo", "Colour_Blue",
        "Colour_Teal", "Colour_Green", "Colour_Orange", "Colour_Brown", "Colour_BlueGrey"
    ];

    public const string Default = "#37474F";

    /// <summary>
    /// Spreads colours across tags without having to track which are taken. Passing
    /// the current tag count gives each new tag the next swatch around.
    /// </summary>
    public static string ForIndex(int index) => Colors[Math.Abs(index) % Colors.Length];
}
