using System.IO;
using System.Reflection;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.Sermons;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MessageFlow.Tests;

/// <summary>
/// A missing sermon paragraph, verse or song must never put anything on the projection screen:
/// the screen keeps what it showed and the operator is told why in the status bar.
/// </summary>
public sealed class MissingContentProjectionTests : IDisposable
{
    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"mf-tests-{Guid.NewGuid():N}.db");
    private readonly ServiceProvider provider;

    public MissingContentProjectionTests()
    {
        provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite($"Data Source={databasePath};Pooling=False"))
            .BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        provider.Dispose();
        File.Delete(databasePath);
    }

    private MainViewModel CreateViewModel() => new(provider.GetRequiredService<IServiceScopeFactory>());

    private static ProjectedContentSnapshot LiveVerse() =>
        new(ProjectionContentType.Bible, "John 3:16", string.Empty, "For God so loved the world.");

    private static void SetLive(MainViewModel viewModel, ProjectedContentSnapshot snapshot) =>
        typeof(MainViewModel).GetProperty(nameof(MainViewModel.ActiveProjectionContent))!.SetValue(viewModel, snapshot);

    [Fact]
    public void A_missing_sermon_paragraph_is_not_projected_and_the_previous_selection_is_not_projected_instead()
    {
        Sta.Run(async () =>
        {
            var viewModel = CreateViewModel();
            var live = LiveVerse();
            SetLive(viewModel, live);

            // A favorite or history entry whose paragraph is no longer in the library.
            var saved = new SavedParagraphViewModel(1, 987654, "Removed Sermon", "00-0000", 1965, 12, "Preview", DateTime.UtcNow, "Favorite");

            await viewModel.ProjectSavedParagraphAsync(saved);

            Assert.Same(live, viewModel.ActiveProjectionContent);
            Assert.Contains("Nothing was projected", viewModel.StatusText, StringComparison.Ordinal);
        });
    }

    /// <summary>1.0.13 final audit: "Project" in Favorites and History did nothing while a sermon was open.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_saved_paragraph_is_projected_while_a_sermon_is_open(bool sameSermon)
    {
        Sta.Run(async () =>
        {
            Sermon open;
            SermonParagraph wanted;
            await using (var scope = provider.CreateAsyncScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
                var author = new Author { FullName = "Test", DisplayName = "Test" };
                Sermon Make(string code) => new()
                {
                    Title = code, SermonCode = code, Year = 1965, SourceFilePath = code, Author = author,
                    Paragraphs = [new() { ParagraphNumber = 1, Text = code + " one" }, new() { ParagraphNumber = 2, Text = code + " two" }]
                };
                open = Make("65-0001");
                var other = Make("65-0002");
                database.AddRange(open, other);
                await database.SaveChangesAsync();
                wanted = (sameSermon ? open : other).Paragraphs.Single(paragraph => paragraph.ParagraphNumber == 2);
            }

            var viewModel = CreateViewModel();
            await (Task)typeof(MainViewModel)
                .GetMethod("OpenSermonAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(viewModel, [new SermonResultViewModel(open.Id, open.Title, open.SermonCode, open.Year, 2)])!;
            Assert.True(viewModel.IsSermonReadingMode, viewModel.StatusText);

            await viewModel.ProjectSavedParagraphAsync(
                new SavedParagraphViewModel(1, wanted.Id, "Saved", "65-0000", 1965, 2, "Preview", DateTime.UtcNow, "Favorite"));

            Assert.Equal(wanted.Id, viewModel.SelectedParagraph?.ParagraphId);
            Assert.Equal(wanted.Text, viewModel.ActiveProjectionContent?.BodyText);
            Assert.Equal(sameSermon, viewModel.IsSermonReadingMode);
        });
    }

    [Fact]
    public void A_missing_bible_verse_text_is_not_projected()
    {
        Sta.Run(async () =>
        {
            var viewModel = CreateViewModel();
            var live = LiveVerse();
            SetLive(viewModel, live);

            var favorite = new BibleFavoriteVerseViewModel(
                1, 31102, 1, "King James Version", "KJV", 66, "Revelation", 66, 22, 21, string.Empty, DateTime.UtcNow);

            await viewModel.ProjectBibleFavoriteAsync(favorite);

            Assert.Same(live, viewModel.ActiveProjectionContent);
            Assert.Contains("Nothing was projected", viewModel.StatusText, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void A_missing_song_section_is_not_projected()
    {
        Sta.Run(async () =>
        {
            var viewModel = CreateViewModel();
            var live = LiveVerse();
            SetLive(viewModel, live);

            // A song that is not in the library has no sections to project.
            viewModel.SelectedSong = new SongResultViewModel(new SongSearchResult(
                424242, null, "Missing Song", "Songs", "missing.pptx", "missing.pptx", string.Empty, "Slide 1", string.Empty));
            await Task.Delay(200);
            await InvokeProjectSongAsync(viewModel);

            Assert.Same(live, viewModel.ActiveProjectionContent);

            // A section whose stored text is empty is refused the same way.
            viewModel.SelectedSongSection = new SongSectionViewModel(1, 424242, 1, "Verse", "Slide 1", string.Empty);
            await InvokeProjectSongAsync(viewModel);

            Assert.Same(live, viewModel.ActiveProjectionContent);
            Assert.Contains("Nothing was projected", viewModel.StatusText, StringComparison.Ordinal);
        });
    }

    private static Task InvokeProjectSongAsync(MainViewModel viewModel) =>
        (Task)typeof(MainViewModel)
            .GetMethod("ProjectCurrentSongSelectionAsync", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, null)!;

    [Fact]
    public void A_minus_waits_for_the_next_slide_and_only_that_one()
    {
        Sta.Run(() =>
        {
            var viewModel = CreateViewModel();
            var first = new ProjectedContentSnapshot(ProjectionContentType.Song, "144. O HAPPY DAY", "Slide 1", "144. O HAPPY DAY") { ItemId = 1 };
            SetLive(viewModel, first);
            viewModel.DecreaseProjectionTextSizeCommand.Execute(null);
            viewModel.DecreaseProjectionTextSizeCommand.Execute(null);

            // Nothing moves on the projector.
            Assert.Equal(1.0, viewModel.ProjectionFontScaleMultiplier);
            Assert.Equal(0.9, viewModel.NextProjectionFontScaleMultiplier, 3);

            SetLive(viewModel, new ProjectedContentSnapshot(ProjectionContentType.Song, "144. O HAPPY DAY", "Slide 2", "O happy day that fixed my choice") { ItemId = 2 });
            Assert.Equal(0.9, viewModel.ProjectionFontScaleMultiplier, 3);
            Assert.True(viewModel.IsProjectionFontAuto);

            SetLive(viewModel, first);
            Assert.Equal(1.0, viewModel.ProjectionFontScaleMultiplier);
        });
    }

    [Fact]
    public void Projecting_the_same_slide_again_applies_the_size_asked_for()
    {
        Sta.Run(() =>
        {
            var viewModel = CreateViewModel();
            SetLive(viewModel, LiveVerse());
            viewModel.IncreaseProjectionTextSizeCommand.Execute(null);
            var changes = 0;
            viewModel.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(MainViewModel.ActiveProjectionContent) ? 1 : 0;

            SetLive(viewModel, LiveVerse());

            Assert.Equal(1, changes);
            Assert.Equal(1.05, viewModel.ProjectionFontScaleMultiplier, 3);
        });
    }

    [Fact]
    public void The_next_page_of_the_same_text_takes_the_size_asked_for()
    {
        Sta.Run(() =>
        {
            var viewModel = CreateViewModel();
            SetLive(viewModel, LiveVerse());
            Assert.False(viewModel.TakeTextSizeForNextPage());
            viewModel.IncreaseProjectionTextSizeCommand.Execute(null);
            Assert.True(viewModel.TakeTextSizeForNextPage());
            Assert.Equal(1.05, viewModel.ProjectionFontScaleMultiplier, 3);

            // The pages after it keep that size.
            Assert.False(viewModel.TakeTextSizeForNextPage());
            Assert.Equal(1.05, viewModel.ProjectionFontScaleMultiplier, 3);
        });
    }

    [Fact]
    public void Back_is_not_grey_in_an_open_sermon_after_a_visit_to_the_bible()
    {
        Sta.Run(() =>
        {
            var viewModel = CreateViewModel();
            void Set(string property, bool value) => typeof(MainViewModel).GetProperty(property)!.SetValue(viewModel, value);
            var shownEnabled = false;
            viewModel.BackToSermonSearchResultsCommand.CanExecuteChanged += (_, _) =>
                shownEnabled = viewModel.BackToSermonSearchResultsCommand.CanExecute(null);

            Set(nameof(MainViewModel.IsSermonReadingMode), true);
            Assert.True(shownEnabled);
            foreach (var other in new[] { nameof(MainViewModel.IsBibleMode), nameof(MainViewModel.IsSongsMode) })
            {
                Set(other, true);
                Assert.False(shownEnabled);
                Set(other, false);
                Assert.True(viewModel.IsSermonReadingMode);
                Assert.True(shownEnabled);
            }
        });
    }
}
