using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MessageFlow.App;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.Localization;
using MessageFlow.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// 1.0.13 phase 2, "--gallery &lt;folder&gt;": real projection screens (the ProjectWindow content,
/// theme backdrop included) rendered at 1920x1080 to PNG, so the layout can be judged by eye.
/// With "--hymns 57,180": every section of these Christian Hymnal songs instead.
/// Read-only: the database is opened read-only; themes and the size live in a temporary folder.
/// </summary>
internal static class GalleryCheck
{
    private const double Width = 1920;
    private const double Height = 1080;

    public static int Run(string connectionString, string folder, string? hymns = null)
    {
        var exit = 1;
        Exception? crash = null;
        var thread = new Thread(() =>
        {
            try
            {
                exit = RunOnSta(connectionString, folder, hymns);
            }
            catch (Exception ex)
            {
                crash = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (crash is not null)
        {
            Console.WriteLine($"CRASH: {crash}");
            return 2;
        }

        return exit;
    }

    private static int RunOnSta(string connectionString, string folder, string? hymns)
    {
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(Path.GetTempPath(), $"mf-gallery-{Guid.NewGuid():N}");
        ProjectionSizePreference.SettingsPath = Path.Combine(temp, "projection-size.txt");
        var themes = new ProjectionThemeService(Path.Combine(temp, "themes"), Path.Combine(temp, "projection-theme.json"));
        ProjectionThemeService.UseInstance(themes);

        // The projection colours of App.xaml (black screen, white text) for a tool without the app.
        var application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources["ProjectionBackgroundBrush"] = Brushes.Black;
        application.Resources["ProjectionTextBrush"] = Brushes.White;
        application.Resources["ProjectionTitleBrush"] = Brushes.White;
        application.Resources["ProjectionIndicatorBrush"] = Brushes.White;

        var provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite(connectionString))
            .BuildServiceProvider();
        var viewModel = new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>());
        var window = new ProjectWindow(viewModel) { Left = -20000, Top = -20000, ShowActivated = false, Topmost = false };

        // This machine's screen may be smaller than a projector, and a window is capped at the
        // screen: the window's own content is laid out at exactly 1920x1080 inside a Viewbox,
        // in the same window (its theme colours stay in force), and drawn at that size.
        var outer = (Grid)window.FindName("ProjectionOuter");
        window.Content = null;
        outer.Width = Width;
        outer.Height = Height;
        // The window's own background (black by default) is what shows in the margins.
        outer.SetResourceReference(Panel.BackgroundProperty, "ProjectionBackgroundBrush");
        window.Content = new Viewbox { Child = outer, Stretch = Stretch.Uniform };
        window.Show();

        var pagesField = typeof(ProjectWindow).GetField("projectionPages", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var showNext = typeof(ProjectWindow).GetMethod("ShowNextProjectionPage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var active = typeof(MainViewModel).GetProperty(nameof(MainViewModel.ActiveProjectionContent))!;
        var body = (TextBlock)window.FindName("ParagraphTextBlock");
        var lines = new List<string>();

        void Shoot(string name, ProjectedContentSnapshot snapshot, int page = 0)
        {
            active.SetValue(viewModel, null);
            active.SetValue(viewModel, snapshot);
            // The window queues its own layout at its own size: let that run first, then lay the
            // content out at the projector size.
            Pump();
            window.UpdateProjectionLayout(Width, Height);
            outer.UpdateLayout();
            for (var i = 0; i < page; i++)
            {
                showNext.Invoke(window, null);
                outer.UpdateLayout();
            }

            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen())
            {
                context.DrawRectangle(new VisualBrush(outer) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, Width, Height));
            }

            var bitmap = new RenderTargetBitmap((int)Width, (int)Height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(Path.Combine(folder, name + ".png")))
            {
                encoder.Save(stream);
            }

            var pages = ((List<string>)pagesField.GetValue(window)!).Count;
            var line = $"{name}.png: {snapshot.Title} | {snapshot.Subtitle} | {body.FontSize:0.#} px, page {page + 1}/{pages}, {snapshot.BodyText.Length} characters";
            lines.Add(line);
            Console.WriteLine(line);
        }

        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        var n = 0;
        string Name(string label) => $"{++n:00}-{label}";

        if (hymns is not null)
        {
            Localizer.Instance.SetLanguage("en");
            foreach (var number in hymns.Split(',').Select(int.Parse))
            {
                var sections = new List<ProjectedContentSnapshot>();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = """
                        SELECT s.Title, ss.SectionLabel, ss.Text FROM SongSections ss JOIN Songs s ON s.Id = ss.SongId
                        WHERE s.SourceFilePath = $path ORDER BY ss.SectionOrder
                        """;
                    command.Parameters.AddWithValue("$path", $"christian-hymnal://{number}");
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        sections.Add(new ProjectedContentSnapshot(ProjectionContentType.Song, reader.GetString(0), reader.GetString(1), reader.GetString(2)));
                    }
                }

                for (var i = 0; i < sections.Count; i++)
                {
                    Shoot($"{number}-{i + 1:00}", sections[i]);
                }
            }

            window.Close();
            return 0;
        }

        foreach (var language in new[] { "en", "fr", "sw" })
        {
            var tag = language.ToUpperInvariant();
            Localizer.Instance.SetLanguage(language);
            Shoot(Name($"{tag}-sermon-short"), Paragraph(connection, language, 1, 90, 160));
            Shoot(Name($"{tag}-sermon-long"), Paragraph(connection, language, 1, 1100, 1400));
            Shoot(Name($"{tag}-bible-short"), Verse(connection, language, "John", 11, 35));
            Shoot(Name($"{tag}-bible-long"), Verse(connection, language, "Esther", 8, 9));
            Shoot(Name($"{tag}-song-long"), LongestSongSection(connection, language));
        }

        Localizer.Instance.SetLanguage("en");
        var paged = Paragraph(connection, "en", 1, 2500, 3600, 0);
        Shoot(Name("EN-sermon-very-long-page1"), paged);
        Shoot(Name("EN-sermon-very-long-page2"), paged, 1);
        Shoot(Name("EN-frank-paragraph"), Paragraph(connection, "en", 3, 500, 700));
        Shoot(Name("FR-frank-paragraph"), Paragraph(connection, "fr", 3, 500, 700));

        var sizeItem = Paragraph(connection, "en", 1, 110, 150);
        foreach (var option in viewModel.ProjectionFontSizes.ToList())
        {
            viewModel.SelectedProjectionFontSize = option;
            Pump();
            Shoot(Name($"EN-size-{option.Key}"), sizeItem);
        }

        viewModel.SelectedProjectionFontSize = viewModel.ProjectionFontSizes.First(option => option.Key == "M");
        var verse = Verse(connection, "en", "John", 3, 16);
        var song = LongestSongSection(connection, "fr");
        foreach (var themeId in new[] { "solid-white", "gradient-parchment", "motif-dove" })
        {
            themes.SaveSettings(new ProjectionThemeSettings { ApplyToLibrary = true, LibraryThemeId = themeId });
            Pump();
            Shoot(Name($"theme-{themeId}-sermon"), sizeItem);
            Shoot(Name($"theme-{themeId}-bible"), verse);
            if (themeId == "motif-dove")
            {
                Shoot(Name($"theme-{themeId}-song"), song);
            }
        }

        themes.SaveSettings(new ProjectionThemeSettings());
        File.WriteAllLines(Path.Combine(folder, "index.txt"), lines);
        window.Close();
        return 0;
    }

    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static ProjectedContentSnapshot Paragraph(SqliteConnection connection, string language, int authorId, int minLength, int maxLength, int offset = 40)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Title, p.ParagraphNumber, p.Text FROM SermonParagraphs p JOIN Sermons s ON s.Id = p.SermonId
            WHERE s.Language = $language AND s.AuthorId = $author AND COALESCE(s.ContentType, '') <> 'NeedsReview'
              AND length(p.Text) BETWEEN $min AND $max AND p.ParagraphNumber > 3
            ORDER BY s.Id, p.ParagraphNumber LIMIT 1 OFFSET $offset
            """;
        command.Parameters.AddWithValue("$language", language);
        command.Parameters.AddWithValue("$author", authorId);
        command.Parameters.AddWithValue("$min", minLength);
        command.Parameters.AddWithValue("$max", maxLength);
        command.Parameters.AddWithValue("$offset", offset);
        using var reader = command.ExecuteReader();
        reader.Read();
        return new ProjectedContentSnapshot(ProjectionContentType.Sermon, reader.GetString(0), Localizer.Instance.Format("Sermon_ParagraphLabel", reader.GetInt32(1)), reader.GetString(2));
    }

    private static ProjectedContentSnapshot Verse(SqliteConnection connection, string language, string book, int chapter, int verse)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.Abbreviation, v.Text FROM BibleVerses v JOIN BibleBooks b ON b.Id = v.BookId JOIN BibleTranslations t ON t.Id = v.TranslationId
            WHERE t.Id = $translation AND b.Name = $book AND v.Chapter = $chapter AND v.Verse = $verse LIMIT 1
            """;
        command.Parameters.AddWithValue("$translation", language switch { "fr" => 2, "sw" => 3, _ => 1 });
        command.Parameters.AddWithValue("$book", book);
        command.Parameters.AddWithValue("$chapter", chapter);
        command.Parameters.AddWithValue("$verse", verse);
        using var reader = command.ExecuteReader();
        reader.Read();
        var reference = $"{LocalizedBibleBookNames.Reference(book, chapter, verse, language)} ({reader.GetString(0)})";
        return new ProjectedContentSnapshot(ProjectionContentType.Bible, reference, string.Empty, reader.GetString(1));
    }

    private static ProjectedContentSnapshot LongestSongSection(SqliteConnection connection, string language)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Title, ss.SectionLabel, ss.Text FROM SongSections ss JOIN Songs s ON s.Id = ss.SongId
            WHERE s.Language = $language AND s.IsActive = 1 ORDER BY length(ss.Text) DESC LIMIT 1
            """;
        command.Parameters.AddWithValue("$language", language);
        using var reader = command.ExecuteReader();
        reader.Read();
        return new ProjectedContentSnapshot(ProjectionContentType.Song, reader.GetString(0), reader.GetString(1), reader.GetString(2));
    }
}
