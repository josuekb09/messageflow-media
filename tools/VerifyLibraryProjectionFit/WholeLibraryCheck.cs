using System.Diagnostics;
using System.IO;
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
/// 1.0.13 phase 2, "--whole-library": every projectable item of the library (sermon paragraphs of
/// Brother Branham and Brother Frank, every Bible verse, every song section, EN/FR/SW) laid out at
/// 1920x1080, 1366x768 and 1024x768 (4:3) with the projection rule (Medium size), and checked:
///   * overflow: every page fits the stage, measured again independently of the engine's choice;
///   * cut word: no word wider than the stage at the size shown;
///   * text change: the pages hold exactly the stored text (only line breaks of prose and
///     the no-break spaces of French typography differ);
///   * below minimum: no text under the readable minimum (65 % of the base size).
/// Counts per group how many items fit at the base size, were reduced, or were cut into pages.
/// The longest item of each group is also shown in the real projection window at each size.
/// Read-only: the database is opened read-only and no setting is written.
/// </summary>
internal static class WholeLibraryCheck
{
    private static readonly (double Width, double Height, string Name)[] Screens =
    [
        (1920, 1080, "1920x1080"),
        (1366, 768, "1366x768"),
        (1024, 768, "1024x768")
    ];

    // Base / reduced / paged per screen, over the whole library.
    private static readonly long[,] PerScreen = new long[3, 3];

    private sealed class Group
    {
        public long Items;
        public long Base;
        public long Reduced;
        public long Paged;
        public long Pages;
        public long Overflow;
        public long CutWord;
        public long TextChanged;
        public long BelowMinimum;
        public double SmallestFont = double.MaxValue;
        public (ProjectionContentType Type, string Title, string Subtitle, string Text, string Label) Longest;
    }

    // Items measured at every screen (the first screen always measures every item).
    private static readonly long[] ScreenItems = new long[3];

    public static int Run(string connectionString, string[] args)
    {
        var exit = 1;
        Exception? crash = null;
        var thread = new Thread(() =>
        {
            try
            {
                exit = RunOnSta(connectionString, args);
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

    private static int IntOption(string[] args, string name, int fallback)
    {
        var at = Array.FindIndex(args, arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
        return at >= 0 && at + 1 < args.Length && int.TryParse(args[at + 1], out var value) && value > 0 ? value : fallback;
    }

    private sealed record WorkItem(long Sequence, int Mask, string GroupName, ProjectionContentType Type, string Title, string Subtitle, string Text, string Label);

    private static int RunOnSta(string connectionString, string[] args)
    {
        // The operator's saved S/M/L/XL must not change the check: Medium, read from nowhere.
        ProjectionSizePreference.SettingsPath = Path.Combine(Path.GetTempPath(), $"mf-verify-size-{Guid.NewGuid():N}.txt");
        var groups = new SortedDictionary<string, Group>(StringComparer.Ordinal);
        var failures = new List<string>();
        var watch = Stopwatch.StartNew();
        long queued = 0;
        long done = 0;

        // --threads N: measuring threads (the engine keeps its tools per thread).
        // --other-screens-every N: the screens after the first measure one item in N.
        // --limit N: stop after N items (a timing probe).
        var threads = IntOption(args, "--threads", 5);
        var otherEvery = IntOption(args, "--other-screens-every", 1);
        var limit = IntOption(args, "--limit", int.MaxValue);
        // --targeted (1.0.13, Josué's option 3): all three screens for the longest 10 % of each
        // group, every song and the first 4,000 items (the earlier timing test); 1920x1080 for a
        // random 3 % (fixed seed) of the rest; everything else is skipped.
        var targeted = args.Any(arg => string.Equals(arg, "--targeted", StringComparison.OrdinalIgnoreCase));
        var thresholds = new Dictionary<string, int>(StringComparer.Ordinal);
        var random = new Random(1013);
        long seen = 0, chosenLong = 0, chosenSongs = 0, chosenProbe = 0, chosenRandom = 0;
        // --checkpoint DIR (1.0.13): every finished item is appended to DIR\done.tsv and every
        // failure to DIR\failures.txt as it happens; a new run with the same DIR reads them back
        // and measures only what is missing. --resume-from N: the items before N, for which an
        // earlier run kept no record, are measured last.
        var checkpointAt = Array.FindIndex(args, arg => string.Equals(arg, "--checkpoint", StringComparison.OrdinalIgnoreCase));
        var checkpoint = checkpointAt >= 0 && checkpointAt + 1 < args.Length ? args[checkpointAt + 1] : null;
        var resumeFrom = IntOption(args, "--resume-from", 0);
        // --only-labels "A|B|...": only the items whose label starts with one of these (a sermon
        // code "FRN62-0318 ", a song "Christ Returneth /"), on every screen: a re-check of the
        // items a correction touched.
        var onlyAt = Array.FindIndex(args, arg => string.Equals(arg, "--only-labels", StringComparison.OrdinalIgnoreCase));
        var onlyLabels = onlyAt >= 0 && onlyAt + 1 < args.Length
            ? args[onlyAt + 1].Split('|', StringSplitOptions.RemoveEmptyEntries)
            : null;
        var finished = new HashSet<long>();
        StreamWriter? doneLog = null;
        StreamWriter? failureLog = null;
        if (checkpoint is not null)
        {
            Directory.CreateDirectory(checkpoint);
            var donePath = Path.Combine(checkpoint, "done.tsv");
            var failurePath = Path.Combine(checkpoint, "failures.txt");
            if (File.Exists(donePath))
            {
                foreach (var line in File.ReadLines(donePath))
                {
                    var f = line.Split('\t');
                    if (f.Length < 12 || !long.TryParse(f[0], out var sequence) || !finished.Add(sequence))
                    {
                        continue; // a line cut by a stop is measured again
                    }

                    var group = groups.TryGetValue(f[1], out var known) ? known : groups[f[1]] = new Group();
                    group.Base += long.Parse(f[3]);
                    group.Reduced += long.Parse(f[4]);
                    group.Paged += long.Parse(f[5]);
                    group.Pages += long.Parse(f[6]);
                    group.Overflow += long.Parse(f[7]);
                    group.CutWord += long.Parse(f[8]);
                    group.TextChanged += long.Parse(f[9]);
                    group.BelowMinimum += long.Parse(f[10]);
                    group.SmallestFont = Math.Min(group.SmallestFont, double.Parse(f[11], System.Globalization.CultureInfo.InvariantCulture));
                    foreach (var pair in f[2].Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var screenIndex = pair[0] - '0';
                        PerScreen[screenIndex, pair[2] - '0']++;
                        ScreenItems[screenIndex]++;
                    }
                }
            }

            if (File.Exists(failurePath))
            {
                foreach (var line in File.ReadLines(failurePath))
                {
                    Note(failures, line);
                }
            }

            done = finished.Count;
            doneLog = new StreamWriter(donePath, append: true) { AutoFlush = true };
            failureLog = new StreamWriter(failurePath, append: true) { AutoFlush = true };
            Console.WriteLine($"Checkpoint {checkpoint}: {finished.Count:N0} items already measured, {failures.Count} failure(s) recorded.");
        }

        Console.WriteLine($"Threads: {threads}. Screens: {string.Join(", ", Screens.Select(screen => screen.Name))}; " +
            (otherEvery == 1 ? "every item at every screen." : $"every item at {Screens[0].Name}, one item in {otherEvery} at the others."));

        using var queue = new System.Collections.Concurrent.BlockingCollection<WorkItem>(boundedCapacity: 2000);
        var workers = Enumerable.Range(0, threads).Select(_ =>
        {
            var worker = new Thread(() =>
            {
                foreach (var item in queue.GetConsumingEnumerable())
                {
                    WaitForMemory();
                    Measure(item);
                }
            });
            worker.SetApartmentState(ApartmentState.STA);
            worker.IsBackground = true;
            worker.Start();
            return worker;
        }).ToList();

        void Measure(WorkItem item)
        {
            var (type, title, subtitle, text, label) = (item.Type, item.Title, item.Subtitle, item.Text, item.Label);
            var started = Stopwatch.GetTimestamp();
            var expected = Flatten(type, text);
            var local = new Group();
            var notes = new List<string>();
            var kinds = new List<(int Screen, int Kind)>();
            for (var screenIndex = 0; screenIndex < Screens.Length; screenIndex++)
            {
                if ((item.Mask & (1 << screenIndex)) == 0)
                {
                    continue;
                }

                var screen = Screens[screenIndex];
                var layout = ProjectionAutoFitEngine.CalculateLayout(type, title, subtitle, text, screen.Width, screen.Height);
                kinds.Add((screenIndex, (int)layout.FitKind));
                switch (layout.FitKind)
                {
                    case ProjectionFitKind.Base: local.Base++; break;
                    case ProjectionFitKind.Reduced: local.Reduced++; break;
                    default: local.Paged++; local.Pages += layout.Pages.Count; break;
                }

                local.SmallestFont = Math.Min(local.SmallestFont, layout.FontSize / screen.Height * 1080);
                var minimum = Math.Floor(ProjectionSizeRule.MinimumFontSize(screen.Height) / 0.5) * 0.5;
                if (layout.FontSize < minimum - 0.01)
                {
                    local.BelowMinimum++;
                    notes.Add($"BELOW MINIMUM [{label}] {screen.Name}: {layout.FontSize:0.#} < {minimum:0.#}");
                }

                foreach (var page in layout.Pages)
                {
                    if (ProjectionAutoFitEngine.WidestWordWidth(page, ProjectionAutoFitEngine.BodyWeight, layout.FontSize) > layout.StageWidth)
                    {
                        local.CutWord++;
                        notes.Add($"CUT WORD [{label}] {screen.Name}");
                    }
                    else if (!ProjectionAutoFitEngine.DoesTextFit(page, layout.StageWidth, layout.StageHeight, layout.FontSize, ProjectionAutoFitEngine.BodyWeight, TextAlignment.Center, type))
                    {
                        local.Overflow++;
                        notes.Add($"OVERFLOW [{label}] {screen.Name}: {layout.FontSize:0.#} px, {layout.Pages.Count} page(s)");
                    }
                }

                if (Flatten(type, string.Join(type == ProjectionContentType.Song ? "\n" : " ", layout.Pages)) != expected)
                {
                    local.TextChanged++;
                    notes.Add($"TEXT CHANGED [{label}] {screen.Name}");
                }
            }

            var seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
            lock (groups)
            {
                var group = groups[item.GroupName];
                group.Base += local.Base;
                group.Reduced += local.Reduced;
                group.Paged += local.Paged;
                group.Pages += local.Pages;
                group.Overflow += local.Overflow;
                group.CutWord += local.CutWord;
                group.TextChanged += local.TextChanged;
                group.BelowMinimum += local.BelowMinimum;
                group.SmallestFont = Math.Min(group.SmallestFont, local.SmallestFont);
                foreach (var (screenIndex, kind) in kinds)
                {
                    PerScreen[screenIndex, kind]++;
                    ScreenItems[screenIndex]++;
                }

                foreach (var note in notes)
                {
                    Note(failures, note);
                    failureLog?.WriteLine(note);
                }

                doneLog?.WriteLine(string.Join('\t',
                    item.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture), item.GroupName,
                    string.Join(",", kinds.Select(k => $"{k.Screen}:{k.Kind}")),
                    local.Base, local.Reduced, local.Paged, local.Pages, local.Overflow, local.CutWord, local.TextChanged, local.BelowMinimum,
                    local.SmallestFont.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));

                if (seconds > 10)
                {
                    Console.WriteLine($"  slow item: {label}, {text.Length:N0} characters, {seconds:0} s");
                }

                if (++done % 10000 == 0)
                {
                    Console.WriteLine($"  {done:N0} items, {watch.Elapsed:hh\\:mm\\:ss}, {done / watch.Elapsed.TotalSeconds:0} items/s");
                }
            }
        }

        var deferred = new List<WorkItem>();

        void Check(string groupName, ProjectionContentType type, string title, string subtitle, string text, string label)
        {
            if (string.IsNullOrWhiteSpace(text) || queued >= limit)
            {
                return;
            }

            var mask = 0b111;
            if (onlyLabels is not null && !onlyLabels.Any(prefix => label.StartsWith(prefix, StringComparison.Ordinal)))
            {
                return;
            }

            var sequence = seen++;
            if (onlyLabels is null && targeted)
            {
                if (type == ProjectionContentType.Song)
                {
                    chosenSongs++;
                }
                else if (text.Length >= thresholds[groupName])
                {
                    chosenLong++;
                }
                else if (sequence < 4000)
                {
                    chosenProbe++;
                }
                else if (random.NextDouble() < 0.03)
                {
                    chosenRandom++;
                    mask = 0b001;
                }
                else
                {
                    return;
                }
            }
            else if (onlyLabels is null && sequence % otherEvery != 0)
            {
                mask = 0b001;
            }

            if (!groups.TryGetValue(groupName, out var group))
            {
                lock (groups)
                {
                    groups[groupName] = group = new Group();
                }
            }

            group.Items++;
            if (group.Longest.Text is null || text.Length > group.Longest.Text.Length)
            {
                group.Longest = (type, title, subtitle, text, label);
            }

            var work = new WorkItem(queued++, mask, groupName, type, title, subtitle, text, label);
            if (finished.Contains(work.Sequence))
            {
                return;
            }

            if (work.Sequence < resumeFrom)
            {
                deferred.Add(work);
                return;
            }

            queue.Add(work);
        }

        void Enumerate(Action<string, ProjectionContentType, string, string, string, string> visit)
        {
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                Console.WriteLine("-> Sermons and Brother Frank publications (every paragraph shown to the operator)...");
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = """
                        SELECT s.AuthorId, s.Language, s.Title, s.SermonCode, p.ParagraphNumber, p.Text
                        FROM SermonParagraphs p JOIN Sermons s ON s.Id = p.SermonId
                        WHERE COALESCE(s.ContentType, '') <> 'NeedsReview'
                        ORDER BY s.Id, p.ParagraphNumber
                        """;
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        var group = $"{(reader.GetInt32(0) == 1 ? "Branham" : "Frank")} {reader.GetString(1).ToUpperInvariant()}";
                        var number = reader.GetInt32(4);
                        visit(group, ProjectionContentType.Sermon, reader.GetString(2), $"Paragraph {number}", reader.IsDBNull(5) ? string.Empty : reader.GetString(5), $"{reader.GetString(3)} §{number}");
                    }
                }

                Console.WriteLine("-> Bible (every verse of the three translations)...");
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = """
                        SELECT t.Language, t.Abbreviation, b.Name, v.Chapter, v.Verse, v.Text
                        FROM BibleVerses v JOIN BibleBooks b ON b.Id = v.BookId JOIN BibleTranslations t ON t.Id = v.TranslationId
                        ORDER BY v.TranslationId, b.BookOrder, v.Chapter, v.Verse
                        """;
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        var reference = $"{reader.GetString(2)} {reader.GetInt32(3)}:{reader.GetInt32(4)}";
                        visit($"Bible {reader.GetString(0)[..2].ToUpperInvariant()}", ProjectionContentType.Bible, $"{reference} ({reader.GetString(1)})", string.Empty, reader.GetString(5), $"{reader.GetString(1)} {reference}");
                    }
                }

                Console.WriteLine("-> Songs (every section of every active song)...");
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = """
                        SELECT s.Language, s.Title, ss.SectionLabel, ss.Text, ss.SectionOrder
                        FROM SongSections ss JOIN Songs s ON s.Id = ss.SongId
                        WHERE s.IsActive = 1
                        ORDER BY s.Id, ss.SectionOrder
                        """;
                    using var reader = command.ExecuteReader();
                    while (reader.Read())
                    {
                        visit($"Songs {reader.GetString(0).ToUpperInvariant()}", ProjectionContentType.Song, reader.GetString(1), reader.GetString(2), reader.GetString(3), $"{reader.GetString(1)} / {reader.GetString(2)}");
                    }
                }
            }
        }

        if (targeted)
        {
            Console.WriteLine("-> Text lengths of every group (for the longest 10 %)...");
            var lengths = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var quiet = Console.Out;
            Console.SetOut(TextWriter.Null);
            Enumerate((group, _, _, _, text, _) =>
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    (lengths.TryGetValue(group, out var list) ? list : lengths[group] = []).Add(text.Length);
                }
            });
            Console.SetOut(quiet);
            foreach (var (group, list) in lengths)
            {
                list.Sort();
                thresholds[group] = list[(int)Math.Floor(list.Count * 0.9)];
                Console.WriteLine($"   {group,-12} {list.Count,8:N0} items, longest 10 %: {thresholds[group],5:N0} characters and more");
            }
        }

        Enumerate(Check);
        if (deferred.Count > 0)
        {
            Console.WriteLine($"-> The {deferred.Count:N0} items before {resumeFrom:N0} (no record kept by the stopped run)...");
            foreach (var work in deferred)
            {
                queue.Add(work);
            }

            deferred.Clear();
        }
        if (targeted)
        {
            Console.WriteLine($"Chosen: {chosenLong:N0} longest 10 %, {chosenSongs:N0} song sections, {chosenProbe:N0} from the 4,000-item test (all three screens); {chosenRandom:N0} random 3 % (1920x1080) — of {seen:N0} items.");
        }

        queue.CompleteAdding();
        foreach (var worker in workers)
        {
            worker.Join();
        }

        Console.WriteLine($"  {done:N0} items measured, {watch.Elapsed:hh\\:mm\\:ss}");
        doneLog?.Dispose();
        failureLog?.Dispose();

        // The longest item of each group in the real projection window, at each size.
        Console.WriteLine("-> Longest item of each group in the real projection window...");
        var windowFailures = RealWindowCheck(connectionString, groups.Values.Select(group => group.Longest).ToList(), failures);

        Console.WriteLine();
        Console.WriteLine($"{"Group",-12} {"items",8} {"screens",9} {"base",9} {"reduced",9} {"pages",9} {"overflow",9} {"cut word",9} {"text chg",9} {"< min",6} {"smallest@1080",14}");
        var total = new Group();
        foreach (var (name, group) in groups)
        {
            Console.WriteLine($"{name,-12} {group.Items,8:N0} {group.Base + group.Reduced + group.Paged,9:N0} {group.Base,9:N0} {group.Reduced,9:N0} {group.Paged,9:N0} {group.Overflow,9:N0} {group.CutWord,9:N0} {group.TextChanged,9:N0} {group.BelowMinimum,6:N0} {group.SmallestFont,14:0.#}");
            total.Items += group.Items;
            total.Base += group.Base;
            total.Reduced += group.Reduced;
            total.Paged += group.Paged;
            total.Pages += group.Pages;
            total.Overflow += group.Overflow;
            total.CutWord += group.CutWord;
            total.TextChanged += group.TextChanged;
            total.BelowMinimum += group.BelowMinimum;
        }

        Console.WriteLine($"{"TOTAL",-12} {total.Items,8:N0} {total.Base + total.Reduced + total.Paged,9:N0} {total.Base,9:N0} {total.Reduced,9:N0} {total.Paged,9:N0} {total.Overflow,9:N0} {total.CutWord,9:N0} {total.TextChanged,9:N0} {total.BelowMinimum,6:N0}");
        for (var screenIndex = 0; screenIndex < Screens.Length; screenIndex++)
        {
            Console.WriteLine($"{Screens[screenIndex].Name,-10} items {ScreenItems[screenIndex],9:N0}  base {PerScreen[screenIndex, 0],9:N0}  reduced {PerScreen[screenIndex, 1],9:N0}  pages {PerScreen[screenIndex, 2],9:N0}");
        }

        Console.WriteLine($"Pages shown for the paged items: {total.Pages:N0}. Real window failures: {windowFailures}. Time: {watch.Elapsed:hh\\:mm\\:ss}.");
        foreach (var failure in failures.Take(40))
        {
            Console.WriteLine("  " + failure);
        }

        var failed = total.Overflow + total.CutWord + total.TextChanged + total.BelowMinimum + windowFailures;
        Console.WriteLine(failed == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failed:N0})");
        return failed == 0 ? 0 : 1;
    }

    private static int RealWindowCheck(
        string connectionString,
        IReadOnlyList<(ProjectionContentType Type, string Title, string Subtitle, string Text, string Label)> items,
        List<string> failures)
    {
        var provider = new ServiceCollection()
            .AddDbContext<MessageFlowDbContext>(options => options.UseSqlite(connectionString))
            .BuildServiceProvider();
        var viewModel = new MainViewModel(provider.GetRequiredService<IServiceScopeFactory>());
        var window = new ProjectWindow(viewModel) { Left = -20000, Top = -20000, ShowActivated = false, Topmost = false };
        window.Show();
        var outer = (Grid)window.FindName("ProjectionOuter");
        var root = (Grid)window.FindName("ProjectionRoot");
        var stage = (Grid)window.FindName("ParagraphStage");
        var body = (TextBlock)window.FindName("ParagraphTextBlock");
        var pagesField = typeof(ProjectWindow).GetField("projectionPages", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var showNext = typeof(ProjectWindow).GetMethod("ShowNextProjectionPage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var active = typeof(MainViewModel).GetProperty(nameof(MainViewModel.ActiveProjectionContent))!;
        var count = 0;
        foreach (var item in items)
        {
            foreach (var screen in Screens)
            {
                active.SetValue(viewModel, null);
                active.SetValue(viewModel, new ProjectedContentSnapshot(item.Type, item.Title, item.Subtitle, item.Text));
                // The window's own queued layout (at its own size) runs first, then the screen size.
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                window.UpdateProjectionLayout(screen.Width, screen.Height);
                Arrange(outer, screen.Width, screen.Height);
                var pages = Math.Max(1, ((List<string>)pagesField.GetValue(window)!).Count);
                for (var page = 0; page < pages; page++)
                {
                    if (page > 0)
                    {
                        showNext.Invoke(window, null);
                        Arrange(outer, screen.Width, screen.Height);
                    }

                    if (body.DesiredSize.Height > stage.ActualHeight + 0.5 || body.DesiredSize.Width > stage.ActualWidth + 0.5 ||
                        root.DesiredSize.Height > screen.Height + 0.5)
                    {
                        count++;
                        Note(failures, $"REAL WINDOW OVERFLOW [{item.Label}] {screen.Name} page {page + 1}/{pages}: {body.DesiredSize.Width:0}x{body.DesiredSize.Height:0} in {stage.ActualWidth:0}x{stage.ActualHeight:0}");
                    }
                }
            }
        }

        window.Close();
        return count;
    }

    private static void Arrange(FrameworkElement element, double width, double height)
    {
        element.Width = width;
        element.Height = height;
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
    }

    /// <summary>The text as the reader sees it: words and song lines, any kind of space as one space.</summary>
    private static string Flatten(ProjectionContentType type, string text)
    {
        // The invisible break opportunities the engine adds inside run-together words are not text.
        text = ProjectionAutoFitEngine.WithoutBreakOpportunities(text);
        var normalized = type == ProjectionContentType.Song
            ? ProjectionAutoFitEngine.NormalizeSongText(text)
            : ProjectionAutoFitEngine.NormalizeProseText(text);
        var lines = normalized.Split('\n').Select(line => Regex.Replace(line, @"[\s  ]+", " ").Trim());
        return string.Join("\n", lines);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    private static long AvailableMegabytes()
    {
        var status = new MemoryStatus { Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status) ? (long)(status.AvailPhys / (1024 * 1024)) : long.MaxValue;
    }

    private static readonly object MemoryGate = new();

    /// <summary>The memory rule: under 500 MB available, wait (30 s steps) until it is back above 700 MB. Never exits.</summary>
    private static void WaitForMemory()
    {
        if (AvailableMegabytes() >= 500)
        {
            return;
        }

        lock (MemoryGate)
        {
            var available = AvailableMegabytes();
            if (available >= 500)
            {
                return;
            }

            Console.WriteLine($"  PAUSE {DateTime.Now:HH:mm:ss}: {available} MB available");
            var paused = Stopwatch.StartNew();
            while ((available = AvailableMegabytes()) < 700)
            {
                Thread.Sleep(30_000);
            }

            Console.WriteLine($"  RESUME {DateTime.Now:HH:mm:ss}: {available} MB available after {paused.Elapsed.TotalMinutes:0} min");
        }
    }

    private static void Note(List<string> failures, string message)
    {
        if (failures.Count < 200)
        {
            failures.Add(message);
        }
    }
}
