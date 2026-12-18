using System.Diagnostics;
using System.IO;
using System.Text;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.13 phase 3: a phrase heard in church finds its sermon. Typing errors, a missing word,
/// accents, numbers in words or digits; words in order first; only the phrase highlighted;
/// inside an open sermon, the exact paragraphs or the paragraph number typed.
/// </summary>
// 1.0.13: the timed library tests run one after the other, not beside each other.
[Collection("Library timing")]
public sealed class SermonPhraseSearchTests
{
    private static PhraseMatcher.Match? Find(string phrase, string text) => PhraseMatcher.Find(PhraseMatcher.ParseQuery(phrase), text);

    [Fact]
    public void Exact_phrase_is_found_and_only_it_is_marked()
    {
        const string text = "And the Lord said unto me, the Word of the Lord came to the prophet.";
        var match = Find("word of the lord came", text)!;

        Assert.True(match.Exact);
        Assert.Equal("Word of the Lord came", text.Substring(match.Start, match.Length));
    }

    [Theory]
    [InlineData("the sevnth seal was opened", "Then the Seventh Seal was opened in heaven.")] // missing letter
    [InlineData("the sevetnh seal was opened", "Then the Seventh Seal was opened in heaven.")] // swapped letters
    [InlineData("le septieme sceau fut ouvert", "Alors le septième Sceau fut ouvert dans le ciel.")] // no accents
    [InlineData("muhuri wa saba ulifunguliwa", "Kisha muhuri wa saba ulifunguliwa mbinguni.")]
    public void Typing_errors_and_accents_do_not_matter(string phrase, string text)
    {
        var match = Find(phrase, text);
        Assert.NotNull(match);
        Assert.Equal(PhraseMatcher.ParseQuery(phrase).Words.Count, match.Found);
    }

    [Fact]
    public void A_missing_word_is_allowed_but_less_good_than_the_whole_phrase()
    {
        const string text = "We are living in the very shadow of the coming of the Lord Jesus.";
        var whole = Find("the shadow of the coming of the Lord", text)!;
        var missing = Find("the shadow of the coming of Lord Jesus Christ", text)!;

        Assert.NotNull(missing);
        Assert.True(whole.Score > missing.Score);
    }

    [Fact]
    public void Words_in_the_order_typed_come_first()
    {
        var ordered = Find("faith of the bride", "This is the faith of the bride in the last day.")!;
        var scattered = Find("faith of the bride", "The bride had no faith of her own in that day.")!;

        Assert.True(ordered.Score > scattered.Score, $"{ordered.Score} vs {scattered.Score}");
    }

    [Fact]
    public void Unrelated_text_is_not_a_match()
    {
        Assert.Null(Find("the seventh seal was opened", "A man went down to Jericho and fell among thieves."));
    }

    [Theory]
    [InlineData("in 1963 the seals", "in nineteen sixty-three the seals were opened")]
    [InlineData("in nineteen sixty three the seals", "in 1963 the seals were opened")]
    [InlineData("in 1963 the seals", "in nineteen hundred and sixty-three the seals")]
    [InlineData("en 1963 les sceaux", "en mil neuf cent soixante-trois les sceaux")]
    [InlineData("vingt et un jours", "il a prié 21 jours")]
    [InlineData("mwaka 1963 mihuri", "mwaka elfu moja mia tisa sitini na tatu mihuri")]
    [InlineData("quatre-vingt-dix ans", "il avait 90 ans")]
    public void Numbers_in_words_or_digits_are_the_same(string phrase, string text)
    {
        var match = Find(phrase, text);
        Assert.NotNull(match);
        Assert.Equal(PhraseMatcher.ParseQuery(phrase).Words.Count, match.Found);
    }

    [Fact]
    public void Highlight_marks_the_phrase_not_every_word()
    {
        // "the" and "Lord" are everywhere; only the phrase is marked.
        const string text = "The Lord is good. The people of the Lord. And the Lord God of Israel spoke.";
        var ranges = MessageFlow.App.Controls.HighlightedTextBlock.FindPhraseMatches(text, "the Lord God of Israel");

        var range = Assert.Single(ranges);
        Assert.Equal("the Lord God of Israel", text.Substring(range.Start, range.Length));
    }

    [Fact]
    public void Excerpt_keeps_the_text_and_points_at_the_phrase()
    {
        var text = string.Join(" ", Enumerable.Repeat("word", 80)) + " the seventh seal " + string.Join(" ", Enumerable.Repeat("word", 80));
        var start = text.IndexOf("the seventh seal", StringComparison.Ordinal);
        var (excerpt, highlight) = SermonPhraseSearch.Excerpt(text, start, "the seventh seal".Length);

        Assert.Equal("the seventh seal", excerpt.Substring(highlight, "the seventh seal".Length));
        Assert.True(excerpt.Length < 260);
        Assert.Contains(excerpt.Trim('…', ' '), text);
    }

    private static readonly (int Number, string Text)[] Sermon =
    [
        (1, "Good evening, friends. Let us bow our heads."),
        (2, "The seventh seal is the coming of the Lord."),
        (3, "Now, we were talking about faith."),
        (4, "And then the seventh seal was opened in heaven."),
        (12, "The Seventh Seal, the coming of the Lord, a mystery.")
    ];

    [Fact]
    public void Inside_a_sermon_a_number_goes_to_the_paragraph()
    {
        Assert.Equal(12, SermonPhraseSearch.FindInSermon(Sermon, "12").GoToParagraph);
        Assert.Equal(3, SermonPhraseSearch.FindInSermon(Sermon, "§3").GoToParagraph);
        Assert.Null(SermonPhraseSearch.FindInSermon(Sermon, "99").GoToParagraph);
    }

    [Fact]
    public void Inside_a_sermon_a_phrase_lists_the_exact_paragraphs_in_order()
    {
        var found = SermonPhraseSearch.FindInSermon(Sermon, "seventh seal coming of the Lord");

        Assert.Null(found.GoToParagraph);
        Assert.Equal([2, 12], found.Paragraphs.Select(paragraph => paragraph.Number));
    }

    // ---- The real library: 10 real phrases per language taken from the database ----

    public static TheoryData<string> Languages => new() { "en", "fr", "sw" };

    [Theory]
    [MemberData(nameof(Languages))]
    public async Task Real_phrases_find_their_sermon(string language)
    {
        var library = TestLibrary.Find();
        if (library is null)
        {
            return;
        }

        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = library, Mode = SqliteOpenMode.ReadOnly }.ToString());
        await connection.OpenAsync();
        await using var context = new MessageFlowDbContext(new DbContextOptionsBuilder<MessageFlowDbContext>().UseSqlite(connection).Options);
        var search = new SermonPhraseSearch(context);

        // Brother Frank has no Swahili publication: 10 of Brother Branham there, 7 + 3 elsewhere.
        var samples = new List<(int Author, int SermonId, string Title, string Phrase, string Kind, int ParagraphId)>();
        foreach (var (author, count) in language == "sw" ? new[] { (1, 10) } : new[] { (1, 7), (3, 3) })
        {
            samples.AddRange(await RealPhrasesAsync(connection, language, author, count, samples.Count));
        }

        Assert.Equal(10, samples.Count);
        var report = new StringBuilder();
        var failures = new List<string>();
        foreach (var sample in samples)
        {
            var watch = Stopwatch.StartNew();
            var hits = await search.SearchAsync(sample.Phrase, sample.Author, language);
            watch.Stop();
            var rank = hits.ToList().FindIndex(hit => hit.SermonId == sample.SermonId) + 1;
            var source = rank > 0 ? hits[rank - 1] : null;
            // The same words in another sermon (a sermon preached twice, a quotation) can tie.
            var tiedAbove = source is not null && hits.Take(rank - 1).All(hit => hit.Score <= source.Score + 1e-9);
            report.AppendLine($"{language} {(sample.Author == 1 ? "Branham" : "Frank")} {sample.Kind,-14} rank {rank,2} of {hits.Count,3}, {watch.ElapsedMilliseconds,5} ms: \"{sample.Phrase}\" -> {sample.Title}");
            if (rank is < 1 or > 3 && !tiedAbove)
            {
                failures.Add($"\"{sample.Phrase}\" ({sample.Kind}): {sample.Title} at rank {rank}");
            }

            if (source is not null)
            {
                // The right paragraph first (or tied with the first: the same words twice).
                var own = source.Paragraphs.FirstOrDefault(paragraph => paragraph.ParagraphId == sample.ParagraphId);
                if (own is null || own.Score < source.Paragraphs[0].Score - 1e-9)
                {
                    failures.Add($"\"{sample.Phrase}\" ({sample.Kind}): {sample.Title}, its paragraph is not first");
                }

                var best = source.Paragraphs[0];
                Assert.InRange(best.HighlightStart, 0, best.Excerpt.Length - 1);
                Assert.InRange(best.HighlightStart + best.HighlightLength, 1, best.Excerpt.Length);
            }
        }

        File.WriteAllText(Path.Combine(Path.GetTempPath(), $"mf-phrase-search-{language}.txt"), report.ToString());
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + report);
    }

    /// <summary>
    /// Seven words from the middle of paragraphs spread over the library: as read, with a typing
    /// error in the longest word, or with a word left out and a typing error.
    /// </summary>
    private static async Task<List<(int, int, string, string, string, int)>> RealPhrasesAsync(SqliteConnection connection, string language, int author, int count, int offset)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.SermonId, s.Title, p.Text, p.Id
            FROM SermonParagraphs p JOIN Sermons s ON s.Id = p.SermonId
            WHERE s.Language = $language AND s.AuthorId = $author AND COALESCE(s.ContentType, '') <> 'NeedsReview'
              AND length(p.Text) BETWEEN 300 AND 900
            ORDER BY p.Id
            """;
        command.Parameters.AddWithValue("$language", language);
        command.Parameters.AddWithValue("$author", author);
        var rows = new List<(int SermonId, string Title, string Text, int ParagraphId)>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                rows.Add((reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3)));
            }
        }

        var result = new List<(int, int, string, string, string, int)>();
        for (var index = 0; index < count; index++)
        {
            var (sermonId, title, text, paragraphId) = rows[(int)((index + 0.5) * rows.Count / count)];
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => word.Trim('.', ',', ';', ':', '!', '?', '"', '«', '»', '“', '”', '(', ')'))
                .Where(word => word.Length > 0)
                .ToList();
            var phraseWords = words.Skip(words.Count / 3).Take(7).ToList();
            var kind = ((index + offset) % 3) switch { 0 => "as read", 1 => "typing error", _ => "word missing" };
            if (kind != "as read")
            {
                var longest = phraseWords.Select((word, at) => (word, at)).MaxBy(item => item.word.Length);
                if (longest.word.Length >= 5)
                {
                    var letters = longest.word.ToCharArray();
                    (letters[2], letters[3]) = (letters[3], letters[2]);
                    phraseWords[longest.at] = new string(letters);
                }
            }

            if (kind == "word missing")
            {
                phraseWords.RemoveAt(3);
            }

            result.Add((author, sermonId, title, string.Join(" ", phraseWords), kind, paragraphId));
        }

        return result;
    }
}
