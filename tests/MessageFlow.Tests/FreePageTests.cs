using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MessageFlow.App.FreePages;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MessageFlow.Tests;

/// <summary>1.0.12 free page: exact text, nothing cut, saved pages, media copies, black and logo screens.</summary>
public sealed class FreePageTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"mf-freepage-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static readonly FontFamily Font = new("Segoe UI");

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1280, 720)]
    public void Short_text_is_kept_exactly_on_one_page(double width, double height)
    {
        Sta.Run(() =>
        {
            const string text = "  Bienvenue à tous !\n\n   Culte  du dimanche — 10 h 00\nMungu awabariki   ";
            var layout = FreeTextFitter.Fit(text, width, height, Font, FontWeights.Bold, TextAlignment.Center);

            Assert.Single(layout.Pages);
            Assert.Equal(text, layout.Pages[0]);
            Assert.InRange(layout.FontSize, ProjectionSizeRule.MinimumFontSize(height), ProjectionSizeRule.CapFontSize(height));
            Assert.True(FreeTextFitter.Fits(layout.Pages[0], layout.AvailableWidth, layout.AvailableHeight, Font, FontWeights.Bold, TextAlignment.Center, layout.FontSize));
        });
    }

    [Fact]
    public void Windows_line_endings_are_read_as_line_breaks_only()
    {
        Sta.Run(() =>
        {
            var layout = FreeTextFitter.Fit("Ligne 1\r\nLigne 2\rLigne 3", 1280, 720, Font, FontWeights.Normal, TextAlignment.Left);
            Assert.Equal("Ligne 1\nLigne 2\nLigne 3", layout.Pages[0]);
        });
    }

    [Fact]
    public void Long_text_is_split_into_pages_that_join_back_to_the_exact_text_and_each_fits()
    {
        Sta.Run(() =>
        {
            var lines = Enumerable.Range(1, 60)
                .Select(i => $"Line {i}: the quick brown fox jumps over the lazy dog, again and again.");
            var text = string.Join("\n", lines) + "\n\nOne single very long closing line " + string.Concat(Enumerable.Repeat("with many words ", 120));
            var layout = FreeTextFitter.Fit(text, 1280, 720, Font, FontWeights.Bold, TextAlignment.Center);

            Assert.True(layout.Pages.Count > 1);
            Assert.Equal(text, string.Concat(layout.Pages));
            Assert.True(layout.FontSize >= ProjectionSizeRule.MinimumFontSize(720));
            foreach (var page in layout.Pages)
            {
                Assert.True(FreeTextFitter.Fits(page.TrimEnd('\n'), layout.AvailableWidth, layout.AvailableHeight, Font, FontWeights.Bold, TextAlignment.Center, layout.FontSize));
            }
        });
    }

    [Fact]
    public void A_long_free_text_is_cut_after_a_sentence()
    {
        Sta.Run(() =>
        {
            var text = string.Concat(Enumerable.Repeat("Le Seigneur est mon berger : je ne manquerai de rien.  Il me fait reposer ! ", 25));
            var layout = FreeTextFitter.Fit(text, 1366, 768, Font, FontWeights.Bold, TextAlignment.Center);

            Assert.True(layout.Pages.Count > 1);
            Assert.Equal(text, string.Concat(layout.Pages));
            Assert.All(layout.Pages, page => Assert.Contains(page.TrimEnd()[^1], ".!"));
        });
    }

    [Fact]
    public void A_smaller_size_choice_never_grows_the_text()
    {
        Sta.Run(() =>
        {
            var full = FreeTextFitter.Fit("Annonce", 1920, 1080, Font, FontWeights.Bold, TextAlignment.Center, 1.0);
            var smaller = FreeTextFitter.Fit("Annonce", 1920, 1080, Font, FontWeights.Bold, TextAlignment.Center, 0.55);
            Assert.True(smaller.FontSize < full.FontSize);
        });
    }

    [Fact]
    public void Pages_are_saved_and_read_back_with_their_media_copy()
    {
        var store = new FreePageStore(root);
        var source = Path.Combine(root, "source.mp4");
        Directory.CreateDirectory(root);
        File.WriteAllBytes(source, [1, 2, 3, 4]);

        var mediaName = store.ImportMediaFile(source);
        var video = new FreePage { Name = "Video", Kind = FreePageKind.Video, MediaFileName = mediaName, VideoLoop = true, VideoVolume = 0.4 };
        var text = new FreePage { Name = "Annonce", Text = "  Ligne 1\n\nLigne 3 ", Reference = "Jean 1:5", Alignment = TextAlignment.Left, SizeFactor = 0.7, IsBold = false };
        store.SaveAll([video, text]);

        var loaded = new FreePageStore(root).Load();
        Assert.Equal(2, loaded.Count);
        Assert.Contains(loaded, page => page.SameContent(text));
        Assert.Contains(loaded, page => page.SameContent(video));
        Assert.True(File.Exists(store.MediaPath(video)));
        Assert.NotEqual(Path.GetFullPath(source), Path.GetFullPath(store.MediaPath(video)!));

        store.DeleteUnusedMedia([]);
        Assert.False(File.Exists(store.MediaPath(video)));
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void Clipboard_pictures_are_saved_as_png()
    {
        Sta.Run(() =>
        {
            var store = new FreePageStore(root);
            var bitmap = BitmapSource.Create(4, 3, 96, 96, PixelFormats.Bgra32, null, new byte[4 * 3 * 4], 4 * 4);
            var name = store.ImportBitmap(bitmap);
            var path = Path.Combine(store.MediaDirectory, name);

            Assert.EndsWith(".png", name);
            var loaded = FreePageStage.LoadImage(path);
            Assert.NotNull(loaded);
            Assert.Equal(4, loaded!.PixelWidth);
        });
    }

    [Theory]
    [InlineData("photo.JPG", true, false)]
    [InlineData("slide.png", true, false)]
    [InlineData("clip.mp4", false, true)]
    [InlineData("clip.MOV", false, true)]
    [InlineData("notes.docx", false, false)]
    [InlineData("sermon.pdf", false, false)]
    public void File_kinds_are_recognised(string file, bool image, bool video)
    {
        Assert.Equal(image, FreePageStore.IsImageFile(file));
        Assert.Equal(video, FreePageStore.IsVideoFile(file));
    }

    [Theory]
    [InlineData(FreePageKind.Video, "picture.png", null)]
    [InlineData(FreePageKind.Image, "clip.mp4", null)]
    [InlineData(FreePageKind.Text, "picture.png", null)]
    [InlineData(FreePageKind.Image, "picture.png", "picture.png")]
    [InlineData(FreePageKind.Video, "clip.easy.mp4", "clip.easy.mp4")]
    [InlineData(FreePageKind.Video, null, null)]
    public void A_page_only_shows_a_file_of_its_own_kind(FreePageKind kind, string? file, string? expected)
    {
        Assert.Equal(expected, FreePage.MediaFor(kind, file));
    }

    [Fact]
    public void A_damaged_picture_gives_null_instead_of_crashing()
    {
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "broken.png");
        File.WriteAllText(path, "not a picture");
        Sta.Run(() => Assert.Null(FreePageStage.LoadImage(path)));
    }

    [Fact]
    public void Black_and_logo_screens_toggle_and_escape_returns_to_the_content()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"mf-tests-{Guid.NewGuid():N}.db");
        using var provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite($"Data Source={databasePath};Pooling=False"))
            .BuildServiceProvider();
        try
        {
            Sta.Run(() =>
            {
                var viewModel = new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>());
                var projectRequests = 0;
                viewModel.ProjectRequested += () => projectRequests++;

                Assert.Equal(ProjectorOverlay.None, viewModel.ProjectorOverlayState);
                Assert.False(viewModel.ReturnFromProjectorOverlay());

                viewModel.ToggleBlackScreen();
                Assert.True(viewModel.IsBlackScreen);
                viewModel.ToggleBlackScreen();
                Assert.Equal(ProjectorOverlay.None, viewModel.ProjectorOverlayState);

                viewModel.ToggleLogoScreen();
                Assert.True(viewModel.IsLogoScreen);
                viewModel.ToggleBlackScreen();
                Assert.True(viewModel.IsBlackScreen);
                Assert.True(viewModel.ReturnFromProjectorOverlay());
                Assert.Equal(ProjectorOverlay.None, viewModel.ProjectorOverlayState);
                Assert.True(projectRequests >= 3);
            });
        }
        finally
        {
            File.Delete(databasePath);
        }
    }

    [Fact]
    public void Nothing_is_projected_before_Project_and_the_projected_page_is_the_draft()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"mf-tests-{Guid.NewGuid():N}.db");
        using var provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite($"Data Source={databasePath};Pooling=False"))
            .BuildServiceProvider();
        try
        {
            Sta.Run(() =>
            {
                var viewModel = new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>());
                const string text = "Réunion de prière\n\n  mercredi 18 h ";
                viewModel.FreePageText = text;
                viewModel.FreePageName = "Prière";

                Assert.Null(viewModel.LiveFreePage);
                Assert.Null(viewModel.ActiveProjectionContent);

                viewModel.ToggleBlackScreen();
                viewModel.ProjectFreePageCommand.Execute(null);
                Assert.NotNull(viewModel.LiveFreePage);
                Assert.Equal(text, viewModel.LiveFreePage!.Text);
                Assert.True(viewModel.IsDraftLive);
                Assert.Equal(ProjectorOverlay.None, viewModel.ProjectorOverlayState);

                viewModel.FreePageText = text + "!";
                Assert.False(viewModel.IsDraftLive);
                Assert.Equal(text, viewModel.LiveFreePage.Text);
            });
        }
        finally
        {
            File.Delete(databasePath);
        }
    }
}
