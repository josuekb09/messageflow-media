using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.13 fill fix: a song slide is shown at the largest size at which the whole slide fits under
/// its title line (3 % margins), at most one line per sixth of the screen height, never cut, the
/// song's own lines kept, and A- / A+ / Auto measured from that size.
/// </summary>
public class ProjectionSongFillTests
{
    private const string ShortChorus = "I surrender all,\nI surrender all";

    private const string LongVerse =
        "All to Jesus I surrender,\nAll to Him I freely give;\nI will ever love and trust Him,\nIn His presence daily live.\n" +
        "All to Jesus I surrender,\nHumbly at His feet I bow,\nWorldly pleasures all forsaken;\nTake me, Jesus, take me now.";

    private const string VeryLongLine =
        "Nous entendrons Son appel venez vous les bénis du Seigneur entrez dans la joie de votre Maître car le festin est préparé pour vous depuis la fondation du monde alléluia";

    public static TheoryData<double, double> Screens => new()
    {
        { 1920, 1080 },
        { 1366, 768 },
        { 1280, 1024 }, // 4:3
        { 1280, 720 },  // 1920x1080 at 150 %
    };

    private static Size Used(ProjectionLayoutResult layout, string page)
    {
        var block = new TextBlock
        {
            Text = page,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = ProjectionAutoFitEngine.BodyWeight,
            FontSize = layout.FontSize,
            LineHeight = layout.LineHeight,
            TextWrapping = TextWrapping.Wrap
        };
        block.Measure(new Size(layout.StageWidth, double.PositiveInfinity));
        return block.DesiredSize;
    }

    private static ProjectionLayoutResult Song(string text, double width, double height, double scale = 1) =>
        ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "25. I SURRENDER ALL", "Verse 1", text, width, height, operatorScaleMultiplier: scale);

    [Theory]
    [MemberData(nameof(Screens))]
    public void A_short_chorus_is_as_large_as_the_one_sixth_cap_allows_and_never_past_it(double width, double height)
    {
        Sta.Run(() =>
        {
            var layout = Song(ShortChorus, width, height);
            var cap = Math.Floor(ProjectionSizeRule.SongCapFontSize(height) / 0.5) * 0.5;
            var used = Used(layout, layout.Pages[0]);

            Assert.Single(layout.Pages);
            Assert.True(layout.LineHeight <= height / 6 + 0.01, $"{layout.LineHeight} > {height / 6}");
            Assert.True(layout.FontSize >= cap - 0.01 || used.Width >= layout.StageWidth * 0.9 || used.Height >= layout.StageHeight * 0.9,
                $"{layout.FontSize} px leaves the screen empty ({used.Width:0}x{used.Height:0} in {layout.StageWidth:0}x{layout.StageHeight:0})");
            Assert.True(layout.FontSize > ProjectionSizeRule.BaseFontSize(height), "a short chorus is larger than a sermon line");
        });
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void A_long_verse_fills_the_width_or_the_height_and_is_never_cut(double width, double height)
    {
        Sta.Run(() =>
        {
            var layout = Song(LongVerse, width, height);
            var used = Used(layout, layout.Pages[0]);

            Assert.Single(layout.Pages);
            Assert.Equal(0, layout.FooterBandHeight);
            Assert.True(used.Width <= layout.StageWidth && used.Height <= layout.StageHeight, $"cut: {used} in {layout.StageWidth}x{layout.StageHeight}");
            Assert.True(used.Width >= layout.StageWidth * 0.9 || used.Height >= layout.StageHeight * 0.9, $"small: {used} in {layout.StageWidth}x{layout.StageHeight}");

            // The song's own lines are kept: none of them is broken in two.
            var whole = new TextBlock { Text = layout.Pages[0], FontFamily = new FontFamily("Segoe UI"), FontWeight = ProjectionAutoFitEngine.BodyWeight, FontSize = layout.FontSize, LineHeight = layout.LineHeight };
            whole.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Assert.Equal(whole.DesiredSize.Height, used.Height, 1);

            // The margins are 3 % of the screen, the title line stays at the top.
            Assert.Equal(Math.Round(width * 0.03), layout.RootMargin.Left);
            Assert.Equal(Math.Round(height * 0.03), layout.RootMargin.Top);
            Assert.Equal("25. I SURRENDER ALL  ·  Verse 1", layout.HeaderText);
        });
    }

    [Theory]
    [MemberData(nameof(Screens))]
    public void A_line_wider_than_the_screen_wraps_at_a_word_and_keeps_every_word(double width, double height)
    {
        Sta.Run(() =>
        {
            var layout = Song(VeryLongLine, width, height);

            foreach (var page in layout.Pages)
            {
                var used = Used(layout, page);
                Assert.True(used.Height <= layout.StageHeight + 0.5, $"cut: {used.Height} > {layout.StageHeight}");
                Assert.True(ProjectionAutoFitEngine.WidestWordWidth(page, ProjectionAutoFitEngine.BodyWeight, layout.FontSize) <= layout.StageWidth);
            }

            var words = Regex.Split(string.Join(" ", layout.Pages), @"\s+").Where(word => word.Length > 0);
            Assert.Equal(VeryLongLine.Split(' '), words);
        });
    }

    [Fact]
    public void The_size_follows_the_window_when_it_changes()
    {
        Sta.Run(() =>
        {
            var large = Song(LongVerse, 1920, 1080);
            var small = Song(LongVerse, 960, 540);
            var square = Song(LongVerse, 1280, 1024);

            Assert.InRange(small.FontSize / large.FontSize, 0.47, 0.53);
            Assert.NotEqual(large.FontSize, square.FontSize);
            Assert.True(Used(square, square.Pages[0]).Width <= square.StageWidth);
        });
    }

    [Fact]
    public void Auto_fills_A_minus_goes_below_and_A_plus_never_goes_past_the_fill()
    {
        Sta.Run(() =>
        {
            var auto = Song(LongVerse, 1920, 1080);
            var smaller = Song(LongVerse, 1920, 1080, scale: 0.9);
            var larger = Song(LongVerse, 1920, 1080, scale: 1.3);

            Assert.True(auto.IsAtLargestFit);
            Assert.True(smaller.FontSize < auto.FontSize);
            Assert.False(smaller.IsAtLargestFit);
            Assert.Equal(auto.FontSize, larger.FontSize);
            Assert.True(larger.IsAtLargestFit);
        });
    }

    [Fact]
    public void Sermons_and_Bible_keep_their_size_rule()
    {
        Sta.Run(() =>
        {
            var expected = Math.Floor(ProjectionSizeRule.BaseFontSize(1080) / 0.5) * 0.5;
            var verse = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, "John 11:35", string.Empty, "Jesus wept.", 1920, 1080);

            Assert.Equal(expected, verse.FontSize);
            Assert.Equal(verse.HeaderBandHeight, verse.FooterBandHeight);
        });
    }

    [Fact]
    public void A_long_sermon_paragraph_in_a_small_window_is_never_cut_at_the_bottom()
    {
        Sta.Run(() =>
        {
            // The client area of a 1100x720 windowed projection (title bar and borders taken off).
            var paragraph = string.Join(" ", Enumerable.Repeat("And when sin has been confessed and fallen into the Blood of Jesus Christ, oh, my, it gives an abstract.", 7));
            var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, "The Breach Between The Seven Church Ages And The Seven Seals VGR", "Paragraph 118", paragraph, 1085, 683);

            foreach (var page in layout.Pages)
            {
                Assert.True(Used(layout, page).Height <= layout.StageHeight, $"cut at {layout.FontSize} px");
            }
        });
    }
}
