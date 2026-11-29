using Android.Graphics;
using Microsoft.Maui;
using Font = Microsoft.Maui.Font;
using AndroidFont = Android.Graphics.Fonts.Font;
using AndroidFontFamily = Android.Graphics.Fonts.FontFamily;

namespace Storage.App.Platforms.Android;

/// <summary>
/// Plus Jakarta Sans has no Cyrillic, so Android drew Ukrainian text in its system font,
/// and always in the regular weight: "Молоток" beside a bold "Toolbox" looked unrelated.
/// This gives each Jakarta weight a fallback to the same weight of Manrope, which has
/// Cyrillic and sits close to Jakarta in shape and size. Latin letters still come from
/// Jakarta; only the glyphs Jakarta lacks fall through, letter by letter.
/// </summary>
/// <remarks>
/// Wraps MAUI's own font manager and changes only the four Jakarta aliases. Needs Android
/// 10 (API 29) for <see cref="Typeface.CustomFallbackBuilder"/>; older versions keep
/// MAUI's typeface and the system font for Cyrillic, as before.
/// </remarks>
public sealed class CyrillicFallbackFontManager : IFontManager
{
    // Alias as used in XAML -> (Jakarta file, Manrope file of the same weight).
    private static readonly Dictionary<string, (string Primary, string Fallback)> Faces = new()
    {
        ["JakartaRegular"] = ("PlusJakartaSans-Regular.ttf", "Manrope-Regular.ttf"),
        ["JakartaSemiBold"] = ("PlusJakartaSans-SemiBold.ttf", "Manrope-SemiBold.ttf"),
        ["JakartaBold"] = ("PlusJakartaSans-Bold.ttf", "Manrope-Bold.ttf"),
        ["JakartaExtraBold"] = ("PlusJakartaSans-ExtraBold.ttf", "Manrope-ExtraBold.ttf"),
    };

    private readonly IFontManager _inner;
    private readonly Dictionary<string, Typeface?> _built = [];

    public CyrillicFallbackFontManager(IFontManager inner) => _inner = inner;

    public double DefaultFontSize => _inner.DefaultFontSize;

    public Typeface DefaultTypeface => _inner.DefaultTypeface;

    public Typeface? GetTypeface(Font font)
    {
        if (font.Family is string family && Faces.TryGetValue(family, out var files) && OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            // Built once per alias: a typeface is immutable, and every label asks for one.
            lock (_built)
            {
                if (!_built.TryGetValue(family, out var typeface))
                    _built[family] = typeface = Build(files.Primary, files.Fallback);
                if (typeface is not null)
                    return typeface;
            }
        }

        return _inner.GetTypeface(font);
    }

    public FontSize GetFontSize(Font font, float defaultFontSize = 0) => _inner.GetFontSize(font, defaultFontSize);

    // Null when a file is missing or unreadable: the label then gets MAUI's own typeface,
    // which is what it had before this class existed.
    [System.Runtime.Versioning.SupportedOSPlatform("android29.0")]
    private static Typeface? Build(string primary, string fallback)
    {
        try
        {
            var assets = global::Android.App.Application.Context.Assets!;
            var main = new AndroidFontFamily.Builder(new AndroidFont.Builder(assets, primary).Build()).Build();
            var cyrillic = new AndroidFontFamily.Builder(new AndroidFont.Builder(assets, fallback).Build()).Build();
            return new Typeface.CustomFallbackBuilder(main)
                .AddCustomFallback(cyrillic)
                .SetSystemFallback("sans-serif")
                .Build();
        }
        catch (Exception ex) when (ex is Java.IO.IOException or Java.Lang.IllegalArgumentException)
        {
            return null;
        }
    }
}
