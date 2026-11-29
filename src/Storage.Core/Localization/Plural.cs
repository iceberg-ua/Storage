using System.Globalization;

namespace Storage.Core.Localization;

/// <summary>The forms a counted word takes, named as in the Unicode plural rules.</summary>
public enum PluralCategory
{
    One,
    Few,
    Many,
    Other
}

/// <summary>
/// Counted words in the app's languages. A resource for a count holds every form its
/// language needs, each after its category: <c>one: {0} item | other: {0} items</c> in
/// English and German, <c>one: … | few: … | many: …</c> in Ukrainian ("1 предмет",
/// "2 предмети", "5 предметів"). Resources have no plural support of their own, and
/// "{0} item(s)" does not work for Ukrainian at all.
/// </summary>
public static class Plural
{
    /// <summary>Which form a whole number takes in the given language.</summary>
    public static PluralCategory CategoryOf(int count, CultureInfo culture)
    {
        var n = Math.Abs(count);
        return culture.TwoLetterISOLanguageName switch
        {
            // Ukrainian: 1, 21, 31… but not 11; 2–4, 22–24… but not 12–14; the rest.
            "uk" => (n % 10, n % 100) switch
            {
                (1, not 11) => PluralCategory.One,
                (>= 2 and <= 4, not (>= 12 and <= 14)) => PluralCategory.Few,
                _ => PluralCategory.Many
            },
            // English, German, and anything else the app might fall back to.
            _ => n == 1 ? PluralCategory.One : PluralCategory.Other
        };
    }

    /// <summary>
    /// The form of <paramref name="pattern"/> that <paramref name="count"/> takes, with
    /// the count in place of {0} and <paramref name="args"/> in place of {1} onwards.
    /// </summary>
    /// <remarks>
    /// The rule follows the pattern, not just the culture: a pattern with only "one" and
    /// "other" is English (or German) text, which is what a Ukrainian phone gets for a
    /// resource not yet translated, and Ukrainian's rule would pick "one" for 21 there
    /// ("21 item"). A form the pattern lacks falls back to "other", then to the last form.
    /// </remarks>
    public static string Format(string pattern, int count, CultureInfo culture, params object?[] args)
    {
        var forms = Parse(pattern);
        var category = forms.ContainsKey(PluralCategory.Few) || forms.ContainsKey(PluralCategory.Many)
            ? CategoryOf(count, culture)
            : CategoryOf(count, CultureInfo.InvariantCulture);
        var text = forms.TryGetValue(category, out var form) ? form
            : forms.TryGetValue(PluralCategory.Other, out var other) ? other
            : forms.Values.Last();
        return string.Format(culture, text, args.Prepend(count).ToArray());
    }

    /// <summary>
    /// The forms in a pattern, by category. Throws if one is not "category: text". A
    /// form's own text cannot contain "|". Whitespace around a form goes, except
    /// no-break spaces, which are part of the text.
    /// </summary>
    public static IReadOnlyDictionary<PluralCategory, string> Parse(string pattern)
    {
        var forms = new Dictionary<PluralCategory, string>();
        foreach (var part in pattern.Split('|'))
        {
            var colon = part.IndexOf(':');
            if (colon < 0 || !Enum.TryParse<PluralCategory>(part[..colon].Trim(), ignoreCase: true, out var category))
                throw new FormatException($"'{part.Trim()}' in \"{pattern}\" is not a plural form like 'one: {{0}} item'.");

            forms[category] = part[(colon + 1)..].Trim(' ', '\t', '\r', '\n');
        }

        return forms;
    }

    /// <summary>The forms a language needs, so a test can check each resource has them.</summary>
    public static IReadOnlySet<PluralCategory> CategoriesFor(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "uk"
            ? new HashSet<PluralCategory> { PluralCategory.One, PluralCategory.Few, PluralCategory.Many }
            : new HashSet<PluralCategory> { PluralCategory.One, PluralCategory.Other };
}
