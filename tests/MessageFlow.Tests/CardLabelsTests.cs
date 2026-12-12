using System.IO;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.Localization;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.12 night check (Kiswahili acceptance): the sermon cards showed "Sermon | … | Brother Branham |
/// Brother Branham" in the French and Kiswahili menus. The type badge and the two library authors
/// now use the menu language; the stored names are not changed, and the source is not repeated
/// when it is the author.
/// </summary>
public sealed class CardLabelsTests
{
    [Fact]
    public void Library_authors_use_the_author_words_of_the_menu_language()
    {
        Assert.Equal(Localizer.Instance.Get("Author_Branham"), CardLabels.Person("Brother Branham"));
        Assert.Equal(Localizer.Instance.Get("Author_Frank"), CardLabels.Person(" brother frank "));
        Assert.Equal("Ewald Frank Mission", CardLabels.Person("Ewald Frank Mission"));
        Assert.Equal(string.Empty, CardLabels.Person(null));
    }

    [Theory]
    [InlineData("Sermon", "ContentType_Sermon")]
    [InlineData("SermonPdfCollection", "ContentType_Sermon")]
    [InlineData("Meeting", "ContentType_Meeting")]
    [InlineData("CircularLetter", "ContentType_CircularLetter")]
    [InlineData("Book", "ContentType_Book")]
    public void Type_badges_use_the_type_words(string type, string key)
    {
        Assert.Equal(Localizer.Instance.Get(key), CardLabels.ContentType(type));
    }

    [Fact]
    public void A_source_named_after_the_author_is_written_once()
    {
        var card = new SermonResultViewModel(1, "The Spoken Word Is the Original Seed", "62-0318", 1962, 0, AuthorDisplayName: "Brother Branham", SourceDisplayName: "Brother Branham");
        var author = Localizer.Instance.Get("Author_Branham");
        Assert.Equal(1, card.MetaLine.Split(" | ").Count(part => part == author));
    }

    [Fact]
    public void Cards_take_their_type_and_names_from_CardLabels()
    {
        var root = NoHardCodedStringsTests.Root();
        var sermon = File.ReadAllText(Path.Combine(root, @"src\MessageFlow.App\ViewModels\SermonResultViewModel.cs"));
        var paragraph = File.ReadAllText(Path.Combine(root, @"src\MessageFlow.App\ViewModels\ParagraphResultViewModel.cs"));
        Assert.Contains("ContentTypeDisplay => CardLabels.ContentType(EffectiveContentType)", sermon);
        Assert.Contains("ContentTypeDisplay => CardLabels.ContentType(EffectiveContentType)", paragraph);
        Assert.Contains("CardLabels.Person(AuthorDisplayName)", sermon);
        Assert.Contains("MatchCountDisplay => ParagraphCount == 1 ? Loc.T(\"Msg_OneMatch\") : Loc.F(\"Msg_ManyMatches\", ParagraphCount);", sermon);
        Assert.Contains("Loc.F(\"Card_Author\", CardLabels.Person(AuthorDisplayName))", paragraph);
        Assert.Contains("Loc.F(\"Card_Source\", CardLabels.Person(SourceDisplayName))", paragraph);
    }
}
