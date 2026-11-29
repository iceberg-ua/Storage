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

    [Fact]
    public void AMissingFormFallsBackToOther() =>
        Assert.Equal("2 items", Plural.Format("one: {0} item | other: {0} items", 2, Ukrainian));

    // The no-break space after the number is part of the text, and must survive the split.
    [Fact]
    public void FormatKeepsNoBreakSpaces() =>
        Assert.Equal("3 items", Plural.Format("one: {0} item | other: {0} items", 3, English));

    [Theory]
    [InlineData("{0} items")]
    [InlineData("one: {0} item | lots: {0} items")]
    public void ParseRejectsWhatIsNotAPattern(string pattern) =>
        Assert.Throws<FormatException>(() => Plural.Parse(pattern));
}
