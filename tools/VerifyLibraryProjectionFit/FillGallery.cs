using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MessageFlow.App;
using MessageFlow.App.ChurchSongs;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Core.Localization;
using MessageFlow.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// 1.0.13 fill fix, "--fill &lt;folder&gt;": songs must fill the projection screen and nothing may be
/// cut at the bottom. Draws the real projection content at 1920x1080, 1366x768, 1280x1024 (4:3) and
/// 1280x720 (1920x1080 at 150 %), plus paragraph 118 of 63-0317E in a real windowed projection
/// (title bar and borders), and the church-song editor preview. Every screen is measured:
/// CUT when the text is taller or wider than its area, SMALL when a song touches neither the
/// width nor the height of its area and is below the one-sixth cap. Read-only database.
/// </summary>
internal static class FillGallery
{
    private static readonly (double Width, double Height, string Tag)[] Screens =
        [(1920, 1080, "1920x1080"), (1366, 768, "1366x768"), (1280, 1024, "1280x1024"), (1280, 720, "1920x1080-150pc")];

    public static int Run(string connectionString, string folder)
    {
        var exit = 1;
        Exception? crash = null;
        var thread = new Thread(() =>
        {
            try
            {
                exit = RunOnSta(connectionString, folder);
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

    private static int RunOnSta(string connectionString, string folder)
    {
        Directory.CreateDirectory(folder);
        var temp = Path.Combine(Path.GetTempPath(), $"mf-fill-{Guid.NewGuid():N}");
        ProjectionSizePreference.SettingsPath = Path.Combine(temp, "projection-size.txt");
        ProjectionThemeService.UseInstance(new ProjectionThemeService(Path.Combine(temp, "themes"), Path.Combine(temp, "projection-theme.json")));
        var application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources["ProjectionBackgroundBrush"] = Brushes.Black;
        application.Resources["ProjectionTextBrush"] = Brushes.White;
        application.Resources["ProjectionTitleBrush"] = Brushes.White;
        application.Resources["ProjectionIndicatorBrush"] = Brushes.White;
        Localizer.Instance.SetLanguage("en");

        var provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite(connectionString))
            .BuildServiceProvider();
        var viewModel = new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>());
        var active = typeof(MainViewModel).GetProperty(nameof(MainViewModel.ActiveProjectionContent))!;
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        var songs = new List<(string Label, ProjectedContentSnapshot Snapshot)>();
        var hymn25 = Hymn(connection, 25);
        songs.Add(("hymn25-verse1", hymn25[0]));
        songs.Add(("hymn25-chorus", hymn25[1]));
        songs.Add(("hymn-long-verse", LongestHymnSection(connection)));
        songs.Add(("song-FR", TypicalSong(connection, "fr")));
        songs.Add(("song-SW", TypicalSong(connection, "sw")));
        songs.Add(("church-song", ChurchSong()));
        var paragraphs = new[] { "63-0317E", "FRN63-0317E", "SWA63-0317E" }.Select(code => Paragraph(connection, code, 118)).ToList();

        var lines = new List<string>();
        var problems = 0;
        void Note(string line, bool bad)
        {
            problems += bad ? 1 : 0;
            lines.Add(line);
            Console.WriteLine(line);
        }

        // 1. Full screen, every size: the window's content laid out at the projector size in a Viewbox.
        var window = new ProjectWindow(viewModel) { Left = -20000, Top = -20000, ShowActivated = false, Topmost = false };
        var outer = (Grid)window.FindName("ProjectionOuter");
        window.Content = null;
        outer.SetResourceReference(Panel.BackgroundProperty, "ProjectionBackgroundBrush");
        window.Content = new Viewbox { Child = outer, Stretch = Stretch.Uniform };
        window.Show();
        var body = (TextBlock)window.FindName("ParagraphTextBlock");
        var stage = (Grid)window.FindName("ParagraphStage");
        foreach (var (width, height, tag) in Screens)
        {
            outer.Width = width;
            outer.Height = height;
            foreach (var (label, snapshot) in songs.Concat(paragraphs.Take(1).Select(p => ("sermon-63-0317E-118", p))))
            {
                active.SetValue(viewModel, null);
                active.SetValue(viewModel, snapshot);
                Pump();
                window.UpdateProjectionLayout(width, height);
                outer.UpdateLayout();
                var name = $"{tag}-{label}";
                Save(outer, width, height, Path.Combine(folder, name + ".png"));
                var (verdict, bad) = Judge(body, stage, snapshot.ContentType == ProjectionContentType.Song, height);
                Note($"{name}.png: {body.FontSize:0.#} px, {verdict}", bad);
            }
        }

        window.Close();

        // 2. Windowed projection with a title bar and borders: before (window size) and after (client area).
        foreach (var (snapshot, code) in paragraphs.Zip(["EN", "FR", "SW"]))
        {
            var framed = new ProjectWindow(viewModel) { Left = 40, Top = 40, Width = 1100, Height = 720, ShowActivated = false, Topmost = false };
            ProjectionDisplayService.PrepareWindowedPreviewWindow(framed, ProjectionDisplayService.GetDisplayTargets()[0]);
            framed.Width = 1100;
            framed.Height = 720;
            framed.Left = 40;
            framed.Top = 40;
            framed.Show();
            Localizer.Instance.SetLanguage(code.ToLowerInvariant());
            active.SetValue(viewModel, null);
            active.SetValue(viewModel, snapshot);
            Pump();
            var framedOuter = (Grid)framed.FindName("ProjectionOuter");
            framedOuter.SetResourceReference(Panel.BackgroundProperty, "ProjectionBackgroundBrush");
            var framedBody = (TextBlock)framed.FindName("ParagraphTextBlock");
            var framedStage = (Grid)framed.FindName("ParagraphStage");

            framed.UpdateProjectionLayout(framed.ActualWidth, framed.ActualHeight);
            framed.UpdateLayout();
            var (before, _) = Judge(framedBody, framedStage, false, framedOuter.ActualHeight);
            Note($"windowed-{code}-63-0317E-118 BEFORE the fix (window {framed.ActualWidth:0}x{framed.ActualHeight:0}, client {framedOuter.ActualWidth:0}x{framedOuter.ActualHeight:0}): {before}", false);

            typeof(ProjectWindow).GetMethod("UpdateProjectionLayout", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, Type.EmptyTypes)!.Invoke(framed, null);
            framed.UpdateLayout();
            var name = $"windowed-{code}-63-0317E-118";
            Save(framedOuter, framedOuter.ActualWidth, framedOuter.ActualHeight, Path.Combine(folder, name + ".png"));
            var (after, bad) = Judge(framedBody, framedStage, false, framedOuter.ActualHeight);
            Note($"{name}.png: {framedBody.FontSize:0.#} px, {after}", bad);
            framed.Close();
        }

        // 3. The church-song editor preview, laid out by the same engine.
        var previewHost = new Window { Left = -20000, Top = -20000, ShowActivated = false, Width = 400, Height = 300, WindowStyle = WindowStyle.None };
        var preview = new SongSlideStage { Width = 1920, Height = 1080 };
        previewHost.Content = new Viewbox { Child = preview };
        previewHost.Show();
        var church = songs.Single(song => song.Label == "church-song").Snapshot;
        preview.Show(church.Title, church.BodyText, ChurchSlideStyle.Default);
        preview.UpdateLayout();
        Save(preview, 1920, 1080, Path.Combine(folder, "editor-preview-church-song.png"));
        var previewWords = (TextBlock)((Grid)preview.Children[1]).Children[1];
        var (previewVerdict, previewBad) = Judge(previewWords, previewWords, true, 1080, wholeStage: (Grid)preview.Children[1]);
        Note($"editor-preview-church-song.png: {previewWords.FontSize:0.#} px, {previewVerdict}", previewBad);
        previewHost.Close();

        Note(problems == 0 ? "RESULT: nothing cut, every song fills the screen" : $"RESULT: {problems} problem(s)", false);
        File.WriteAllLines(Path.Combine(folder, "index.txt"), lines);
        return problems == 0 ? 0 : 1;
    }

    /// <summary>
    /// Measures the text as it is drawn (same font, size, line height and width) against the area it
    /// is drawn in. A song also has to fill: touch 90 % of the width or of the height, or be at the cap.
    /// </summary>
    private static (string Verdict, bool Bad) Judge(TextBlock text, FrameworkElement area, bool song, double screenHeight, Grid? wholeStage = null)
    {
        var areaWidth = area.ActualWidth;
        var areaHeight = wholeStage is null ? area.ActualHeight : wholeStage.RowDefinitions[1].ActualHeight;
        // A song line broken in two although it is not wider than the screen at the readable minimum.
        var brokenLines = song && Height(text, areaWidth) > Height(text, double.PositiveInfinity) + 1;
        var probe = new TextBlock
        {
            Text = text.Text,
            FontFamily = text.FontFamily,
            FontSize = text.FontSize,
            FontWeight = text.FontWeight,
            FontStyle = text.FontStyle,
            LineHeight = text.LineHeight,
            TextAlignment = text.TextAlignment,
            TextWrapping = TextWrapping.Wrap
        };
        probe.Measure(new Size(areaWidth, double.PositiveInfinity));
        var used = probe.DesiredSize;
        var widest = ProjectionAutoFitEngine.WidestWordWidth(text.Text, text.FontWeight, text.FontSize);
        var cut = used.Height > areaHeight + 0.5 || used.Width > areaWidth + 0.5 || widest > areaWidth + 0.5;
        var widthShare = used.Width / areaWidth;
        var heightShare = used.Height / areaHeight;
        var atCap = text.FontSize >= Math.Floor(ProjectionSizeRule.SongCapFontSize(screenHeight) / 0.5) * 0.5 - 0.01;
        var small = song && !cut && widthShare < 0.9 && heightShare < 0.9 && !atCap;
        // Wrapping is right only when keeping the lines whole would make the slide a quarter smaller.
        var whole = ProjectionAutoFitEngine.LargestSizeKeepingLines(text.Text, areaWidth, areaHeight, 1, text.FontSize, text.FontWeight);
        // (or the whole lines would be below the readable minimum).
        var minimum = Math.Floor(ProjectionSizeRule.MinimumFontSize(screenHeight) / 0.5) * 0.5;
        var needlessBreak = brokenLines && whole >= minimum && whole * ProjectionAutoFitEngine.SongWrapGain > text.FontSize + 0.5;
        var verdict = $"text {used.Width:0}x{used.Height:0} in {areaWidth:0}x{areaHeight:0} (width {widthShare:P0}, height {heightShare:P0}{(atCap ? ", at the 1/6 cap" : string.Empty)}) "
                      + (cut ? $"CUT by {Math.Max(used.Height - areaHeight, used.Width - areaWidth):0} px" : small ? "SMALL" : needlessBreak ? "LINE BROKEN" : brokenLines ? $"OK (a long line wraps; whole lines only at {whole:0.#} px)" : "OK");
        return (verdict, cut || small || needlessBreak);
    }

    /// <summary>Height of the text wrapped at <paramref name="width"/> (infinite: each source line on one line).</summary>
    private static double Height(TextBlock text, double width)
    {
        var probe = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = text.FontSize, FontWeight = text.FontWeight, FontStyle = text.FontStyle, LineHeight = text.LineHeight, TextWrapping = TextWrapping.Wrap };
        probe.Measure(new Size(width, double.PositiveInfinity));
        return probe.DesiredSize.Height;
    }

    private static double LongestLineAt(TextBlock text, double size)
    {
        var probe = new TextBlock { Text = text.Text, FontFamily = text.FontFamily, FontSize = size, FontWeight = text.FontWeight, FontStyle = text.FontStyle, TextWrapping = TextWrapping.NoWrap };
        probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return probe.DesiredSize.Width;
    }

    private static void Save(FrameworkElement element, double width, double height, string path)
    {
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, width, height));
        }

        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static List<ProjectedContentSnapshot> Hymn(SqliteConnection connection, int number)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Title, ss.SectionLabel, ss.Text FROM SongSections ss JOIN Songs s ON s.Id = ss.SongId
            WHERE s.SourceFilePath = $path ORDER BY ss.SectionOrder
            """;
        command.Parameters.AddWithValue("$path", $"christian-hymnal://{number}");
        return Read(command);
    }

    private static ProjectedContentSnapshot LongestHymnSection(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Title, ss.SectionLabel, ss.Text FROM SongSections ss JOIN Songs s ON s.Id = ss.SongId
            WHERE s.SourceFilePath LIKE 'christian-hymnal://%' ORDER BY length(ss.Text) DESC LIMIT 1
            """;
        return Read(command)[0];
    }

    /// <summary>An ordinary section of four to eight lines.</summary>
    private static ProjectedContentSnapshot TypicalSong(SqliteConnection connection, string language)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Title, ss.SectionLabel, ss.Text FROM SongSections ss JOIN Songs s ON s.Id = ss.SongId
            WHERE s.Language = $language AND s.IsActive = 1 AND length(ss.Text) BETWEEN 140 AND 240
              AND s.SourceFilePath NOT LIKE 'christian-hymnal://%'
            ORDER BY s.Id, ss.SectionOrder LIMIT 1 OFFSET 20
            """;
        command.Parameters.AddWithValue("$language", language);
        return Read(command)[0];
    }

    private static List<ProjectedContentSnapshot> Read(SqliteCommand command)
    {
        var list = new List<ProjectedContentSnapshot>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new ProjectedContentSnapshot(ProjectionContentType.Song, reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        return list;
    }

    /// <summary>A church song as the editor makes it (test words, not from the library).</summary>
    private static ProjectedContentSnapshot ChurchSong() =>
        new(ProjectionContentType.Song, "Chant témoin de l'église", "Couplet 1",
            "Ô Seigneur, « garde » ces paroles\nDans nos cœurs chaque jour\nBwana asifiwe\nGloire à Toi pour toujours")
        {
            Style = ChurchSlideStyle.Default
        };

    private static ProjectedContentSnapshot Paragraph(SqliteConnection connection, string code, int number)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT s.Title, s.Language, p.Text FROM SermonParagraphs p JOIN Sermons s ON s.Id = p.SermonId
            WHERE s.SermonCode = $code AND p.ParagraphNumber = $number LIMIT 1
            """;
        command.Parameters.AddWithValue("$code", code);
        command.Parameters.AddWithValue("$number", number);
        using var reader = command.ExecuteReader();
        reader.Read();
        Localizer.Instance.SetLanguage(reader.GetString(1));
        var label = Localizer.Instance.Format("Sermon_ParagraphLabel", number);
        Localizer.Instance.SetLanguage("en");
        return new ProjectedContentSnapshot(ProjectionContentType.Sermon, reader.GetString(0), label, reader.GetString(2));
    }
}
