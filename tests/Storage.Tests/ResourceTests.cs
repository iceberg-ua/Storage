using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Storage.Core.Localization;
using Storage.Core.Models;

namespace Storage.Tests;

// The app's text is in AppResources.resx (English) with a file per language beside it. A
// missing key falls back to English without a sound, and a broken {0} only shows when that
// screen is opened in that language, so these check the files against each other. The
// files are copied beside the test assembly by the test project.
public partial class ResourceTests
{
    private static readonly string StringsDir = Path.Combine(AppContext.BaseDirectory, "strings");

    private static readonly Lazy<Dictionary<string, string>> English = new(() => Load("AppResources.resx"));

    public static TheoryData<string> Files() =>
        new(Directory.GetFiles(StringsDir, "AppResources*.resx").Select(Path.GetFileName)!);

    [Theory]
    [MemberData(nameof(Files))]
    public void EveryValueIsAUsableFormat(string file)
    {
        foreach (var (key, value) in Load(file))
        {
            var forms = IsPlural(value) ? Plural.Parse(value).Values.ToArray() : [value];
            foreach (var form in forms)
            {
                var ex = Record.Exception(() => string.Format(CultureInfo.InvariantCulture, form, 1, "a", "b", "c"));
                Assert.True(ex is null, $"{file}: {key} is not a valid format: \"{form}\"");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void CountedTextHasTheFormsItsLanguageNeeds(string file)
    {
        var culture = CultureOf(file);
        foreach (var (key, value) in Load(file).Where(e => IsPlural(English.Value.GetValueOrDefault(e.Key) ?? e.Value)))
        {
            Assert.True(IsPlural(value), $"{file}: {key} is counted in English but not here");
            Assert.Equal(Plural.CategoriesFor(culture).Order(), Plural.Parse(value).Keys.Order());
        }
    }

    // A language can leave a key out only at the cost of English in the middle of it.
    // English is checked against itself, which keeps the theory from running empty while
    // there is no translation yet.
    [Theory]
    [MemberData(nameof(Files))]
    public void ATranslationHasEveryKeyAndNoOthers(string file)
    {
        var keys = Load(file).Keys.ToHashSet();
        Assert.Empty(English.Value.Keys.Except(keys));
        Assert.Empty(keys.Except(English.Value.Keys));
    }

    // {1} missing from a translation drops a name; {2} added throws on that screen.
    [Theory]
    [MemberData(nameof(Files))]
    public void ATranslationFillsInTheSameValues(string file)
    {
        foreach (var (key, value) in Load(file))
        {
            var english = English.Value[key];
            if (IsPlural(english))
            {
                // A form may leave out the count ("the item"), never the other values.
                var expected = Placeholders(english).Where(p => p != 0).ToHashSet();
                foreach (var form in Plural.Parse(value).Values)
                    Assert.True(expected.SetEquals(Placeholders(form).Where(p => p != 0)), $"{file}: {key} \"{form}\"");
            }
            else
            {
                Assert.True(Placeholders(english).SetEquals(Placeholders(value)), $"{file}: {key} \"{value}\"");
            }
        }
    }

    [Fact]
    public void EveryTagColourHasAName() =>
        Assert.Empty(TagPalette.NameKeys.Except(English.Value.Keys));

    private static bool IsPlural(string value) => PluralPattern().IsMatch(value);

    private static HashSet<int> Placeholders(string value) =>
        Placeholder().Matches(value).Select(m => int.Parse(m.Groups[1].Value)).ToHashSet();

    private static CultureInfo CultureOf(string file)
    {
        var parts = file.Split('.');
        return CultureInfo.GetCultureInfo(parts.Length == 3 ? parts[1] : "en");
    }

    private static Dictionary<string, string> Load(string file) =>
        XDocument.Load(Path.Combine(StringsDir, file)).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string)d.Element("value")!);

    [GeneratedRegex(@"^\s*(one|few|many|other)\s*:")]
    private static partial Regex PluralPattern();

    [GeneratedRegex(@"\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex Placeholder();
}
