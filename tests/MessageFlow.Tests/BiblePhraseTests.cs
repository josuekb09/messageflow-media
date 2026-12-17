using MessageFlow.Search;

namespace MessageFlow.Tests;

/// <summary>1.0.13 F2: "Search a phrase in 1 Samuel 2".</summary>
public sealed class BiblePhraseTests
{
    [Theory]
    [InlineData("1 Thessalonians", "1 Thessalonians", null)]
    [InlineData("1 Thessalonians 4", "1 Thessalonians", 4)]
    [InlineData("1 Samuel 2:7", "1 Samuel", 2)]
    [InlineData("1 Samuel 2:", "1 Samuel", 2)]
    [InlineData("1 Samweli 2", "1 Samuel", 2)]
    [InlineData("1 Samweli", "1 Samuel", null)]
    [InlineData("Yohana ", "John", null)]
    [InlineData("Yohana 3:16", "John", 3)]
    [InlineData("Jean 3", "John", 3)]
    [InlineData("1 Thessaloniciens", "1 Thessalonians", null)]
    [InlineData("Cantique des cantiques 2", "Song of Solomon", 2)]
    public void A_reference_names_a_book_or_a_whole_chapter(string typed, string book, int? chapter)
    {
        var scope = BibleScopePhraseSearch.ScopeOf(typed);
        Assert.NotNull(scope);
        Assert.Equal([book], scope.BookNames);
        Assert.Equal(chapter, scope.Chapter);
    }

    [Theory]
    [InlineData("")]
    [InlineData("the trumpet of God")]
    [InlineData("lumière ténèbres")]
    [InlineData("1 Samuel Eli sons")]
    [InlineData("Yohana nuru")]
    [InlineData("2")]
    public void Words_are_not_a_reference(string typed) => Assert.Null(BibleScopePhraseSearch.ScopeOf(typed));

    private static BibleSearchResult Verse(int verse, string text) =>
        new(verse, 1, "King James", "KJV", 9, "1 Samuel", 9, 2, verse, text);

    private static readonly BibleScopePhraseSearch Chapter = new(
    [
        Verse(1, "And Hannah prayed, and said, My heart rejoiceth in the LORD"),
        Verse(7, "The LORD maketh poor, and maketh rich: he bringeth low, and lifteth up."),
        Verse(8, "He raiseth up the poor out of the dust, and lifteth up the beggar"),
        Verse(12, "Now the sons of Eli were sons of Belial; they knew not the LORD."),
    ]);

    private static int[] Find(string phrase) => Chapter.Search(phrase).Select(hit => hit.Verse.Verse).ToArray();

    [Fact]
    public void Words_in_the_order_typed_come_first()
    {
        Assert.Equal(7, Find("maketh poor")[0]);
        Assert.Equal(8, Find("raiseth up the poor")[0]);
        Assert.Equal([12], Find("sons of Eli"));
    }

    [Theory]
    [InlineData("makteh porr", 7)]   // two typing errors
    [InlineData("hannah pray", 1)]   // the last word is still being typed
    [InlineData("SONS  bélial", 12)]
    public void Typing_errors_accents_and_unfinished_words_are_accepted(string typed, int verse) => Assert.Equal(verse, Find(typed)[0]);

    [Fact]
    public void Only_the_matched_words_are_highlighted()
    {
        var hit = Chapter.Search("sons of Eli").Single();
        Assert.Equal(["sons", "of", "Eli"], hit.Matched.Select(range => hit.Verse.Text.Substring(range.Start, range.Length)));
        hit = Chapter.Search("beggar").Single();
        Assert.Equal(["beggar"], hit.Matched.Select(range => hit.Verse.Text.Substring(range.Start, range.Length)));
    }

    [Fact]
    public void Nothing_outside_the_scope_is_shown() => Assert.Empty(Find("trumpet archangel"));

    [Theory]
    [InlineData("coeur", "Mon cœur se réjouit en l'Éternel")]
    [InlineData("rejouit eternel", "Mon cœur se réjouit en l'Éternel")]
    [InlineData("you", "I say unto thee, arise")]
    public void Ligatures_accents_and_old_english_are_the_same_word(string typed, string text) =>
        Assert.Single(new BibleScopePhraseSearch([Verse(1, text)]).Search(typed));
}
