using System.Windows.Media;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MessageFlow.App;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// 1.0.14 stabilization, "--real-app": the library in the real projection window WITH the styles of
/// App.xaml. The checks before it had no App.xaml, so they could not see that its TextBlock style
/// drew the letters wider than the engine measured them; and they read DesiredSize, which WPF caps
/// at the room available, so a line too many was never reported.
/// Checked for every page at every screen: the text really drawn (measured with no height limit)
/// is inside its area; the title too; a Bible verse or a song section is on ONE page; the pages
/// hold the stored words. Options: --stride N (sermon paragraphs: one in N), --verse-stride N,
/// --shard I/N (several processes side by side). Read-only.
/// </summary>
internal static class RealAppCheck
{
    // The last one is the client area of the maximised window on a 1920x1080 laptop at 150 %.
    private static readonly (double Width, double Height)[] Screens = [(1920, 1080), (1366, 768), (1024, 768), (1278, 649)];

    /// <summary>--step N: the text asked for with A+ (N > 0) or A- (N &lt; 0), N presses.</summary>
    public static int ScaleStep { get; set; }

    /// <summary>--right-panel FOLDER: the operator's right panel instead (see RightPanelCheck).</summary>
    public static string? RightPanelFolder { get; set; }

    /// <summary>--pictures FOLDER: only these texts, one PNG of each screen, to be looked at (never published).</summary>
    public static string? PictureFolder { get; set; }

    private static readonly string[] PictureLabels = ["Titus 1:7", "Esther 8:9", "2 Chronicles 33:19", "AUX PIEDS DU MAITRE / Slide 2", "DEMEURE DE L'AME / Couplet 5"];

    private static void SavePicture(FrameworkElement element, int width, int height, string name)
    {
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
        }

        var image = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(drawing);
        image.Render(element);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        Directory.CreateDirectory(PictureFolder!);
        using var file = File.Create(Path.Combine(PictureFolder!, string.Concat(name.Select(c => char.IsLetterOrDigit(c) ? c : '-')) + ".png"));
        png.Save(file);
    }

    public static int Run(string connectionString, int stride, int verseStride, int shard, int shards)
    {
        var exit = 2;
        var thread = new Thread(() =>
        {
            try
            {
                exit = RunOnSta(connectionString, stride, verseStride, shard, shards);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"CRASH: {ex}");
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return exit;
    }

    /// <summary>The application object with its resources, without its start-up (it would open the app).</summary>
    private static void LoadAppResources()
    {
        var posted = new List<DispatcherOperation>();
        void Keep(object sender, DispatcherHookEventArgs e) => posted.Add(e.Operation);
        Dispatcher.CurrentDispatcher.Hooks.OperationPosted += Keep;
        if (RightPanelFolder is not null)
        {
            // The icon and logo of the main window are looked up in the program that started: here, this tool.
            const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(Application).GetField("_resourceAssembly", Hidden)!.SetValue(null, typeof(App).Assembly);
            typeof(System.Windows.Navigation.BaseUriHelper).GetProperty("ResourceAssembly", Hidden)!.SetValue(null, typeof(App).Assembly);
        }

        var app = new App();
        Dispatcher.CurrentDispatcher.Hooks.OperationPosted -= Keep;
        posted.ForEach(operation => operation.Abort());
        app.InitializeComponent();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
    }

    private sealed class Tally
    {
        public int Layouts, Clipped, TitleClipped, Split, TextChanged, Small;
        public double SmallestFraction = 1;
        public string SmallestLabel = string.Empty;
    }

    private static int RunOnSta(string connectionString, int stride, int verseStride, int shard, int shards)
    {
        LoadAppResources();
        var provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite(connectionString))
            .BuildServiceProvider();
        var viewModel = new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>());
        if (RightPanelFolder is not null)
        {
            return RightPanelCheck.Run(viewModel, RightPanelFolder);
        }

        typeof(MainViewModel).GetField("projectionFontScaleStep", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(viewModel, ScaleStep);
        Console.WriteLine($"Size asked: {viewModel.ProjectionFontScaleMultiplier:P0} of Auto");
        var window = new ProjectWindow(viewModel) { Left = -20000, Top = -20000, ShowActivated = false, Topmost = false };
        window.Show();
        var outer = (Grid)window.FindName("ProjectionOuter");
        var stage = (Grid)window.FindName("ParagraphStage");
        var body = (TextBlock)window.FindName("ParagraphTextBlock");
        var title = (TextBlock)window.FindName("TitleTextBlock");
        var root = (Grid)window.FindName("ProjectionRoot");
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var pagesField = typeof(ProjectWindow).GetField("projectionPages", Hidden)!;
        var showNext = typeof(ProjectWindow).GetMethod("ShowNextProjectionPage", Hidden)!;
        var active = typeof(MainViewModel).GetProperty(nameof(MainViewModel.ActiveProjectionContent))!;

        var tallies = new SortedDictionary<string, Tally>(StringComparer.Ordinal);
        var notes = new List<string>();
        var watch = Stopwatch.StartNew();

        void Check(string group, ProjectedContentSnapshot content, string label)
        {
            if (string.IsNullOrWhiteSpace(content.BodyText) || PictureFolder is not null && !PictureLabels.Any(wanted => label.EndsWith(wanted, StringComparison.Ordinal)))
            {
                return;
            }

            var tally = tallies.TryGetValue(group, out var known) ? known : tallies[group] = new Tally();
            active.SetValue(viewModel, content);
            foreach (var (width, height) in Screens)
            {
                window.UpdateProjectionLayout(width, height);
                var pages = (List<string>)pagesField.GetValue(window)!;
                tally.Layouts++;
                if (pages.Count > 1 && content.ContentType != ProjectionContentType.Sermon)
                {
                    tally.Split++;
                    Note(notes, $"SPLIT [{label}] {width}x{height}: {pages.Count} pages");
                }

                if (Words(string.Join(" ", pages)) != Words(content.BodyText))
                {
                    tally.TextChanged++;
                    Note(notes, $"TEXT CHANGED [{label}] {width}x{height}");
                }

                var fraction = body.FontSize * ProjectionSizeRule.LineHeightFactor / height;
                if (fraction < 1.0 / ProjectionSizeRule.LinesAtSmallest - 0.0001)
                {
                    tally.Small++;
                }

                if (fraction < tally.SmallestFraction)
                {
                    (tally.SmallestFraction, tally.SmallestLabel) = (fraction, $"{label} {width}x{height}");
                }

                for (var page = 0; page < pages.Count; page++)
                {
                    if (page > 0)
                    {
                        showNext.Invoke(window, null);
                    }

                    Arrange(outer, width, height);
                    if (PictureFolder is not null)
                    {
                        // The block inside: the hidden window cuts the outer one at its own size.
                        SavePicture(root, (int)width, (int)height, $"{group} {label} {width}x{height} {page + 1}");
                    }

                    var (stageWidth, stageHeight) = (stage.ActualWidth, stage.ActualHeight);
                    body.Measure(new Size(stageWidth, double.PositiveInfinity));
                    if (body.DesiredSize.Height > stageHeight + 0.5)
                    {
                        tally.Clipped++;
                        Note(notes, $"CLIPPED [{label}] {width}x{height} page {page + 1}/{pages.Count}: {body.DesiredSize.Height:0} px in {stageHeight:0}, {body.FontSize:0.#} px");
                    }

                    body.InvalidateMeasure();
                    if (page == 0)
                    {
                        title.Measure(new Size(root.ActualWidth, double.PositiveInfinity));
                        if (title.DesiredSize.Height > root.RowDefinitions[0].ActualHeight + 0.5)
                        {
                            tally.TitleClipped++;
                            Note(notes, $"TITLE CLIPPED [{label}] {width}x{height}: {title.DesiredSize.Height:0} px in {root.RowDefinitions[0].ActualHeight:0}");
                        }

                        title.InvalidateMeasure();
                    }
                }
            }
        }

        using (var connection = new SqliteConnection(connectionString))
        {
            connection.Open();
            void Read(string sql, Action<SqliteDataReader> visit)
            {
                using var command = connection.CreateCommand();
                command.CommandText = sql;
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    visit(reader);
                }
            }

            // The longest verses of each language first (they are the hard ones), then one in N.
            Read($"""
                SELECT L, B, C, V, T FROM (
                  SELECT t.Language L, b.Name B, v.Chapter C, v.Verse V, v.Text T, v.Id I,
                         ROW_NUMBER() OVER (PARTITION BY v.TranslationId ORDER BY length(v.Text) DESC) R
                  FROM BibleVerses v JOIN BibleBooks b ON b.Id = v.BookId JOIN BibleTranslations t ON t.Id = v.TranslationId)
                WHERE (R <= 300 OR I % {verseStride} = 0 OR (B = 'Titus' AND C = 1)) AND I % {shards} = {shard}
                """, reader =>
            {
                var reference = $"{reader.GetString(1)} {reader.GetInt32(2)}:{reader.GetInt32(3)}";
                Check($"Bible {reader.GetString(0)}", new ProjectedContentSnapshot(ProjectionContentType.Bible, reference, string.Empty, reader.GetString(4)), reference);
            });
            Read($"""
                SELECT s.Language, s.Title, ss.SectionLabel, ss.Text FROM SongSections ss JOIN Songs s ON s.Id = ss.SongId
                WHERE s.IsActive = 1 AND ss.Id % {shards} = {shard}
                """, reader => Check($"Songs {reader.GetString(0)}",
                new ProjectedContentSnapshot(ProjectionContentType.Song, reader.GetString(1), reader.GetString(2), reader.GetString(3)), $"{reader.GetString(1)} / {reader.GetString(2)}"));
            Read($"""
                SELECT s.AuthorId, s.Language, s.Title, s.SermonCode, p.ParagraphNumber, p.Text
                FROM SermonParagraphs p JOIN Sermons s ON s.Id = p.SermonId
                WHERE p.Id % {(long)stride * shards} = {(long)shard * stride} AND COALESCE(s.ContentType, '') <> 'NeedsReview'
                """, reader => Check($"{(reader.GetInt32(0) == 1 ? "Branham" : "Frank")} {reader.GetString(1)}",
                new ProjectedContentSnapshot(ProjectionContentType.Sermon, reader.GetString(2), $"Paragraph {reader.GetInt32(4)}", reader.GetString(5)), $"{reader.GetString(3)} §{reader.GetInt32(4)}"));
        }

        window.Close();
        Console.WriteLine($"{"Group",-16}{"layouts",9}{"clipped",9}{"title",7}{"split",7}{"text",6}{"<1/14",7}  smallest line");
        foreach (var (name, tally) in tallies)
        {
            Console.WriteLine($"{name,-16}{tally.Layouts,9:N0}{tally.Clipped,9:N0}{tally.TitleClipped,7:N0}{tally.Split,7:N0}{tally.TextChanged,6:N0}{tally.Small,7:N0}  1/{1 / tally.SmallestFraction:0.0} of the height, {tally.SmallestLabel}");
        }

        notes.ForEach(Console.WriteLine);
        var failed = tallies.Values.Sum(tally => tally.Clipped + tally.TitleClipped + tally.Split + tally.TextChanged);
        Console.WriteLine($"{tallies.Values.Sum(tally => tally.Layouts):N0} layouts in {watch.Elapsed.TotalSeconds:0} s. RESULT: {(failed == 0 ? "PASS" : $"FAIL ({failed:N0})")}");
        return failed == 0 ? 0 : 1;
    }

    private static string Words(string text) =>
        Regex.Replace(ProjectionAutoFitEngine.WithoutBreakOpportunities(text), @"\s+", " ").Trim();

    private static void Arrange(FrameworkElement element, double width, double height)
    {
        element.Width = width;
        element.Height = height;
        element.InvalidateMeasure();
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    private static void Note(List<string> notes, string note)
    {
        if (notes.Count < 25)
        {
            notes.Add(note);
        }
    }
}
