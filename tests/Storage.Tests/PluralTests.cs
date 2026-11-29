using System.Globalization;
using Storage.Core.Localization;

namespace Storage.Tests;

public class PluralTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly CultureInfo Ukrainian = CultureInfo.GetCultureInfo("uk-UA");

    [Theory]
    [InlineData(1, PluralCategory.One)]
    [InlineData(21, PluralCategory.One)]
    [InlineData(101, PluralCategory.One)]
    [InlineData(2, PluralCategory.Few)]
    [InlineData(4, PluralCategory.Few)]
    [InlineData(22, PluralCategory.Few)]
    [InlineData(34, PluralCategory.Few)]
    [InlineData(0, PluralCategory.Many)]
    [InlineData(5, PluralCategory.Many)]
    [InlineData(11, PluralCategory.Many)]
    [InlineData(12, PluralCategory.Many)]
    [InlineData(14, PluralCategory.Many)]
    [InlineData(25, PluralCategory.Many)]
    [InlineData(111, PluralCategory.Many)]
    [InlineData(112, PluralCategory.Many)]
    public void UkrainianHasThreeForms(int count, PluralCategory expected) =>
        Assert.Equal(expected, Plural.CategoryOf(count, Ukrainian));

    [Theory]
    [InlineData(0, PluralCategory.Other)]
    [InlineData(1, PluralCategory.One)]
    [InlineData(2, PluralCategory.Other)]
    [InlineData(21, PluralCategory.Other)]
    public void EnglishAndGermanHaveTwo(int count, PluralCategory expected)
    {
        Assert.Equal(expected, Plural.CategoryOf(count, English));
        Assert.Equal(expected, Plural.CategoryOf(count, German));
    }

    [Theory]
    [InlineData(1, "1 предмет")]
    [InlineData(3, "3 предмети")]
    [InlineData(5, "5 предметів")]
    [InlineData(21, "21 предмет")]
    public void FormatPicksTheFormForTheCount(int count, string expected) =>
        Assert.Equal(expected, Plural.Format("one: {0} предмет | few: {0} предмети | many: {0} предметів", count, Ukrainian));

    [Fact]
    public void FormatFillsFurtherValues() =>
        Assert.Equal("Its 2 locations will move to 'Garage'.",
            Plural.Format("one: Its {0} location will move to '{1}'. | other: Its {0} locations will move to '{1}'.", 2, English, "Garage"));

    // English text on a Ukrainian phone, before (or without) its translation: English's
    // rule, not Ukrainian's, which would say "21 item".
    [Theory]
    [InlineData(1, "1 item")]
    [InlineData(2, "2 items")]
    [InlineData(21, "21 items")]
    public void EnglishTextKeepsEnglishRuleInUkrainian(int count, string expected) =>
        Assert.Equal(expected, Plural.Format("one: {0} item | other: {0} items", count, Ukrainian));

    [Fact]
    public void AMissingFormFallsBackToOther() =>
        Assert.Equal("5 x", Plural.Format("one: {0} a | few: {0} b | other: {0} x", 5, Ukrainian));

    // A no-break space at the edge of a form is part of the text and must survive the
    // split; ordinary whitespace and line breaks a translator's editor adds must not.
    [Fact]
    public void FormatKeepsNoBreakSpacesAndDropsOtherWhitespace()
    {
        const string pattern = "one: {0} item\u00A0 |\r\n other: {0} items\u00A0\t";
        Assert.Equal("3 items\u00A0", Plural.Format(pattern, 3, English));
        Assert.Equal("1 item\u00A0", Plural.Format(pattern, 1, English));
    }

    [Theory]
    [InlineData("{0} items")]
    [InlineData("one: {0} item | lots: {0} items")]
    public void ParseRejectsWhatIsNotAPattern(string pattern) =>
        Assert.Throws<FormatException>(() => Plural.Parse(pattern));
}
