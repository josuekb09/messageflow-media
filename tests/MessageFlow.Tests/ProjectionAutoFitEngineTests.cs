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

    [Fact]
    public void A_plus_grows_a_short_text_but_never_past_what_fits_on_one_screen()
    {
        Sta.Run(() =>
        {
            const string verse = "For God so loved the world, that he gave his only begotten Son.";
            var auto = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 3:16", string.Empty, verse, 1920, 1080);
            var larger = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 3:16", string.Empty, verse, 1920, 1080, operatorScaleMultiplier: 1.3);
            var smaller = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 3:16", string.Empty, verse, 1920, 1080, operatorScaleMultiplier: 0.95);

            Assert.Equal(ProjectionFitKind.Base, auto.FitKind);
            Assert.True(larger.FontSize > auto.FontSize);
            Assert.InRange(smaller.FontSize, auto.FontSize * 0.95 - 0.6, auto.FontSize * 0.95 + 0.6);

            var reduced = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "Esther 8:9", string.Empty, EstherEightNine, 1920, 1080);
            var reducedLarger = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "Esther 8:9", string.Empty, EstherEightNine, 1920, 1080, operatorScaleMultiplier: 1.3);
            Assert.True(reduced.IsAtLargestFit);
            Assert.Equal(reduced.FontSize, reducedLarger.FontSize);
        });
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    public void Short_text_is_shown_at_the_base_size_and_not_blown_up(double width, double height)
    {
        Sta.Run(() =>
        {
            var expected = Math.Floor(ProjectionSizeRule.BaseFontSize(height) / 0.5) * 0.5;
            // Songs fill the screen instead (see ProjectionSongFillTests).
            foreach (var type in new[] { ProjectionContentType.Sermon, ProjectionContentType.Bible })
            {
                var layout = ProjectionAutoFitEngine.CalculateLayout(type, "John 11:35", string.Empty, "Jesus wept.", width, height);
                Assert.Equal(ProjectionFitKind.Base, layout.FitKind);
                Assert.Equal(expected, layout.FontSize);
            }

            // 1/12 of the height per line: 78 px text, 90 px lines at 1080.
            Assert.Equal(90, ProjectionSizeRule.BaseFontSize(1080) * ProjectionSizeRule.LineHeightFactor, 3);
        });
    }

    [Fact]
    public void Small_medium_large_and_extra_large_really_change_the_size()
    {
        Sta.Run(() =>
        {
            var sizes = ProjectionSizeRule.Presets
                .Select(preset => ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "Title", "Paragraph 1", "Jesus wept.", 1920, 1080, sizePresetFactor: preset.Factor).FontSize)
                .ToArray();

            Assert.Equal(sizes.OrderBy(size => size).ToArray(), sizes);
            Assert.Equal(4, sizes.Distinct().Count());
            Assert.InRange(sizes[3] / sizes[1], 1.28, 1.31);
        });
    }

    [Fact]
    public void Sermons_and_Bible_share_one_frame_and_songs_keep_the_same_header()
    {
        Sta.Run(() =>
        {
            var sermon = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "The Seventh Seal", "Paragraph 12", "And so we're happy.", 1920, 1080);
            var verse = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 3:16 (KJV)", string.Empty, "For God so loved the world.", 1920, 1080);
            var song = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "AMAZING GRACE", "Verse 1", "Amazing grace\nhow sweet the sound", 1920, 1080);

            Assert.Equal(sermon.RootMargin, verse.RootMargin);
            Assert.Equal(sermon.HeaderBandHeight, verse.HeaderBandHeight);
            Assert.Equal(sermon.StageHeight, verse.StageHeight);
            Assert.Equal(sermon.TitleFontSize, song.TitleFontSize);
            Assert.Equal(sermon.TitleFontSize, verse.TitleFontSize);

            Assert.Equal("The Seventh Seal  \u00B7  Paragraph 12", sermon.HeaderText);
            Assert.Equal("John 3:16 (KJV)", verse.HeaderText);
            Assert.Equal("AMAZING GRACE  \u00B7  Verse 1", song.HeaderText);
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

            Assert.Equal("YESU RAFIKI  \u00B7  Couplet - Slide 1", layout.HeaderText);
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

            var minimum = Math.Floor(ProjectionSizeRule.MinimumFontSize(height) / 0.5) * 0.5;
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
    public void A_paragraph_too_long_for_the_base_size_is_reduced_just_enough_before_any_page_cut(double width, double height)
    {
        Sta.Run(() =>
        {
            // The shape of "The Children Of Israel", paragraph 1.
            const string paragraph =
                "...?...Thousands and thousands of people have been attending. And each night, we've had to turn some away. " +
                "The armory and building...Anywhere from three to five thousand people away from the-from the services...And the " +
                "Lord has been opening the eyes of blind, and deaf, and the dumb, and the lame. And it's glorious to see the Lord " +
                "come into the meetings and to do these things. And so we're happy to be here tonight, and to see the people. " +
                "I started Friday or Saturday morning. I was supposed to be here last night, and I just got in about a little bit ago. " +
                "And so, eighteen hours layover. And I didn't get through till just a few moments ago.";
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "The Children Of Israel", "Paragraph 1", paragraph, width, height);

            Assert.Equal(ProjectionFitKind.Reduced, layout.FitKind);
            Assert.Single(layout.Pages);
            Assert.Equal(ProjectionAutoFitEngine.NormalizeProseText(paragraph), layout.Pages[0]);
            Assert.InRange(layout.FontSize, layout.MinimumReadableFontSize, layout.BaseFontSize - 0.5);
            // Reduced just enough: half a point larger no longer fits.
            Assert.False(ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "The Children Of Israel", "Paragraph 1", paragraph, width, height,
                operatorScaleMultiplier: (layout.FontSize + 0.5) / layout.BaseFontSize).FitKind == ProjectionFitKind.Base);
            Assert.True(layout.MinimumReadableFontSize >= Math.Floor(ProjectionSizeRule.MinimumFontSize(height) / 0.5) * 0.5 - 0.01);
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
