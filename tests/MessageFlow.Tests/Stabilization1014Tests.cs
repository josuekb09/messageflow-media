using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MessageFlow.App;
using MessageFlow.App.ChurchSongs;
using MessageFlow.App.Controls;
using MessageFlow.App.FreePages;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.14, Josué's test of the first FINAL installer: the last line of a verse cut at the bottom,
/// verses and song sections on several pages, and "king" finding "kind" and "sing" in a sermon.
/// </summary>
public class Stabilization1014Tests
{
    private const string TitusOneSeven =
        "For a bishop must be blameless, as the steward of God; not selfwilled, not soon angry, not given to wine, no striker, not given to filthy lucre;";

    private const string EstherEightNine =
        "Then were the king's scribes called at that time in the third month, that is, the month Sivan, on the three and twentieth day thereof; " +
        "and it was written according to all that Mordecai commanded unto the Jews, and to the lieutenants, and the deputies and rulers of the " +
        "provinces which are from India unto Ethiopia, an hundred twenty and seven provinces, unto every province according to the writing thereof, " +
        "and unto every people after their language, and to the Jews according to their writing, and according to their language.";

    private static readonly string LongSection = string.Join("\n", Enumerable.Range(1, 12).Select(line => $"Line {line} of a very long song section typed on one slide"));

    /// <summary>The TextBlock style of App.xaml: what the first installer drew and no test had seen.</summary>
    private static Style AppTextStyle()
    {
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display));
        return style;
    }

    public static TheoryData<double, double> Screens => new()
    {
        { 1920, 1080 }, { 1366, 768 }, { 1024, 768 }, { 1278, 649 } // the last: a maximised window at 150 %
    };

    [Theory]
    [MemberData(nameof(Screens))]
    public void With_the_styles_of_the_application_nothing_is_cut_in_the_real_window(double width, double height)
    {
        Sta.Run(() =>
        {
            var database = Path.Combine(Path.GetTempPath(), $"mf-tests-{Guid.NewGuid():N}.db");
            using var provider = new ServiceCollection()
                .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite($"Data Source={database};Pooling=False"))
                .BuildServiceProvider();
            var viewModel = new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>());
            var window = new ProjectWindow(viewModel);
            window.Resources[typeof(TextBlock)] = AppTextStyle();
            var outer = (Grid)window.FindName("ProjectionOuter");
            var stage = (Grid)window.FindName("ParagraphStage");
            var body = (TextBlock)window.FindName("ParagraphTextBlock");
            var active = typeof(MainViewModel).GetProperty(nameof(MainViewModel.ActiveProjectionContent))!;
            var pages = (List<string>)typeof(ProjectWindow).GetField("projectionPages", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;

            // Every length from a few words to the longest verse: the line breaks fall everywhere.
            var words = EstherEightNine.Split(' ');
            var texts = Enumerable.Range(1, words.Length / 3).Select(n => string.Join(' ', words.Take(n * 3))).Append(TitusOneSeven);
            foreach (var text in texts)
            {
                active.SetValue(viewModel, new ProjectedContentSnapshot(ProjectionContentType.Bible, "Titus 1:7", string.Empty, text));
                window.UpdateProjectionLayout(width, height);
                (outer.Width, outer.Height) = (width, height);
                outer.Measure(new Size(width, height));
                outer.Arrange(new Rect(0, 0, width, height));
                outer.UpdateLayout();

                Assert.Equal(text, Assert.Single(pages));
                // With no height limit: inside the stage WPF never reports more than the room it has.
                body.Measure(new Size(stage.ActualWidth, double.PositiveInfinity));
                Assert.True(body.DesiredSize.Height <= stage.ActualHeight + 0.5, $"cut at {body.FontSize} px: {body.DesiredSize.Height} > {stage.ActualHeight}: {text}");
                body.InvalidateMeasure();
            }

            window.Close();
            File.Delete(database);
        });
    }

    [Fact]
    public void Every_block_of_projected_text_is_drawn_as_it_is_measured()
    {
        Sta.Run(() =>
        {
            var wrong = new List<string>();
            foreach (var stage in new Grid[] { new SongSlideStage(), new FreePageStage() })
            {
                stage.Resources[typeof(TextBlock)] = AppTextStyle();
                void Visit(DependencyObject parent)
                {
                    foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
                    {
                        if (child is TextBlock block && TextOptions.GetTextFormattingMode(block) != TextFormattingMode.Ideal)
                        {
                            wrong.Add($"{stage.GetType().Name}: {block.Name}");
                        }

                        Visit(child);
                    }
                }

                Visit(stage);
            }

            Assert.Empty(wrong);
        });
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void A_verse_and_a_song_section_are_always_on_one_screen_even_with_A_plus(double width, double height)
    {
        Sta.Run(() =>
        {
            foreach (var (type, text) in new[] { (ProjectionContentType.Bible, EstherEightNine + " " + EstherEightNine), (ProjectionContentType.Song, LongSection) })
            {
                foreach (var scale in new[] { 0.8, 1.0, 1.4 })
                {
                    var layout = ProjectionAutoFitEngine.CalculateLayout(type, "Title", string.Empty, text, width, height, operatorScaleMultiplier: scale);
                    Assert.Equal(text, Assert.Single(layout.Pages));
                    Assert.False(layout.IsPaginated);
                    Assert.True(ProjectionAutoFitEngine.DoesTextFit(text, layout.StageWidth, layout.StageHeight, layout.FontSize,
                        ProjectionAutoFitEngine.BodyWeight, TextAlignment.Center, type), $"{type} {layout.FontSize}");
                }
            }
        });
    }

    [Fact]
    public void A_long_sermon_paragraph_still_has_pages()
    {
        Sta.Run(() => Assert.True(ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "Title", "Paragraph 1",
            string.Join(' ', Enumerable.Repeat(EstherEightNine, 4)), 1920, 1080).IsPaginated));
    }

    // ---- The find bar of an open sermon ----

    private static int[] Found(string typed, params string[] paragraphs) =>
        SermonPhraseSearch.FindInSermon(paragraphs.Select((text, index) => (index + 1, text)).ToList(), typed).Paragraphs.Select(paragraph => paragraph.Number).ToArray();

    [Theory]
    [InlineData("king", "He was very kind to me.", "I heard them sing.")]
    [InlineData("roi", "Il a la foi.", "C'est la loi.")]
    [InlineData("moto", "Alikuwa na mtoto.", "Motto wao.")]
    public void A_short_word_never_finds_another_word(string typed, string first, string second) =>
        Assert.Empty(Found(typed, first, second));

    [Fact]
    public void The_word_as_typed_hides_the_words_that_look_like_it()
    {
        Assert.Equal([2], Found("king", "He was kind.", "The King came.", "Two kings met."));
        Assert.Equal([2], Found("seal", "Nothing.", "The seals were opened.")); // no "seal": the longer form is offered
        Assert.Equal([2], Found("prophet", "The prophets spoke.", "The prophet spoke."));
        Assert.Equal([1], Found("prohpet", "The prophet spoke.", "Nothing here.")); // a long word may still be mistyped
    }

    [Fact]
    public void The_exact_phrase_hides_the_paragraphs_where_its_words_are_scattered()
    {
        Assert.Equal([2], Found("the word of God", "The great word that came of the living God.", "It is the Word of God."));
        Assert.Equal([1], Found("the word came of God", "The great word that came of the living God.", "Nothing here."));
    }

    [Fact]
    public void Quotes_ask_for_the_exact_phrase()
    {
        Assert.Empty(Found("\"word of God\"", "The word that came of God."));
        Assert.Equal([2], Found("“word of God”", "The word that came of God.", "The Word of God came."));
    }

    private static ParagraphResultViewModel Paragraph(string text) =>
        new(1, 1, "Title", "47-1221", 1947, 1, string.Empty, text, string.Empty, 1);

    [Theory]
    [InlineData("the evening light")]
    [InlineData("KING")]
    public void The_card_shows_the_words_found_wherever_they_are(string typed)
    {
        var filler = string.Join(' ', Enumerable.Repeat("some other words", 30));
        var paragraph = Paragraph($"{filler}, the evening light of the King, {filler}. The king again.");
        Assert.Equal(paragraph.ParagraphTextPreview, paragraph.CardText);

        paragraph.MarkMatch(typed);
        string[] Marked(string text, string ranges) => ranges.Split(' ').Select(range => range.Split('+').Select(int.Parse).ToArray()).Select(range => text.Substring(range[0], range[1])).ToArray();
        Assert.All(Marked(paragraph.CardText, paragraph.CardMatchRanges), words => Assert.Equal(typed, words, ignoreCase: true));
        Assert.Equal(typed == "KING" ? 2 : 1, Marked(paragraph.FullParagraphText, paragraph.MatchRanges).Length);
        // Only a piece of the stored text, never changed.
        Assert.Contains(paragraph.CardText.Trim('…', ' '), paragraph.FullParagraphText);

        paragraph.MarkMatch(null);
        Assert.Equal((paragraph.ParagraphTextPreview, string.Empty, string.Empty), (paragraph.CardText, paragraph.CardMatchRanges, paragraph.MatchRanges));
    }

    private static void WithViewModel(Action<MainViewModel> check) => Sta.Run(() =>
    {
        var database = Path.Combine(Path.GetTempPath(), $"mf-tests-{Guid.NewGuid():N}.db");
        using var provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite($"Data Source={database};Pooling=False"))
            .BuildServiceProvider();
        check(new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>()));
        File.Delete(database);
    });

    private static void Set(MainViewModel viewModel, string field, object? value) =>
        typeof(MainViewModel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(viewModel, value);

    private static ParagraphResultViewModel Numbered(int number, string text) =>
        new(1, number, "Title", "47-1221", 1947, number, string.Empty, text, string.Empty, 1);

    [Fact]
    public void A_search_of_the_whole_library_highlights_its_cards() => WithViewModel(viewModel =>
    {
        Set(viewModel, "searchText", "evening light");
        typeof(MainViewModel).GetMethod("SetResults", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(viewModel,
            [new List<ParagraphResultViewModel> { Numbered(1, "The evening light."), Numbered(2, "It is the evening light time.") }, null, false]);

        Assert.Equal(2, viewModel.ParagraphResults.Count);
        Assert.All(viewModel.ParagraphResults, card => Assert.NotEmpty(card.CardMatchRanges));
    });

    [Fact]
    public void Typing_a_word_letter_by_letter_does_not_move_the_operator_away() => WithViewModel(viewModel =>
    {
        // "go" is found in paragraph 1 first; the operator was on 4, which holds the whole word.
        var paragraphs = new List<ParagraphResultViewModel>
        {
            Numbered(1, "Then we go."), Numbered(2, "He may go on."), Numbered(3, "The gospel is good."), Numbered(4, "The gospel again.")
        };
        Set(viewModel, "isSermonReadingMode", true);
        Set(viewModel, "focusedSermonId", (int?)1);
        Set(viewModel, "focusedSermon", new SermonResultViewModel(1, "Title", "47-1221", 1947, 4));
        Set(viewModel, "focusedSermonParagraphs", paragraphs);
        viewModel.ParagraphResults.ReplaceAll(paragraphs);
        viewModel.SelectedParagraph = paragraphs[3];

        void Type(string text)
        {
            // No Application here to continue on: the continuation runs on the pool, so wait for it.
            var version = (int)typeof(MainViewModel).GetField("sermonWithinSearchRequestVersion", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(viewModel)!;
            ((Task)typeof(MainViewModel).GetMethod("ApplySermonWithinSearchAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(viewModel, [text, version, CancellationToken.None])!).Wait(TimeSpan.FromSeconds(20));
        }

        Type("go");
        Assert.Equal(1, viewModel.SelectedParagraph!.ParagraphNumber);
        Assert.Empty(paragraphs[3].CardMatchRanges);
        Type("gospel");
        Assert.Equal(4, viewModel.SelectedParagraph!.ParagraphNumber);
        Assert.Equal("4+6", paragraphs[3].CardMatchRanges);
        Assert.Empty(paragraphs[0].CardMatchRanges);
    });

    private static string[] Highlighted(string text, string typed) =>
        HighlightedTextBlock.FindPhraseMatches(text, typed).Select(range => text.Substring(range.Start, range.Length)).ToArray();

    [Fact]
    public void Every_place_of_the_words_is_highlighted()
    {
        Assert.Equal(["King", "king", "KING"], Highlighted("The King said to the king: KING.", "king"));
        // The near match before the exact one is no longer skipped.
        Assert.Equal(["evening Lights", "evening Light", "evening light"],
            Highlighted("The evening Lights came. The evening Light is here, the evening light.", "evening light"));
        // Not its words scattered elsewhere.
        Assert.Equal(["word of God"], Highlighted("The word came of the living God. It is the word of God.", "word of God"));
        // Small typing errors are accepted, in a phrase or a long word.
        Assert.Equal(["evening light"], Highlighted("In the evening light.", "evning light"));
        Assert.Equal([1], Found("the evning light", "In the evening light.", "Nothing here."));
    }

    [Fact]
    public void Next_and_previous_match_follow_the_operator_and_go_round() => WithViewModel(viewModel =>
    {
        var paragraphs = new[] { "Nothing.", "We go.", "Nothing.", "They go.", "Nothing.", "I go and you go." }
            .Select((text, index) => Numbered(index + 1, text)).ToList();
        Set(viewModel, "isSermonReadingMode", true);
        Set(viewModel, "focusedSermonId", (int?)1);
        Set(viewModel, "focusedSermon", new SermonResultViewModel(1, "Title", "47-1221", 1947, 6));
        Set(viewModel, "focusedSermonParagraphs", paragraphs);
        Set(viewModel, "sermonWithinSearchText", "go");
        viewModel.ParagraphResults.ReplaceAll(paragraphs);
        viewModel.SelectedParagraph = paragraphs[0];
        int Move(string method)
        {
            ((Task)typeof(MainViewModel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(viewModel, [])!).Wait(TimeSpan.FromSeconds(20));
            return viewModel.SelectedParagraph!.ParagraphNumber;
        }

        int Next() => Move("SelectNextSermonWithinMatchAsync");
        int Previous() => Move("SelectPreviousSermonWithinMatchAsync");
        Move("ApplySermonWithinSearchNowAsync");
        Assert.Equal(3, viewModel.FocusedSermonMatchCount);
        Assert.Equal(2, viewModel.SelectedParagraph!.ParagraphNumber);
        Assert.Equal([4, 6, 2], new[] { Next(), Next(), Next() });
        Assert.Equal([6, 4], new[] { Previous(), Previous() });
        Assert.Equal("5+2", viewModel.PreviewMatchRanges);
        viewModel.SelectedParagraph = paragraphs[4]; // the operator clicked elsewhere
        Assert.Equal(6, Next());
        Assert.Equal("2+2 13+2", viewModel.PreviewMatchRanges); // both places in the paragraph
        viewModel.SelectedParagraph = paragraphs[2];
        Assert.Equal(2, Previous());
    });

    [Fact]
    public void Words_at_the_start_keep_the_usual_card()
    {
        var paragraph = Paragraph("Then they told me to go home and rest. " + string.Join(' ', Enumerable.Repeat("other words", 40)));
        paragraph.MarkMatch("go");
        Assert.Equal(paragraph.ParagraphTextPreview, paragraph.CardText);
        Assert.Equal("21+2", paragraph.CardMatchRanges);
    }
}
