using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;

namespace MessageFlow.Tests;

/// <summary>1.0.14: one title rule, readable from the back, for every kind of text.</summary>
public sealed class ProjectionTitleTests
{
    private const string LongTitle = "Réunion Mensuelle de Zürich «La grande différence entre Matthieu 25:1-10 et 1 Thessaloniciens 4:13-17, Une voix est adressée aux vivants sur la Terre, et l'autre aux endormis du Ciel!» (Matthieu 25:1–10 et 1 Thessaloniciens 4:13–17) (1991-09-29, Zürich)";
    private static readonly FontFamily Font = new("Segoe UI");

    [Theory]
    [InlineData(1024, 768)]
    [InlineData(1280, 720)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    [InlineData(3840, 2160)]
    [InlineData(853.3, 480)]
    public void A_short_reference_is_twice_the_former_size_in_every_language(double width, double height)
    {
        Sta.Run(() =>
        {
            foreach (var reference in new[] { "John 3:16", "Jean 3:16", "Yohana 3:16" })
            {
                var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Bible, reference, string.Empty, "Jesus wept.", width, height);
                Assert.Equal(height * 0.08, layout.TitleFontSize, 1);
            }
        });
    }

    [Theory]
    [InlineData("The Children Of Israel VGR  \u00B7  Paragraph 3")]
    [InlineData("Traditional Christianity — Truth or Deception?  \u00B7  Paragraph 112")]
    [InlineData("Nous devons nous accrocher à chaque Parole de Dieu! (1985-06-02, Krefeld)  \u00B7  Paragraphe 41")]
    [InlineData(LongTitle)]
    public void A_long_title_fits_whole_between_words_and_in_even_lines(string title)
    {
        Sta.Run(() =>
        {
            foreach (var (width, height) in new[] { (1024.0, 768.0), (1366.0, 768.0), (1920.0, 1080.0) })
            {
                var stage = width * 0.94;
                var fit = ProjectionTitle.Fit(title, stage, height, Font, FontWeights.Bold);
                Assert.True(fit.FontSize >= height * 0.04 - 0.01);
                Assert.True(fit.Lines <= 2 || fit.FontSize <= height * 0.04 + 0.01, $"{fit.Lines} lines at {fit.FontSize}");
                Assert.True(ProjectionAutoFitEngine.WidestWordWidth(title, FontWeights.Bold, fit.FontSize) <= fit.Width);

                var block = new TextBlock { Text = title, FontFamily = Font, FontWeight = FontWeights.Bold, FontSize = fit.FontSize, LineHeight = fit.LineHeight, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextWrapping = TextWrapping.Wrap };
                block.Measure(new Size(fit.Width, double.PositiveInfinity));
                Assert.Equal(fit.Height, block.DesiredSize.Height, 0);
                if (fit.Lines == 2)
                {
                    // Even lines: the block is not much wider than half of the whole title.
                    block.TextWrapping = TextWrapping.NoWrap;
                    block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Assert.True(fit.Width <= (block.DesiredSize.Width * 0.72) + 2, $"{fit.Width:0} for a title of {block.DesiredSize.Width:0}");
                }
            }
        });
    }

    [Fact]
    public void The_title_size_does_not_move_from_paragraph_to_paragraph()
    {
        Sta.Run(() =>
        {
            foreach (var title in new[] { "The Seventh Seal", "The Children Of Israel", "The Church And Its Condition", "Questions And Answers On Hebrews" })
            {
                var sizes = new[] { 1, 9, 10, 99, 100, 412 }
                    .Select(n => ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, title, $"Paragraph {n}", "Amen.", 1920, 1080).TitleFontSize)
                    .Distinct();
                Assert.Single(sizes);
            }
        });
    }

    /// <summary>Whatever the title, the body never goes under its readable minimum and no word is lost.</summary>
    [Fact]
    public void The_body_keeps_its_readable_minimum_under_the_longest_title()
    {
        Sta.Run(() =>
        {
            var text = string.Join(" ", Enumerable.Range(1, 160).Select(i => i % 12 == 0 ? $"parole{i}." : $"parole{i}"));
            foreach (var (width, height) in new[] { (1024.0, 768.0), (1920.0, 1080.0) })
            {
                var layout = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Sermon, LongTitle, "Paragraphe 12", text, width, height);
                Assert.True(layout.FontSize >= ProjectionSizeRule.MinimumFontSize(height));
                Assert.Equal(text, string.Join(" ", layout.Pages));
                Assert.True(layout.HeaderBandHeight + layout.StageHeight + layout.FooterBandHeight <= height - (2 * layout.RootMargin.Top) + 0.5);
            }
        });
    }
}
