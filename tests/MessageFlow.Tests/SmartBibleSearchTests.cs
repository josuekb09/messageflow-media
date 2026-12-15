using System.Diagnostics;
using System.IO;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace MessageFlow.Tests;

/// <summary>Book names, typing mistakes, scope and ranking of the 1.0.12 Bible word search.</summary>
public class SmartBibleSearchTests
{
    // ---- Words ----

    [Theory]
    [InlineData("Ténèbres", "tenebres")]
    [InlineData("TRÖMPETTE", "trompette")]
    [InlineData("trompettes", "trompette")]
    [InlineData("eaux", "eau")]
    [InlineData("churches", "church")]
    [InlineData("lights", "light")]
    public void Words_ignore_case_accents_and_plurals(string typed, string expectedSameAs)
    {
        Assert.Equal(
            BibleTextNormalizer.Tokenize(expectedSameAs).Single().Stem,
            BibleTextNormalizer.Tokenize(typed).Single().Stem);
    }

    [Fact]
    public void Apostrophes_split_words_and_positions_point_into_the_original_text()
    {
        const string text = "la voix d’un archange, l'Éternel";
        var tokens = BibleTextNormalizer.Tokenize(text);
        Assert.Equal(["la", "voix", "d", "un", "archange", "l", "eternel"], tokens.Select(token => token.Folded));
        var eternel = tokens.Last();
        Assert.Equal("Éternel", text.Substring(eternel.Start, eternel.Length));
    }

    [Theory]
    [InlineData("trompete", "trompette", 1)]
    [InlineData("archnage", "archange", 1)]
    [InlineData("evry", "every", 1)]
    [InlineData("lumiere", "lumiere", 0)]
    public void Edit_distance_counts_typing_mistakes(string a, string b, int expected)
    {
        Assert.Equal(expected, BibleTextNormalizer.EditDistance(a, b));
    }

    // ---- Book names ----

    [Theory]
    [InlineData("1 Th", "1 Thessalonians")]
    [InlineData("1 thes", "1 Thessalonians")]
    [InlineData("1 Thessaloniciens", "1 Thessalonians")]
    [InlineData("tesalonicien", "1 Thessalonians,2 Thessalonians")]
    [InlineData("corintien", "1 Corinthians,2 Corinthians")]
    [InlineData("1 Co", "1 Corinthians")]
    [InlineData("1 corintiens", "1 Corinthians")]
    [InlineData("Jean", "John")]
    [InlineData("Yohana", "John")]
    [InlineData("Psaumes", "Psalms")]
    [InlineData("Esaie", "Isaiah")]
    [InlineData("revelation", "Revelation")]
    [InlineData("apocalipse", "Revelation")]
    public void Book_names_are_recognised_with_abbreviations_and_typos(string typed, string expectedBooks)
    {
        var match = BibleBookResolver.Resolve(typed);
        Assert.True(match.IsMatch, $"'{typed}' was not recognised.");
        Assert.Equal(expectedBooks, string.Join(',', match.Books.Select(book => book.Name)));
    }

    [Theory]
    [InlineData("lite")]
    [InlineData("love")]
    [InlineData("light")]
    [InlineData("the")]
    public void Ordinary_words_are_not_taken_for_books(string typed)
    {
        Assert.False(BibleBookResolver.Resolve(typed).IsMatch, $"'{typed}' was taken for a book.");
    }

    // ---- Query with a book prefix ----

    [Fact]
    public void Book_prefix_then_words()
    {
        var query = BibleSmartQueryParser.Parse("1 Th trompette archange");
        Assert.Equal("1 Thessalonians", Assert.Single(query.Books).Name);
        Assert.Null(query.Chapter);
        Assert.Equal(["trompette", "archange"], query.Words);
    }

    [Fact]
    public void Book_prefix_with_chapter_then_words()
    {
        var query = BibleSmartQueryParser.Parse("1 Co 15 corruptible");
        Assert.Equal("1 Corinthians", Assert.Single(query.Books).Name);
        Assert.Equal(15, query.Chapter);
        Assert.Equal(["corruptible"], query.Words);
        Assert.Equal(BibleSearchScopeKind.Chapter, query.BookScope!.Kind);
    }

    [Fact]
    public void French_book_name_then_accented_words()
    {
        var query = BibleSmartQueryParser.Parse("Jean lumière ténèbres");
        Assert.Equal("John", Assert.Single(query.Books).Name);
        Assert.Equal(["lumiere", "tenebres"], query.Words);
    }

    [Theory]
    [InlineData("God so loved the world")]
    [InlineData("Jean")]
    [InlineData("lite of the wrld")]
    [InlineData("I am the light of the world")]
    [InlineData("am the light")]
    public void Plain_words_or_a_lone_book_have_no_book_prefix(string text)
    {
        Assert.False(BibleSmartQueryParser.Parse(text).HasBook);
    }

    [Fact]
    public void A_reference_is_still_a_reference()
    {
        Assert.True(BibleReferenceParser.TryParse("Jean 3:16", out var reference));
        Assert.Equal("John", reference.BookName);
        Assert.Equal(3, reference.Chapter);
        Assert.Equal(16, reference.Verse);
    }

    // ---- Scope ----

    [Fact]
    public void Scopes_contain_the_right_books_and_chapters()
    {
        Assert.True(BibleSearchScope.AllBible.Contains(1, 1));
        Assert.True(BibleSearchScope.OldTestament.Contains(39, 4));
        Assert.False(BibleSearchScope.OldTestament.Contains(40, 1));
        Assert.True(BibleSearchScope.NewTestament.Contains(66, 22));
        Assert.False(BibleSearchScope.NewTestament.Contains(19, 23));
        Assert.True(BibleSearchScope.ForBook("John").Contains(43, 3));
        Assert.False(BibleSearchScope.ForBook("John").Contains(42, 3));
        Assert.True(BibleSearchScope.ForChapter("John", 3).Contains(43, 3));
        Assert.False(BibleSearchScope.ForChapter("John", 3).Contains(43, 4));
    }

    // ---- Word groups: typos, synonyms, did-you-mean ----

    private static IReadOnlyDictionary<string, BibleVocabularyEntry> Vocabulary(params string[] words) =>
        words.ToDictionary(
            word => BibleTextNormalizer.Stem(word),
            word => new BibleVocabularyEntry(BibleTextNormalizer.Stem(word), word, 10));

    [Fact]
    public void A_misspelt_word_searches_the_closest_bible_words_and_suggests_one()
    {
        var groups = SmartBibleSearchService.BuildGroups(["trompete"], Vocabulary("trompette", "tempete"), isEnglish: false);
        var group = Assert.Single(groups);
        Assert.Contains("trompette", group.Alternatives);
        Assert.Null(group.ExactStem);
        Assert.Equal("trompette", group.Correction);
        Assert.Equal(
            "1 Th trompette archange",
            SmartBibleSearchService.BuildDidYouMean("1 Th trompete archange", new Dictionary<string, string> { ["trompete"] = "trompette" }));
    }

    [Fact]
    public void Kjv_you_also_matches_thee_thou_and_ye()
    {
        var vocabulary = Vocabulary("you", "thee", "thou", "ye", "truth");
        var english = Assert.Single(SmartBibleSearchService.BuildGroups(["you"], vocabulary, isEnglish: true));
        Assert.Contains("you", english.Alternatives);
        Assert.Contains("thee", english.Alternatives);
        Assert.Contains("thou", english.Alternatives);
        Assert.Contains("ye", english.Alternatives);

        var french = Assert.Single(SmartBibleSearchService.BuildGroups(["you"], vocabulary, isEnglish: false));
        Assert.Equal(["you"], french.Alternatives);
    }

    [Fact]
    public void Known_words_produce_no_suggestion()
    {
        Assert.Null(SmartBibleSearchService.BuildDidYouMean("trompette", new Dictionary<string, string>()));
    }
}

/// <summary>
/// The 30 real phrases (KJV, LSG, SWHULB) against the real library, opened read-only. Skipped
/// with a message when the library database is not present (for example on a build server).
/// </summary>
// 1.0.13: the timed library tests run one after the other, not beside each other.
[Collection("Library timing")]
public class SmartBibleSearchLibraryTests(ITestOutputHelper output)
{
    public static readonly (int Translation, string Text, string Expected)[] Phrases =
    [
        (1, "God so loved the world", "John 3:16"),
        (1, "light shineth in darkness", "John 1:5"),
        (1, "the Lord is my shepherd", "Psalms 23:1"),
        (1, "faith substance of things hoped", "Hebrews 11:1"),
        (1, "trump of God dead in Christ rise first", "1 Thessalonians 4:16"),
        (1, "you shall know the truth", "John 8:32"),
        (1, "corruptible put on incorruption", "1 Corinthians 15:53"),
        (1, "Jesus Christ same yesterday to day for ever", "Hebrews 13:8"),
        (1, "wages of sin is death", "Romans 6:23"),
        (1, "repent baptized evry one", "Acts 2:38"),
        (2, "Dieu a tant aimé le monde", "John 3:16"),
        (2, "1 Th trompette archange", "1 Thessalonians 4:16"),
        (2, "Jean lumière ténèbres", "John 1:5"),
        (2, "1 Co 15 corruptible", "1 Corinthians 15:53"),
        (2, "l'Eternel est mon berger", "Psalms 23:1"),
        (2, "foi ferme assurance choses qu'on espère", "Hebrews 11:1"),
        (2, "Jesus-Christ le même hier aujourd'hui eternellement", "Hebrews 13:8"),
        (2, "salaire du peche c'est la mort", "Romans 6:23"),
        (2, "venez a moi vous tous fatigues charges", "Matthew 11:28"),
        (2, "trompete archnge", "1 Thessalonians 4:16"),
        (3, "Mungu aliupenda ulimwengu", "John 3:16"),
        (3, "Yahwe ni mchungaji wangu", "Psalms 23:1"),
        (3, "Mwanzoni kulikuwako Neno", "John 1:1"),
        (3, "nuru yang'aa gizani", "John 1:5"),
        (3, "mshahara wa dhambi ni mauti", "Romans 6:23"),
        (3, "Yesu Kristo jana leo milele", "Hebrews 13:8"),
        (3, "tubuni mbatizwe jina la Yesu Kristo", "Acts 2:38"),
        (3, "sauti ya malaika mkuu parapanda", "1 Thessalonians 4:16"),
        (3, "mtaijua kweli itawaweka huru", "John 8:32"),
        (3, "Njoni kwangu mnaosumbuka mzigo", "Matthew 11:28")
    ];

    private static string? FindLibrary() => TestLibrary.Find();

    private static (MessageFlowDbContext Context, SmartBibleSearchService Service)? Open()
    {
        var library = FindLibrary();
        if (library is null)
        {
            return null;
        }

        var connection = new SqliteConnectionStringBuilder { DataSource = library, Mode = SqliteOpenMode.ReadOnly }.ToString();
        var context = new MessageFlowDbContext(new DbContextOptionsBuilder<MessageFlowDbContext>().UseSqlite(connection).Options);
        var indexPath = Path.Combine(Path.GetTempPath(), "MessageFlowTests", $"bible-search-v{BibleSearchIndex.FormatVersion}.db");
        return (context, new SmartBibleSearchService(context, BibleSearchIndex.For(indexPath, library)));
    }

    private static string LanguageOf(int translation) => translation switch { 1 => "English", 2 => "French", _ => "Swahili" };

    [Fact]
    public async Task Thirty_real_phrases_find_the_expected_verse_in_the_top_three_under_300_ms()
    {
        var opened = Open();
        if (opened is null)
        {
            output.WriteLine("Library database not found: test skipped.");
            return;
        }

        using var context = opened.Value.Context;
        var service = opened.Value.Service;
        var failures = new List<string>();
        var slowest = TimeSpan.Zero;
        foreach (var (translation, text, expected) in Phrases)
        {
            var request = new SmartBibleSearchRequest(text, translation, LanguageOf(translation));
            await service.SearchAsync(request); // first run loads the vocabulary; the operator's PC warms it at startup
            var best = TimeSpan.MaxValue;
            SmartBibleSearchResponse? response = null;
            for (var run = 0; run < 2; run++)
            {
                var stopwatch = Stopwatch.StartNew();
                response = await service.SearchAsync(request);
                best = stopwatch.Elapsed < best ? stopwatch.Elapsed : best;
            }

            slowest = best > slowest ? best : slowest;
            var top = response!.Hits.Take(3).Select(hit => $"{hit.Result.BookName} {hit.Result.Chapter}:{hit.Result.Verse}").ToList();
            output.WriteLine($"{(top.Contains(expected) ? "OK  " : "FAIL")} {best.TotalMilliseconds,5:F0} ms  [{translation}] {text} -> {string.Join(" ; ", top)}");
            if (!top.Contains(expected))
            {
                failures.Add($"[{translation}] '{text}': expected {expected}, top 3 = {string.Join(" ; ", top)}");
            }

            if (best > TimeSpan.FromMilliseconds(300))
            {
                failures.Add($"[{translation}] '{text}': {best.TotalMilliseconds:F0} ms (limit 300 ms)");
            }
        }

        output.WriteLine($"Slowest: {slowest.TotalMilliseconds:F0} ms");
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>
    /// 1.0.13 phase 4: ten verses per translation taken from the database, six words from the
    /// middle, as read, with a typing error or with a word missing; searched over the whole Bible
    /// and inside the verse's book ("Chercher dans 1 Samuel"). The verse must be in the top 3.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Ten_real_verses_per_translation_are_found_in_the_top_three(int translation)
    {
        var opened = Open();
        if (opened is null)
        {
            output.WriteLine("Library database not found: test skipped.");
            return;
        }

        using var context = opened.Value.Context;
        var service = opened.Value.Service;
        var verses = await context.BibleVerses.AsNoTracking()
            .Where(verse => verse.TranslationId == translation && verse.Text.Length >= 90 && verse.Text.Length <= 260)
            .OrderBy(verse => verse.Id)
            .Select(verse => new { verse.Id, verse.Text, Book = verse.BibleBook!.Name, verse.Chapter, verse.Verse })
            .ToListAsync();
        var failures = new List<string>();
        var report = new System.Text.StringBuilder();
        for (var index = 0; index < 10; index++)
        {
            var verse = verses[(int)((index + 0.5) * verses.Count / 10)];
            var words = verse.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => word.Trim('.', ',', ';', ':', '!', '?', '"', '«', '»', '“', '”', '(', ')', '\u2019', '\''))
                .Where(word => word.Length > 0)
                .ToList();
            var phrase = words.Skip(words.Count / 3).Take(6).ToList();
            var kind = (index % 3) switch { 0 => "as read", 1 => "typing error", _ => "word missing" };
            if (kind != "as read")
            {
                var longest = phrase.Select((word, at) => (word, at)).MaxBy(item => item.word.Length);
                if (longest.word.Length >= 5)
                {
                    var letters = longest.word.ToCharArray();
                    (letters[2], letters[3]) = (letters[3], letters[2]);
                    phrase[longest.at] = new string(letters);
                }
            }

            if (kind == "word missing")
            {
                phrase.RemoveAt(2);
            }

            var text = string.Join(' ', phrase);
            foreach (var scope in new[] { BibleSearchScope.AllBible, BibleSearchScope.ForBook(verse.Book) })
            {
                var response = await service.SearchAsync(new SmartBibleSearchRequest(text, translation, LanguageOf(translation), ChosenScope: scope));
                var rank = response.Hits.ToList().FindIndex(hit => hit.Result.VerseId == verse.Id) + 1;
                // The same words in another verse (parallel passages, repeated verses) can tie.
                var query = PhraseMatcher.ParseQuery(text);
                var own = PhraseMatcher.Find(query, verse.Text)?.Score ?? 0;
                var tied = rank > 3 && response.Hits.Take(rank - 1).All(hit => (PhraseMatcher.Find(query, hit.Result.Text)?.Score ?? 0) >= own - 1e-9);
                var line = $"[{translation}] {kind,-13} {scope.Kind,-9} rank {rank,3}: \"{text}\" -> {verse.Book} {verse.Chapter}:{verse.Verse}";
                output.WriteLine(line);
                report.AppendLine(line);
                if ((rank is < 1 or > 3) && !tied)
                {
                    failures.Add($"[{translation}] '{text}' ({kind}, {scope.Kind}): {verse.Book} {verse.Chapter}:{verse.Verse} at rank {rank}");
                }
            }
        }

        File.WriteAllText(Path.Combine(Path.GetTempPath(), $"mf-bible-phrase-{translation}.txt"), report.ToString());
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public async Task Scope_restricts_results_and_an_empty_open_scope_widens_to_the_whole_bible()
    {
        var opened = Open();
        if (opened is null)
        {
            output.WriteLine("Library database not found: test skipped.");
            return;
        }

        using var context = opened.Value.Context;
        var service = opened.Value.Service;

        var nt = await service.SearchAsync(new SmartBibleSearchRequest("lumière", 2, "French", ChosenScope: BibleSearchScope.NewTestament));
        Assert.NotEmpty(nt.Hits);
        Assert.All(nt.Hits, hit => Assert.True(hit.Result.BookOrder >= 40));

        var ot = await service.SearchAsync(new SmartBibleSearchRequest("lumière", 2, "French", ChosenScope: BibleSearchScope.OldTestament));
        Assert.NotEmpty(ot.Hits);
        Assert.All(ot.Hits, hit => Assert.True(hit.Result.BookOrder <= 39));

        var chapter = await service.SearchAsync(new SmartBibleSearchRequest("lumière", 2, "French", ChosenScope: BibleSearchScope.ForChapter("John", 1)));
        Assert.NotEmpty(chapter.Hits);
        Assert.All(chapter.Hits, hit => Assert.Equal((43, 1), (hit.Result.BookOrder, hit.Result.Chapter)));

        // The open chapter is only the default: a word it does not contain is looked for everywhere.
        var widened = await service.SearchAsync(new SmartBibleSearchRequest("archange", 2, "French", OpenScope: BibleSearchScope.ForChapter("John", 1)));
        Assert.True(widened.WidenedToAllBible);
        Assert.Contains(widened.Hits, hit => hit.Result.BookName == "1 Thessalonians");

        // A chosen scope is never widened behind the operator's back.
        var chosen = await service.SearchAsync(new SmartBibleSearchRequest("archange", 2, "French", ChosenScope: BibleSearchScope.ForChapter("John", 1)));
        Assert.Empty(chosen.Hits);
        Assert.False(chosen.WidenedToAllBible);
    }

    [Fact]
    public async Task Misspelt_word_gives_a_did_you_mean()
    {
        var opened = Open();
        if (opened is null)
        {
            output.WriteLine("Library database not found: test skipped.");
            return;
        }

        using var context = opened.Value.Context;
        var response = await opened.Value.Service.SearchAsync(new SmartBibleSearchRequest("trompete archnge", 2, "French"));
        Assert.Equal("trompette archange", response.DidYouMean);
        Assert.Contains("trompette", response.HighlightStems);
    }
}
