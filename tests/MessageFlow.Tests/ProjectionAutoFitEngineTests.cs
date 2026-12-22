using System.Text.RegularExpressions;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;

namespace MessageFlow.Tests;

public class ProjectionAutoFitEngineTests
{
    private static readonly string LongParagraph = string.Join(" ", Enumerable.Repeat(
        "And the Word was made flesh, and dwelt among us, and we beheld his glory, the glory as of the only begotten of the Father, full of grace and truth.",
        30));

    // Esther 8:9, the longest verse of the KJV.
    private const string EstherEightNine =
        "Then were the king's scribes called at that time in the third month, that is, the month Sivan, on the three and twentieth day thereof; " +
        "and it was written according to all that Mordecai commanded unto the Jews, and to the lieutenants, and the deputies and rulers of the " +
        "provinces which are from India unto Ethiopia, an hundred twenty and seven provinces, unto every province according to the writing thereof, " +
        "and unto every people after their language, and to the Jews according to their writing, and according to their language.";

    private static string[] Words(IEnumerable<string> pages) =>
        pages.SelectMany(page => Regex.Split(page.Trim(), @"\s+")).Where(word => word.Length > 0).ToArray();

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    [InlineData(853.3, 480)] // 1280x720 at 150%
    public void A_long_paragraph_is_split_into_screens_holding_exactly_the_original_words(double width, double height)
    {
        Sta.Run(() =>
        {
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "Title", "Paragraph 1", LongParagraph, width, height);

            Assert.True(layout.IsPaginated);
            Assert.Equal(Words([LongParagraph]), Words(layout.Pages));
            Assert.True(layout.FontSize >= layout.MinimumReadableFontSize - 0.01, $"{layout.FontSize} < {layout.MinimumReadableFontSize}");
        });
    }

    [Fact]
    public void Splitting_a_sentence_into_words_keeps_the_space_before_the_next_sentence()
    {
        Sta.Run(() =>
        {
            // One run-on sentence without clause marks forces a split by words; its last word must
            // not be glued to the first word of the next sentence ("Amen.And").
            var runOn = string.Join(" ", Enumerable.Repeat("and the word of the Lord came again", 80)) + ". And then it ended.";
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "Title", string.Empty, runOn, 1280, 720);

            Assert.Equal(Words([runOn]), Words(layout.Pages));
            Assert.DoesNotContain(layout.Pages, page => page.Contains("again.And", StringComparison.Ordinal));
        });
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1024, 768)]
    public void A_plus_never_cuts_a_text_that_fits_one_screen_and_makes_a_long_paragraph_larger(double width, double height)
    {
        Sta.Run(() =>
        {
            var fits = EstherEightNine[..EstherEightNine.IndexOf(", and unto every people", StringComparison.Ordinal)];
            ProjectionLayoutResult Esther(double scale, ProjectionContentType type = ProjectionContentType.Sermon) => ProjectionAutoFitEngine.CalculateLayout(
                type, "Esther 8:9", string.Empty, fits, width, height, operatorScaleMultiplier: scale);
            var auto = Esther(1);
            var asked = Esther(1.3);
            var smaller = Esther(0.95);

            // It fits on one screen: A+ keeps it whole, at its largest size.
            Assert.Single(auto.Pages);
            Assert.Single(asked.Pages);
            Assert.Equal(auto.FontSize, asked.FontSize);

            // Too long for one screen: A+ is larger, on more pages, every word kept.
            var text = string.Join(' ', Enumerable.Repeat(EstherEightNine, 4));
            ProjectionLayoutResult Long(double scale) => ProjectionAutoFitEngine.CalculateLayout(
                ProjectionContentType.Sermon, "Title", string.Empty, text, width, height, operatorScaleMultiplier: scale);
            var larger = Long(1.3);
            Assert.True(larger.FontSize > Long(1).FontSize);
            Assert.True(larger.Pages.Count > Long(1).Pages.Count);
            Assert.Equal(Words([text]), Words(larger.Pages));
            var verse = Esther(1.3, ProjectionContentType.Bible);
            Assert.Single(verse.Pages);
            Assert.Equal(Esther(1, ProjectionContentType.Bible).FontSize, verse.FontSize);
            Assert.True(larger.FontSize <= ProjectionSizeRule.CapFontSize(height));
            Assert.Equal(Math.Max(auto.MinimumReadableFontSize, Math.Floor(auto.FontSize * 0.95 * 2) / 2), smaller.FontSize);

            // Already at the largest size allowed: A+ changes nothing.
            var shortest = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 11:35", string.Empty, "Jesus wept.", width, height, operatorScaleMultiplier: 1.3);
            Assert.Equal(ProjectionSizeRule.CapFontSize(height), shortest.FontSize);
            Assert.True(shortest.IsAtLargestFit);
        });
    }

    [Theory]
    [InlineData(1024, 768)]
    [InlineData(1280, 720)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    [InlineData(3840, 2160)]
    [InlineData(682.7, 512)] // 1024x768 at 150 %
    public void A_line_is_never_smaller_than_a_14th_nor_larger_than_a_6th_of_the_screen(double width, double height)
    {
        Sta.Run(() =>
        {
            foreach (var type in Enum.GetValues<ProjectionContentType>())
            {
                foreach (var text in new[] { "Jesus wept.", EstherEightNine, LongParagraph })
                {
                    var layout = ProjectionAutoFitEngine.CalculateLayout(type, "Title", "Paragraph 1", text, width, height);
                    // A verse or a song section stays on one screen, smaller when it must (1.0.14).
                    Assert.True(layout.LineHeight >= height / 14 - 0.001 || ProjectionAutoFitEngine.StaysOnOneScreen(type) && layout.Pages.Count == 1, $"{type}: {layout.LineHeight} < {height / 14}");
                    Assert.True(layout.LineHeight <= height / 6 + 0.001, $"{type}: {layout.LineHeight} > {height / 6}");
                }
            }

            Assert.Equal(ProjectionFitKind.AtCap, ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 11:35", string.Empty, "Jesus wept.", width, height).FitKind);
        });
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1366, 768)]
    [InlineData(1024, 768)]
    public void A_text_on_one_screen_fills_it_whatever_its_kind(double width, double height)
    {
        Sta.Run(() =>
        {
            const string verse = "For God so loved the world, that he gave his only begotten Son, that whosoever believeth in him should not perish, but have everlasting life.";
            foreach (var type in Enum.GetValues<ProjectionContentType>())
            {
                var layout = ProjectionAutoFitEngine.CalculateLayout(type, "John 3:16", string.Empty, verse, width, height);
                var block = new System.Windows.Controls.TextBlock
                {
                    Text = layout.Pages.Single(),
                    FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
                    FontWeight = ProjectionAutoFitEngine.BodyWeight,
                    FontSize = layout.FontSize,
                    LineHeight = layout.LineHeight,
                    LineStackingStrategy = System.Windows.LineStackingStrategy.BlockLineHeight,
                    TextWrapping = System.Windows.TextWrapping.Wrap
                };
                block.Measure(new System.Windows.Size(layout.StageWidth, double.PositiveInfinity));
                Assert.True(block.DesiredSize.Height <= layout.StageHeight);
                Assert.True(block.DesiredSize.Width >= layout.StageWidth * 0.9 || block.DesiredSize.Height >= layout.StageHeight * 0.9,
                    $"{type}: {block.DesiredSize} in {layout.StageWidth}x{layout.StageHeight}");
                // The line height asked for is the one drawn (it was 1.33 instead of 1.15 until 1.0.13).
                Assert.Equal(0, block.DesiredSize.Height % layout.LineHeight, 1);
            }
        });
    }

    [Fact]
    public void Sermons_Bible_and_songs_share_one_frame()
    {
        Sta.Run(() =>
        {
            var sermon = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "The Seventh Seal", "Paragraph 12", "And so we're happy.", 1920, 1080);
            var verse = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 3:16 (KJV)", string.Empty, "For God so loved the world.", 1920, 1080);
            var song = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "AMAZING GRACE", "Verse 1", "Amazing grace\nhow sweet the sound", 1920, 1080);

            Assert.Equal(sermon.RootMargin, verse.RootMargin);
            Assert.Equal(sermon.HeaderBandHeight, verse.HeaderBandHeight);
            Assert.Equal(sermon.StageHeight, verse.StageHeight);
            Assert.Equal(sermon.RootMargin, song.RootMargin);
            Assert.Equal(sermon.StageHeight, song.StageHeight);
            Assert.Equal(sermon.TitleFontSize, song.TitleFontSize);
            Assert.Equal(sermon.TitleFontSize, verse.TitleFontSize);

            Assert.Equal("The Seventh Seal  \u00B7  Paragraph 12", sermon.HeaderText.Replace('\u00A0', ' '));
            Assert.Equal("John 3:16 (KJV)", verse.HeaderText);
            Assert.Equal("AMAZING GRACE  \u00B7  Verse 1", song.HeaderText.Replace('\u00A0', ' '));
        });
    }

    [Fact]
    public void A_minus_never_goes_below_the_readable_minimum()
    {
        Sta.Run(() =>
        {
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 11:35", string.Empty, "Jesus wept.", 1280, 720, operatorScaleMultiplier: 0.1);

            Assert.True(layout.FontSize >= layout.MinimumReadableFontSize - 0.01);
        });
    }

    [Fact]
    public void Song_pages_keep_every_source_line()
    {
        Sta.Run(() =>
        {
            var lines = Enumerable.Range(1, 40).Select(i => $"Mstari wa wimbo namba {i}").ToArray();
            var section = string.Join("\r\n", lines);
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "YESU RAFIKI", "Couplet - Slide 1", section, 1280, 720, isTitleSlide: true);

            Assert.Equal("YESU RAFIKI  \u00B7  Couplet - Slide 1", layout.HeaderText.Replace('\u00A0', ' '));
            Assert.Equal(lines, layout.Pages.SelectMany(page => page.Split('\n')).ToArray());
        });
    }

    [Fact]
    public void Content_without_a_header_or_number_reports_zero_sizes_the_window_must_not_apply()
    {
        Sta.Run(() =>
        {
            // The projection window skips non-positive sizes; applying them threw for every
            // Bible verse and song lyric slide.
            var song = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "Song", "Slide 2", "Line one\nLine two", 1920, 1080);
            var verse = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 3:16", string.Empty, "For God so loved the world.", 1920, 1080);

            Assert.Equal(0, song.NumberFontSize);
            Assert.Equal(0, verse.NumberFontSize);
            Assert.True(verse.TitleFontSize > 0);
        });
    }

    [Fact]
    public void A_word_wider_than_the_screen_is_shrunk_until_it_fits_whole()
    {
        Sta.Run(() =>
        {
            // Typed without spaces in the source slide; WPF would break it in two at the auto size.
            const string section = "TheMightyGodisJesus HeisthePrinceofpeace Jesus,EternalFatherTheRighteousKingisHe";
            foreach (var (width, height) in new[] { (1280.0, 720.0), (1920.0, 1080.0), (3840.0, 2160.0) })
            {
                var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "Song", "Slide 2", section, width, height);
                foreach (var page in layout.Pages)
                {
                    var widest = ProjectionAutoFitEngine.WidestWordWidth(page, ProjectionAutoFitEngine.BodyWeight, layout.FontSize);
                    Assert.True(widest <= layout.StageWidth, $"{widest} > {layout.StageWidth} at {width}x{height}");
                }
            }
        });
    }

    [Theory]
    [InlineData(1024, 768)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    public void A_run_together_word_breaks_after_its_inner_punctuation_and_stays_at_the_readable_minimum(double width, double height)
    {
        Sta.Run(() =>
        {
            // "Christ Returneth", slide 3, as typed in the source PPTX (spaces missing).
            const string section = "O Lord Jesus, how long, how longEre we shout the glad song—Christreturneth!Hallelujah!Hallelujah!Amen.Hallelujah! Amen.";
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "Christ Returneth", "Slide 3", section, width, height);

            var minimum = ProjectionSizeRule.MinimumFontSize(height);
            Assert.True(layout.FontSize >= minimum, $"{layout.FontSize} < {minimum} at {width}x{height}");
            foreach (var page in layout.Pages)
            {
                Assert.True(ProjectionAutoFitEngine.WidestWordWidth(page, ProjectionAutoFitEngine.BodyWeight, layout.FontSize) <= layout.StageWidth);
            }

            // Not one character added, removed or changed: only invisible break opportunities.
            var shown = ProjectionAutoFitEngine.WithoutBreakOpportunities(string.Join("\n", layout.Pages));
            Assert.Equal(section, shown);
        });
    }

    /// <summary>
    /// Like 54-0301 paragraph 10 (invented words here): names joined by ellipses are wider than a 1024 screen at the readable
    /// minimum. The line ends after an ellipsis; the size stays above the floor, the text unchanged.
    /// </summary>
    [Theory]
    [InlineData("to walk with us into the field of the Alphanites…Betanites…Gammanites…Deltanites… and Epsites")]
    [InlineData("their great-great-great-great-great-great-great-great-grandfathers lived there")]
    public void JoinedWordsNeverPushTheTextBelowTheReadableMinimum(string words)
    {
        Sta.Run(() =>
        {
            var text = string.Join(" ", Enumerable.Repeat(words + ".", 9));
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "Title", "", text, 1024, 768);
            Assert.True(layout.FontSize >= ProjectionSizeRule.MinimumFontSize(768), $"{layout.FontSize}");
            Assert.Equal(text, ProjectionAutoFitEngine.WithoutBreakOpportunities(string.Join(" ", layout.Pages)));
        });
    }

    [Fact]
    public void Punctuation_inside_a_word_that_fits_and_between_digits_is_left_alone()
    {
        Sta.Run(() =>
        {
            const string text = "Amen.Hallelujah 3.5 12:30";
            Assert.Same(text, ProjectionAutoFitEngine.AllowBreaksInsideLongWords(text, 10_000, 36));

            var opened = ProjectionAutoFitEngine.AllowBreaksInsideLongWords("x12:30y!Amen", 1, 36);
            Assert.Equal("x12:30y!​Amen", opened);
        });
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(853.3, 480)] // 1280x720 at 150%
    public void The_automatic_size_is_the_largest_that_fits(double width, double height)
    {
        Sta.Run(() =>
        {
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "Esther 8:9", string.Empty, EstherEightNine, width, height);
            Assert.Single(layout.Pages);
            Assert.Equal(ProjectionFitKind.Fill, layout.FitKind);
            // One point more (the engine keeps a hair of the area free) no longer fits.
            Assert.False(ProjectionAutoFitEngine.DoesTextFit(layout.Pages[0], layout.StageWidth - 2, layout.StageHeight - 2, layout.FontSize + 1,
                ProjectionAutoFitEngine.BodyWeight, System.Windows.TextAlignment.Center, ProjectionContentType.Bible));
        });
    }

    [Fact]
    public void Pages_are_balanced_and_shown_at_the_largest_size_that_needs_no_more_pages()
    {
        Sta.Run(() =>
        {
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "Title", "Paragraph 1", LongParagraph, 1920, 1080);

            Assert.Equal(ProjectionFitKind.Paged, layout.FitKind);
            Assert.True(layout.FontSize >= layout.MinimumReadableFontSize);
            Assert.Equal(Words([LongParagraph]), Words(layout.Pages));
            Assert.True(layout.Pages.Min(page => page.Length) * 2 >= layout.Pages.Max(page => page.Length));
        });
    }

    [Fact]
    public void The_longest_Bible_verse_stays_on_one_screen()
    {
        Sta.Run(() =>
        {
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "Esther 8:9", string.Empty, EstherEightNine, 1920, 1080);

            Assert.Single(layout.Pages);
            Assert.False(layout.IsPaginated);
        });
    }
}
