using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MessageFlow.App.FreePages;
using MessageFlow.App.ProjectionThemes;

namespace MessageFlow.Tests;

/// <summary>1.0.12 backgrounds and themes: contrast, defaults, drawings kept out of the text, saved themes.</summary>
public sealed class ProjectionThemeTests : IDisposable
{
    /// <summary>John 1:5 exactly as in the King James Version of the library.</summary>
    private const string SampleVerse = "And the light shineth in darkness; and the darkness comprehended it not.";

    private const string SampleReference = "John 1:5";

    private readonly string root = Path.Combine(Path.GetTempPath(), $"mf-themes-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private ProjectionThemeService NewService() =>
        new(Path.Combine(root, "themes"), Path.Combine(root, "settings", "projection-theme.json"));

    [Fact]
    public void Contrast_follows_WCAG()
    {
        Assert.Equal(21, ThemeColors.Contrast(Colors.White, Colors.Black), 3);
        Assert.Equal(1, ThemeColors.Contrast(Colors.Gray, Colors.Gray), 3);
        Assert.True(ThemeColors.Contrast(Color.FromRgb(0x76, 0x76, 0x76), Colors.White) >= 4.5);
    }

    [Fact]
    public void There_are_eight_colours_six_gradients_and_nine_drawings()
    {
        Assert.Equal(8, ThemePalette.Colors.Count);
        Assert.Equal(6, ThemeGradients.All.Count);
        Assert.Equal(9, ThemeMotifs.All.Count);
        Assert.Equal(ProjectionThemeService.BuiltIn.Count, ProjectionThemeService.BuiltIn.Select(theme => theme.Id).Distinct().Count());
    }

    [Fact]
    public void Every_built_in_theme_reads_at_WCAG_AA_with_its_automatic_text_colour()
    {
        Sta.Run(() =>
        {
            foreach (var theme in ProjectionThemeService.BuiltIn)
            {
                var look = ThemeLook.Resolve(theme);
                Assert.True(look.MeetsContrast, $"{theme.Id}: {look.WorstContrast:0.00}");
                Assert.True(look.TextColorIsAutomatic);
            }
        });
    }

    [Fact]
    public void Automatic_text_is_dark_on_light_backgrounds_and_white_on_dark_ones()
    {
        Sta.Run(() =>
        {
            Assert.Equal(ThemeColors.DarkText, ThemeLook.Resolve(ProjectionThemeService.BuiltIn.Single(theme => theme.Id == "solid-cream")).TextColor);
            Assert.Equal(ThemeColors.DarkText, ThemeLook.Resolve(ProjectionThemeService.BuiltIn.Single(theme => theme.Id == "gradient-sky")).TextColor);
            Assert.Equal(ThemeColors.LightText, ThemeLook.Resolve(ProjectionThemeService.BuiltIn.Single(theme => theme.Id == "solid-navy")).TextColor);
            Assert.Equal(ThemeColors.LightText, ThemeLook.Resolve(ProjectionThemeService.BuiltIn.Single(theme => theme.Id == "gradient-dawn")).TextColor);
        });
    }

    [Fact]
    public void A_chosen_text_colour_below_AA_is_never_used()
    {
        Sta.Run(() =>
        {
            var theme = new ProjectionTheme { Background = ThemeBackgroundKind.Solid, SolidColor = "cream", TextColor = "#FFFFFF" };
            var look = ThemeLook.Resolve(theme);
            Assert.True(look.TextColorIsAutomatic);
            Assert.Equal(ThemeColors.DarkText, look.TextColor);
            Assert.True(look.MeetsContrast);

            var readable = ThemeLook.Resolve(theme with { TextColor = "#131F3B" });
            Assert.False(readable.TextColorIsAutomatic);
            Assert.Equal(Color.FromRgb(0x13, 0x1F, 0x3B), readable.TextColor);
        });
    }

    [Fact]
    public void The_default_is_unchanged_black_screen_white_text()
    {
        Sta.Run(() =>
        {
            var look = ThemeLook.Resolve(null);
            Assert.Same(ThemeLook.Default, look);
            Assert.Equal(Colors.White, look.TextColor);
            Assert.Equal(Colors.Black, ((SolidColorBrush)look.Background).Color);
            Assert.Null(look.Motif);
        });

        var service = NewService();
        Assert.False(service.Settings.ApplyToLibrary);
        Assert.Null(service.LibraryTheme);
    }

    [Fact]
    public void A_picture_theme_reads_its_picture_under_the_veil()
    {
        Sta.Run(() =>
        {
            var service = NewService();
            var source = Path.Combine(root, "white.png");
            Directory.CreateDirectory(root);
            SavePng(source, 64, 36, Colors.White);
            var name = service.ImportImage(source);

            var light = new ProjectionTheme { Background = ThemeBackgroundKind.Image, ImageFileName = name, ImageOverlay = 0.2 };
            var lightLook = ThemeLook.Resolve(light, service);
            Assert.Equal(ThemeColors.DarkText, lightLook.TextColor);
            Assert.NotNull(lightLook.Veil);
            Assert.True(lightLook.MeetsContrast);

            var dark = light with { ImageOverlay = -0.85 };
            var darkLook = ThemeLook.Resolve(dark, service);
            Assert.Equal(ThemeColors.LightText, darkLook.TextColor);
        });
    }

    [Fact]
    public void Saved_themes_and_the_library_setting_come_back_after_a_restart()
    {
        var service = NewService();
        var theme = new ProjectionTheme { Name = "Dimanche", Background = ThemeBackgroundKind.Gradient, GradientId = "forest", MotifId = "dove", FontFamily = "Georgia", MarginPercent = 9 };
        service.SaveCustom(theme);
        service.SaveSettings(new ProjectionThemeSettings { ApplyToLibrary = true, LibraryThemeId = theme.Id });

        var again = NewService();
        Assert.Equal(theme, again.Find(theme.Id));
        Assert.Equal(theme.Id, again.LibraryTheme?.Id);

        again.DeleteCustom(theme.Id);
        Assert.Null(again.Find(theme.Id));
        Assert.False(again.Settings.ApplyToLibrary);
        Assert.Null(NewService().LibraryTheme);
        Assert.Throws<InvalidOperationException>(() => again.SaveCustom(ProjectionThemeService.BuiltIn[0]));
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void Drawings_never_pass_behind_the_text_area(int width, int height)
    {
        Sta.Run(() =>
        {
            foreach (var theme in ProjectionThemeService.BuiltIn.Where(theme => theme.HasMotif))
            {
                var look = ThemeLook.Resolve(theme);
                var backdrop = new ThemeBackdrop();
                backdrop.Apply(look);
                var area = new Rect(width * 0.12, height * 0.12, width * 0.76, height * 0.76);
                backdrop.TextArea = area;
                var bitmap = Render(backdrop, width, height);

                var plain = new ThemeBackdrop();
                plain.Apply(look with { Motif = null });
                var reference = Render(plain, width, height);

                var inside = new Int32Rect((int)area.X + 2, (int)area.Y + 2, (int)area.Width - 4, (int)area.Height - 4);
                Assert.Equal(Pixels(reference, inside), Pixels(bitmap, inside));
                Assert.NotEqual(Pixels(reference, new Int32Rect(0, 0, width, height)), Pixels(bitmap, new Int32Rect(0, 0, width, height)));
            }
        });
    }

    /// <summary>
    /// Renders every built-in theme with a real verse on the projector's own free-page stage. With
    /// MF_THEME_SHOTS set, the pictures are kept there (docs\themes-1.0.12); otherwise they go to a
    /// temporary folder that is removed.
    /// </summary>
    [Fact]
    public void Every_theme_renders_at_1280x720_and_1920x1080()
    {
        var target = Environment.GetEnvironmentVariable("MF_THEME_SHOTS");
        var folder = string.IsNullOrWhiteSpace(target) ? Path.Combine(root, "shots") : target;
        Directory.CreateDirectory(folder);
        Sta.Run(() =>
        {
            var index = 0;
            foreach (var theme in ProjectionThemeService.BuiltIn)
            {
                index++;
                foreach (var (width, height) in new[] { (1280, 720), (1920, 1080) })
                {
                    var stage = new FreePageStage { Width = width, Height = height };
                    stage.Look = ThemeLook.Resolve(theme);
                    stage.Show(new FreePage { Text = SampleVerse, Reference = SampleReference, ThemeId = theme.Id });
                    Layout(stage, width, height);
                    stage.Refresh();
                    Layout(stage, width, height);
                    Assert.Equal(SampleVerse, stage.TextLayout!.Pages.Single());

                    var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(stage);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var stream = File.Create(Path.Combine(folder, $"{index:00}-{theme.Id}-{width}x{height}.png"));
                    encoder.Save(stream);
                }
            }
        });

        Assert.Equal(ProjectionThemeService.BuiltIn.Count * 2, Directory.GetFiles(folder, "*.png").Length);
    }

    private static FreePageStage Stage(ProjectionTheme? theme, int width, int height, FreePage page)
    {
        var stage = new FreePageStage { Width = width, Height = height };
        stage.Look = ThemeLook.Resolve(theme);
        stage.Show(page);
        Layout(stage, width, height);
        stage.Refresh();
        Layout(stage, width, height);
        return stage;
    }

    /// <summary>
    /// Josué's review of the 1.0.12 screenshots: the reference stands apart from the verse (above
    /// it, smaller, with space between, as on the black Bible projection) and the verse is unchanged.
    /// </summary>
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void The_reference_is_above_the_verse_smaller_and_apart(int width, int height)
    {
        Sta.Run(() =>
        {
            foreach (var theme in ProjectionThemeService.BuiltIn.Prepend(null))
            {
                var stage = Stage(theme, width, height, new FreePage { Text = SampleVerse, Reference = SampleReference, ThemeId = theme?.Id });
                var layout = stage.TextLayout!;
                Assert.Equal(SampleVerse, layout.Pages.Single());
                Assert.True(layout.ReferenceFontSize > 0);
                Assert.True(layout.ReferenceFontSize <= layout.FontSize * FreeTextFitter.MaxReferenceShare + 0.01,
                    $"{theme?.Id}: reference {layout.ReferenceFontSize} vs verse {layout.FontSize}");
                Assert.True(layout.ReferenceGap >= layout.ReferenceFontSize * 0.5, $"{theme?.Id}: gap {layout.ReferenceGap}");

                // Without a reference, the verse alone: never smaller than with one.
                var alone = Stage(theme, width, height, new FreePage { Text = SampleVerse, ThemeId = theme?.Id });
                Assert.Equal(0, alone.TextLayout!.ReferenceFontSize);
                Assert.True(alone.TextLayout.FontSize >= layout.FontSize);
            }
        });
    }

    /// <summary>The reference, the space and the verse form one block centred down the screen.</summary>
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void The_text_block_is_centred_vertically(int width, int height)
    {
        Sta.Run(() =>
        {
            foreach (var theme in ProjectionThemeService.BuiltIn.Prepend(null))
            {
                foreach (var reference in new[] { SampleReference, string.Empty })
                {
                    var stage = Stage(theme, width, height, new FreePage { Text = SampleVerse, Reference = reference, ThemeId = theme?.Id });
                    var area = stage.WordsArea!.Value;
                    var above = area.Top;
                    var below = height - area.Bottom;
                    Assert.True(Math.Abs(above - below) <= 2, $"{theme?.Id} '{reference}': {above:0.0} above, {below:0.0} below");
                }
            }
        });
    }

    /// <summary>
    /// Drawings are large enough to be seen (a fifth of the short side, a quarter as watermark),
    /// every corner drawing is shown, and none touches the words.
    /// </summary>
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    public void Drawings_are_clearly_visible_and_stay_out_of_the_words(int width, int height)
    {
        Sta.Run(() =>
        {
            foreach (var theme in ProjectionThemeService.BuiltIn.Where(theme => theme.HasMotif))
            {
                var stage = Stage(theme, width, height, new FreePage { Text = SampleVerse, Reference = SampleReference, ThemeId = theme.Id });
                var look = ThemeLook.Resolve(theme);
                var expected = ThemeBackdrop.MotifSize(look.Placement, width, height);
                Assert.Equal(look.Placement == MotifPlacement.Watermark ? 1 : 2, stage.MotifBounds.Count);
                var words = stage.WordsArea!.Value;
                foreach (var bounds in stage.MotifBounds)
                {
                    Assert.True(bounds.Width >= expected - 0.5, $"{theme.Id}: drawing {bounds.Width:0} px, expected {expected:0}");
                    Assert.True(bounds.Width >= Math.Min(width, height) * 0.18, $"{theme.Id}: drawing too small");
                    Assert.False(bounds.IntersectsWith(words), $"{theme.Id}: drawing {bounds} touches the words {words}");
                }

                // The verse keeps a readable size: room for the drawings costs at most a third of it.
                var plain = Stage(theme with { MotifId = null }, width, height, new FreePage { Text = SampleVerse, Reference = SampleReference, ThemeId = theme.Id });
                Assert.Equal(SampleVerse, stage.TextLayout!.Pages.Single());
                Assert.True(stage.TextLayout.FontSize >= plain.TextLayout!.FontSize * 0.66,
                    $"{theme.Id}: verse {stage.TextLayout.FontSize} with drawings, {plain.TextLayout.FontSize} without");
            }
        });
    }

    private static void Layout(FrameworkElement element, int width, int height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    private static RenderTargetBitmap Render(FrameworkElement element, int width, int height)
    {
        element.Width = width;
        element.Height = height;
        Layout(element, width, height);
        Layout(element, width, height);
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        return bitmap;
    }

    private static string Pixels(BitmapSource bitmap, Int32Rect rect)
    {
        var stride = rect.Width * 4;
        var pixels = new byte[stride * rect.Height];
        bitmap.CopyPixels(rect, pixels, stride, 0);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels));
    }

    private static void SavePng(string path, int width, int height, Color color)
    {
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = color.B;
            pixels[i + 1] = color.G;
            pixels[i + 2] = color.R;
            pixels[i + 3] = 255;
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }
}
