using System.Text.RegularExpressions;
using MessageFlow.Core.Localization;

namespace MessageFlow.Tests;

/// <summary>Every 1.0.12 label exists in English, French and Kiswahili with the same placeholders.</summary>
public class Localization1012Tests
{
    [Fact]
    public void Every_new_label_is_written_in_all_three_languages()
    {
        var english = UiStrings1012.English.Keys.ToHashSet();
        Assert.Empty(english.Except(UiStrings1012.French.Keys));
        Assert.Empty(english.Except(UiStrings1012.Swahili.Keys));
        Assert.Empty(UiStrings1012.French.Keys.Except(english));
        Assert.Empty(UiStrings1012.Swahili.Keys.Except(english));
        Assert.All(UiStrings1012.French.Concat(UiStrings1012.Swahili), pair => Assert.False(string.IsNullOrWhiteSpace(pair.Value), pair.Key));
    }

    [Fact]
    public void Placeholders_match_in_every_language()
    {
        static string Placeholders(string value) =>
            string.Join(',', Regex.Matches(value, @"\{\d+\}").Select(match => match.Value).Order());

        foreach (var (key, value) in UiStrings1012.English)
        {
            Assert.Equal(Placeholders(value), Placeholders(UiStrings1012.French[key]));
            Assert.Equal(Placeholders(value), Placeholders(UiStrings1012.Swahili[key]));
        }
    }

    [Fact]
    public void New_labels_reach_the_running_language_tables()
    {
        foreach (var key in UiStrings1012.English.Keys)
        {
            Assert.Equal(UiStrings1012.English[key], UiStringsEnglish.Values[key]);
            Assert.Equal(UiStrings1012.French[key], UiStringsFrench.Values[key]);
            Assert.Equal(UiStrings1012.Swahili[key], UiStringsSwahili.Values[key]);
        }
    }

    [Fact]
    public void French_interface_says_predications_not_sermons()
    {
        Assert.Equal("Prédications", UiStringsFrench.Values["Nav_Sermons"]);
        Assert.Equal("Sermons", UiStringsEnglish.Values["Nav_Sermons"]);
        var leftovers = UiStringsFrench.Values
            .Where(pair => Regex.IsMatch(pair.Value, @"\bsermons?\b", RegexOptions.IgnoreCase))
            .Select(pair => pair.Key)
            .ToList();
        Assert.Empty(leftovers);
    }
}
