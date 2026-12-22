using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using Application = FlaUI.Core.Application;

namespace OperatorScenarios;

/// <summary>
/// Plays real operator scenarios on the real MessageFlow window (UI Automation, keyboard and
/// mouse), in random order and timing, and checks after every step: the app is alive, no
/// language changed unless the operator chose it, the projection is still open, memory is stable.
///
///   OperatorScenarios --app E:\Cache\mf\uiapp\MessageFlow.App.exe --langs fr,en,sw --runs 100
///   OperatorScenarios --app ... --soak-minutes 60 --langs fr
///
/// The app must run on a COPY of the library (database\messageflow.db next to the exe).
/// Results: summary.json, steps.csv and run.log in --out.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        // Real pixels everywhere: at 150 % the pictures were taken beside the controls.
        InputGuard.UseRealPixels();
        var options = Options.Parse(args);
        Directory.CreateDirectory(options.Out);
        var runner = new Runner(options);
        try
        {
            return runner.Run();
        }
        catch (Exception ex)
        {
            runner.Abort(ex);
            return 4;
        }
        finally
        {
            runner.Dispose();
        }
    }
}

internal sealed record LanguageCase(
    string Code,
    string NativeName,
    string SermonQuery,
    string? FrankQuery,
    string BiblePhrase,
    string SongQuery,
    string LongestSermonCode);

internal sealed class Options
{
    public string App { get; private set; } = @"E:\Cache\mf\uiapp\MessageFlow.App.exe";
    public string Out { get; private set; } = @"E:\Cache\mf\ui";
    public string[] Languages { get; private set; } = ["fr", "en", "sw"];
    public int Runs { get; private set; } = 100;
    public int Seed { get; private set; } = Environment.TickCount;
    public int SoakMinutes { get; private set; }
    public int MinAvailableMb { get; private set; } = 500;
    public bool Acceptance { get; private set; }
    public bool Church { get; set; }
    public bool Buttons { get; private set; }
    public string[] Only { get; private set; } = [];

    public static Options Parse(string[] args)
    {
        var options = new Options();
        for (var i = 0; i < args.Length - 1; i += 2)
        {
            var value = args[i + 1];
            switch (args[i])
            {
                case "--app": options.App = value; break;
                case "--out": options.Out = value; break;
                case "--langs": options.Languages = value.Split(',', StringSplitOptions.RemoveEmptyEntries); break;
                case "--runs": options.Runs = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--seed": options.Seed = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--soak-minutes": options.SoakMinutes = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--min-ram": options.MinAvailableMb = int.Parse(value, CultureInfo.InvariantCulture); break;
                case "--buttons": options.Buttons = value == "1"; break;
                case "--acceptance": options.Acceptance = value == "1"; break;
                case "--church": options.Church = value == "1"; break;
                case "--only": options.Only = value.Split(',', StringSplitOptions.RemoveEmptyEntries); break;
            }
        }

        return options;
    }
}

internal sealed class StepFailure(string message) : Exception(message);

internal sealed partial class Runner : IDisposable
{
    private static readonly Dictionary<string, LanguageCase> Cases = new()
    {
        ["en"] = new("en", "English", "seventh seal", "true love of God", "light shineth in darkness", "I remember Calvary", "EF-REVELATION-BOOK-7-SEALS"),
        ["fr"] = new("fr", "Français", "le septieme sceau", "ouverture des sept sceaux", "la lumière luit dans les ténèbres", "jamais vieillir", "FRN62-0318"),
        ["sw"] = new("sw", "Kiswahili", "muhuri wa saba", null, "nuru yang'aa gizani", "Yesu rafiki", "SWA62-0318"),
    };

    private readonly Options options;
    private readonly Random random;
    private readonly UIA3Automation automation = new();
    private readonly StreamWriter log;
    private readonly StreamWriter steps;
    private readonly Dictionary<string, List<long>> timings = [];
    private readonly List<string> failures = [];
    private readonly List<(DateTime When, long PrivateMb, long WorkingMb)> memory = [];
    private Application? app;
    private Window? window;
    private string expectedUi = "";
    private string expectedContent = "";
    private bool projectionExpected;
    private int crashes;
    private int languageChanges;
    private int lostProjections;
    private int modalDialogs;
    private int logErrorsSeen;
    private long logOffset;

    public Runner(Options options)
    {
        this.options = options;
        random = new Random(options.Seed);
        log = new StreamWriter(Path.Combine(options.Out, "run.log"), append: true, Encoding.UTF8) { AutoFlush = true };
        steps = new StreamWriter(Path.Combine(options.Out, "steps.csv"), append: true, Encoding.UTF8) { AutoFlush = true };
        if (new FileInfo(Path.Combine(options.Out, "steps.csv")).Length == 0)
        {
            steps.WriteLine("time,language,run,step,ms,result,detail");
        }
    }

    private string AppDirectory => Path.GetDirectoryName(options.App)!;

    private string AppLog => Path.Combine(AppDirectory, "logs", "app-startup.log");

    public int Run()
    {
        Log($"=== start seed={options.Seed} langs={string.Join(',', options.Languages)} runs={options.Runs} soak={options.SoakMinutes} min");
        logOffset = File.Exists(AppLog) ? new FileInfo(AppLog).Length : 0;
        foreach (var code in options.Languages)
        {
            var language = Cases[code];
            PrepareLanguage(language);
            if (options.Buttons)
            {
                RunButtonAudit(language);
                continue;
            }

            if (options.Church)
            {
                RunChurch(language);
                continue;
            }

            if (options.Acceptance)
            {
                RunAcceptance(language);
                continue;
            }

            if (options.SoakMinutes > 0)
            {
                Soak(language, TimeSpan.FromMinutes(options.SoakMinutes));
                continue;
            }

            for (var run = 1; run <= options.Runs; run++)
            {
                if (!EnoughMemory())
                {
                    Log("STOP: available memory under the limit.");
                    WriteSummary(stoppedForMemory: true);
                    return 3;
                }

                PlayRun(language, run);
            }
        }

        CloseApp();
        WriteSummary(stoppedForMemory: false);
        return failures.Count == 0 ? 0 : 1;
    }

    // ---------- scenario ----------

    private void PlayRun(LanguageCase language, int run)
    {
        EnsureRunning(language, run);
        var plan = new List<(string Name, Action Body)>
        {
            ("search-branham", () => SearchSermon(language.SermonQuery, "first-search")),
            ("open-sermon", OpenFirstSermon),
            ("project", Project),
            ("arrows-50", () => Arrows(50)),
            ("bible-phrase", () => SearchBible(language.BiblePhrase)),
            ("song", () => SearchSong(language.SongQuery)),
            ("background", ChangeBackground),
            ("free-page", () => FreePage(language, run)),
            ("black-logo", BlackAndLogo),
            ("switch-language", () => SwitchLanguage(language)),
            ("admin-needs-pin", AdminNeedsPin),
            ("longest-sermon", () => { SearchSermon(language.LongestSermonCode, "code-search"); OpenFirstSermon("longest-sermon-open"); }),
        };
        if (language.FrankQuery is not null)
        {
            plan.Add(("search-frank", () => SearchSermon(language.FrankQuery, "frank-search")));
        }

        // Random order; close/reopen happens on one run in five, at a random place.
        plan = plan.OrderBy(_ => random.Next()).ToList();
        if (run % 5 == 0)
        {
            plan.Insert(random.Next(plan.Count + 1), ("close-reopen", () => CloseAndReopen(language, run)));
        }

        foreach (var (name, body) in plan)
        {
            Step(language, run, name, body);
            Thread.Sleep(random.Next(30, 600));
        }

        SampleMemory();
    }

    private void Step(LanguageCase language, int run, string name, Action body)
    {
        var watch = Stopwatch.StartNew();
        string result = "ok";
        string detail = "";
        try
        {
            body();
            CheckInvariants();
        }
        catch (Exception ex)
        {
            result = "FAIL";
            detail = ex.Message.Replace('\n', ' ').Replace('\r', ' ').Replace(',', ';');
            failures.Add($"{language.Code} run {run} {name}: {detail}");
            Log($"FAIL {language.Code} run {run} {name}: {ex.Message} [window with the keyboard: '{ForegroundTitle()}']");
            Screenshot($"fail-{language.Code}-{run}-{name}");
            try
            {
                CloseUnexpectedWindows();
            }
            catch
            {
            }

            RecoverAfterFailure(language, run);
        }

        watch.Stop();
        steps.WriteLine($"{DateTime.Now:HH:mm:ss},{language.Code},{run},{name},{watch.ElapsedMilliseconds},{result},{detail}");
    }

    private void CheckInvariants()
    {
        if (app is null || app.HasExited)
        {
            crashes++;
            throw new StepFailure("MessageFlow closed by itself");
        }

        DismissModalDialogs();
        CloseUnexpectedWindows();

        // 1.0.13: one language (menus and content), set only in Settings.
        var ui = ShownLanguage();
        var content = ui;
        if (ui != expectedUi || content != expectedContent)
        {
            languageChanges++;
            string focused;
            try
            {
                var element = automation.FocusedElement();
                focused = $"{element.ControlType}/{element.AutomationId}/{element.Name}";
            }
            catch
            {
                focused = "?";
            }

            var message = $"unintended language change: menus '{ui}' (expected '{expectedUi}'), content '{content}' (expected '{expectedContent}'); keyboard on {focused}";
            expectedUi = ui;
            expectedContent = content;
            throw new StepFailure(message);
        }

        if (projectionExpected && TopLevelWindowCount() < 2)
        {
            lostProjections++;
            projectionExpected = false;
            throw new StepFailure("projection window lost");
        }

        ReadNewLogErrors();
    }

    private void SearchSermon(string query, string timingName)
    {
        SelectTab("1");
        var box = Find("SearchBox");
        box.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(query);
        var watch = Stopwatch.StartNew();
        var mark = AppLogLength();
        Keyboard.Type(VirtualKeyShort.RETURN);
        // The list still shows the previous search until the app says the new results are drawn.
        WaitForAppLog(mark, "Sermon search:", $"the search for '{query}' gave no answer");
        WaitUntil(() => ItemCount("SermonResultsList") > 0, TimeSpan.FromSeconds(15), $"no sermon found for '{query}'");
        Record(timingName, watch.ElapsedMilliseconds);
    }

    private void OpenFirstSermon() => OpenFirstSermon("sermon-open");

    private void OpenFirstSermon(string timingName)
    {
        SelectTab("1");
        if (ItemCount("SermonResultsList") == 0)
        {
            SearchSermon(Cases[CurrentContentCode()].SermonQuery, "first-search");
        }

        var list = Find("SermonResultsList");
        var items = list.FindAllChildren();
        var target = items.Length > 1 ? items[random.Next(Math.Min(items.Length, 3))] : items[0];
        var watch = Stopwatch.StartNew();
        target.Patterns.SelectionItem.Pattern.Select();
        WaitUntil(() => ItemCount("ParagraphResultsList") > 0, TimeSpan.FromSeconds(15), "the sermon's paragraphs did not appear");
        Record(timingName, watch.ElapsedMilliseconds);
    }

    private void Project()
    {
        if (ItemCount("ParagraphResultsList") == 0)
        {
            OpenFirstSermon();
        }

        Foreground();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_P);
        WaitUntil(() => TopLevelWindowCount() >= 2, TimeSpan.FromSeconds(10), "projection window did not open");
        projectionExpected = true;
        Foreground();
    }

    /// <summary>The field bug: keys pressed while a top-bar drop-down or a pill has the keyboard.</summary>
    private void Arrows(int count)
    {
        if (!projectionExpected)
        {
            Project();
        }

        // 1.0.13: language and S/M/L/XL are in Settings, out of the arrows' reach; the language
        // is still checked after the keys by CheckInvariants.
        string[] targets = ["ParagraphResultsList", "ThisSermonChip", "LiveBackgroundBlack", "SearchBox"];
        var focusTarget = targets[random.Next(targets.Length)];
        Foreground();
        TryFind(focusTarget)?.Focus();
        VirtualKeyShort[] keys = [VirtualKeyShort.RIGHT, VirtualKeyShort.DOWN, VirtualKeyShort.NEXT, VirtualKeyShort.SPACE, VirtualKeyShort.LEFT, VirtualKeyShort.PRIOR, VirtualKeyShort.UP];
        for (var i = 0; i < count; i++)
        {
            // Mostly forward, like a service.
            var key = random.NextDouble() < 0.75 ? keys[random.Next(4)] : keys[4 + random.Next(3)];
            Keyboard.Type(key);
            Thread.Sleep(random.Next(15, 180));
        }

        if (ShownLanguage() != expectedUi)
        {
            throw new StepFailure($"language changed by itself after keys on {focusTarget}: '{expectedUi}' -> '{ShownLanguage()}'");
        }
    }

    private void SearchBible(string phrase)
    {
        SelectTab("2");
        var box = Find("BibleSearchBox");
        box.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(phrase);
        var watch = Stopwatch.StartNew();
        WaitUntil(() => ItemCount("BibleNavigationList") > 0, TimeSpan.FromSeconds(15), $"no verse for '{phrase}'");
        Record("bible-search", watch.ElapsedMilliseconds);
        Keyboard.Type(VirtualKeyShort.RETURN);
    }

    private void SearchSong(string query)
    {
        SelectTab("3");
        var box = Find("SongSearchBox");
        box.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(query);
        var watch = Stopwatch.StartNew();
        Keyboard.Type(VirtualKeyShort.RETURN);
        WaitUntil(() => ItemCount("SongResultsList") > 0, TimeSpan.FromSeconds(15), $"no song for '{query}'");
        Record("song-search", watch.ElapsedMilliseconds);
    }

    private void ChangeBackground()
    {
        SelectTab("1");
        Click("LiveBackgroundWhite");
        WaitUntil(() => IsChecked("LiveBackgroundWhite"), TimeSpan.FromSeconds(5), "white background was not applied");
        Thread.Sleep(random.Next(100, 700));
        Click("LiveBackgroundBlack");
        WaitUntil(() => IsChecked("LiveBackgroundBlack"), TimeSpan.FromSeconds(5), "black background was not applied");
    }

    private void FreePage(LanguageCase language, int run)
    {
        SelectTab("6");

        // The editor keeps the last kind (a video after the previous run): choose Text first,
        // as the operator would. It is the first choice of the free page workspace.
        if (TryFind("FreePageTextBox") is null)
        {
            Find("FreePageKindText").Patterns.SelectionItem.Pattern.Select();
            WaitUntil(() => TryFind("FreePageTextBox") is not null, TimeSpan.FromSeconds(5), "the Text choice did not show the text box");
        }

        var text = Find("FreePageTextBox");
        text.Focus();
        Foreground();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type($"Test {language.Code} {run}: « Dieu est amour » — l’éternel");
        var mark = AppLogLength();
        Invoke("ProjectFreePageButton");
        projectionExpected = true;
        WaitForAppLog(mark, "Free page projected: Text", "the text page was not projected");

        // Ctrl+V pastes a file only when no text box has the keyboard (in a text box it pastes text).
        mark = AppLogLength();
        PasteFile(@"E:\Cache\mf\media\picture.png");
        Invoke("ProjectFreePageButton");
        WaitForAppLog(mark, "Free page projected: Image", "the pasted picture was not projected");

        mark = AppLogLength();
        PasteFile(@"E:\Cache\mf\media\h264.mp4");
        Invoke("ProjectFreePageButton");
        WaitForAppLog(mark, "Free page projected: Video", "the pasted H.264 video was not projected");
        Thread.Sleep(1500);
        if (AppLogSince(mark).Contains("could not be played", StringComparison.Ordinal))
        {
            throw new StepFailure("the H.264 video could not be played");
        }

        // A video Windows cannot play must give a message, never close or blank the window.
        PasteFile(random.Next(2) == 0 ? @"E:\Cache\mf\media\broken.mp4" : @"E:\Cache\mf\media\hevc.mp4");
        Thread.Sleep(1500);
        TryInvoke("ProjectFreePageButton");
        Thread.Sleep(800);
    }

    private void BlackAndLogo()
    {
        Foreground();
        Find("LibraryTabs").Focus();
        foreach (var key in new[] { VirtualKeyShort.KEY_B, VirtualKeyShort.KEY_B, VirtualKeyShort.KEY_L, VirtualKeyShort.KEY_L })
        {
            Keyboard.Type(key);
            Thread.Sleep(random.Next(150, 600));
        }
    }

    private void SwitchLanguage(LanguageCase language)
    {
        var others = Cases.Values.Where(other => other.Code != language.Code).ToList();
        var other = others[random.Next(others.Count)];
        ChooseLanguageInSettings(other);
        Thread.Sleep(random.Next(300, 1200));
        CheckInvariants();
        ChooseLanguageInSettings(language);
        Thread.Sleep(300);
    }

    /// <summary>1.0.13: Settings button, the one language list, Close. Menus and content follow.</summary>
    private void ChooseLanguageInSettings(LanguageCase language)
    {
        Foreground();
        Find("SettingsButton").AsButton().Invoke();
        var settings = WaitForDialog("SettingsLanguageBox", "Settings window did not open");
        var combo = settings.FindFirstDescendant(cf => cf.ByAutomationId("SettingsLanguageBox")).AsComboBox();
        combo.Expand();
        Thread.Sleep(200);
        var item = combo.Items.FirstOrDefault(candidate => candidate.Text == language.NativeName)
            ?? throw new StepFailure($"{language.NativeName} not in the Settings language list");
        item.Select();
        Thread.Sleep(100);
        combo.Collapse();
        expectedUi = language.NativeName;
        expectedContent = language.NativeName;
        settings.FindFirstDescendant(cf => cf.ByAutomationId("SettingsCloseButton")).AsButton().Invoke();
        Thread.Sleep(300);
        if (ShownLanguage() != language.NativeName)
        {
            throw new StepFailure($"Settings language {language.NativeName} not applied (shown: {ShownLanguage()})");
        }
    }

    /// <summary>1.0.13: Ctrl+Shift+A asks for the PIN; Esc leaves without opening the administration.</summary>
    private void AdminNeedsPin()
    {
        Foreground();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.KEY_A);
        var pin = WaitForDialog("AdminPinBox", "Ctrl+Shift+A did not ask for the administration PIN");
        pin.Focus();
        Keyboard.Type(VirtualKeyShort.ESCAPE);
        Thread.Sleep(300);
        if (app!.GetAllTopLevelWindows(automation).Any(w => w.FindFirstDescendant(cf => cf.ByAutomationId("AdminPinBox")) is not null))
        {
            throw new StepFailure("the PIN window did not close on Esc");
        }

        if (app.GetAllTopLevelWindows(automation).Any(w => w.Name == AdminTitles.GetValueOrDefault(CurrentContentCode())))
        {
            throw new StepFailure("the administration opened without the PIN");
        }
    }

    private static readonly Dictionary<string, string> AdminTitles = new()
    {
        ["en"] = "Admin Tools",
        ["fr"] = "Administration",
        ["sw"] = "Zana za msimamizi",
    };

    private static readonly Dictionary<string, string> SettingsWords = new()
    {
        ["Settings"] = "en",
        ["Réglages"] = "fr",
        ["Mipangilio"] = "sw",
    };

    /// <summary>The language shown, read from the Settings button's text (menus and content share it).</summary>
    private string ShownLanguage()
    {
        var name = TryFind("SettingsButton")?.Name ?? "";
        return SettingsWords.TryGetValue(name, out var code) && Cases.TryGetValue(code, out var found)
            ? found.NativeName
            : $"(unknown: {name})";
    }

    private AutomationElement WaitForDialog(string automationId, string failure)
    {
        var end = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < end)
        {
            foreach (var candidate in app!.GetAllTopLevelWindows(automation))
            {
                if (candidate.FindFirstDescendant(cf => cf.ByAutomationId(automationId)) is not null)
                {
                    return candidate;
                }
            }

            Thread.Sleep(150);
        }

        throw new StepFailure(failure);
    }

    private void CloseAndReopen(LanguageCase language, int run)
    {
        var whiteBefore = IsChecked("LiveBackgroundWhite");
        CloseApp();
        Launch(language, run);
        if (IsChecked("LiveBackgroundWhite") != whiteBefore)
        {
            throw new StepFailure("background choice was not kept after reopening");
        }
    }

    private void Soak(LanguageCase language, TimeSpan duration)
    {
        Log($"--- soak {language.Code} for {duration.TotalMinutes} min");
        EnsureRunning(language, 0);
        Step(language, 0, "soak-open", () => { SearchSermon(language.LongestSermonCode, "code-search"); OpenFirstSermon("longest-sermon-open"); Project(); });
        var end = DateTime.Now + duration;
        var nextSample = DateTime.Now;
        var block = 0;
        while (DateTime.Now < end)
        {
            if (!EnoughMemory())
            {
                Log("STOP soak: available memory under the limit.");
                break;
            }

            block++;
            Step(language, block, "soak-arrows-100", () => Arrows(100));
            if (block % 10 == 0)
            {
                Step(language, block, "soak-other-sermon", () => { SearchSermon(language.SermonQuery, "first-search"); OpenFirstSermon(); });
            }

            if (DateTime.Now >= nextSample)
            {
                SampleMemory();
                nextSample = DateTime.Now.AddMinutes(1);
            }
        }

        SampleMemory();
    }

    // ---------- app control ----------

    private void PrepareLanguage(LanguageCase language)
    {
        CloseApp();
        var settings = Path.Combine(AppDirectory, "settings");
        Directory.CreateDirectory(settings);
        File.WriteAllText(Path.Combine(settings, "ui-language.txt"), language.Code);
        File.WriteAllText(Path.Combine(settings, "content-language.txt"), language.Code);
        expectedUi = language.NativeName;
        expectedContent = language.NativeName;
    }

    private void EnsureRunning(LanguageCase language, int run)
    {
        if (app is null || app.HasExited)
        {
            Launch(language, run);
        }
    }

    private void Launch(LanguageCase language, int run)
    {
        var watch = Stopwatch.StartNew();
        // UseShellExecute: the app must not inherit this console's output handles.
        app = Application.Launch(new ProcessStartInfo(options.App) { WorkingDirectory = AppDirectory, UseShellExecute = true });
        InputGuard.ProcessId = app.ProcessId;
        // The splash window comes first: wait for the top-level window that holds the search box.
        window = null;
        WaitUntil(() =>
        {
            window = app.GetAllTopLevelWindows(automation)
                .FirstOrDefault(candidate => candidate.FindFirstDescendant(cf => cf.ByAutomationId("SearchBox").Or(cf.ByAutomationId("BibleSearchBox"))) is { IsEnabled: true });
            return window is not null;
        }, TimeSpan.FromSeconds(120), "main window with the search box did not appear");
        Record("startup", watch.ElapsedMilliseconds);
        projectionExpected = false;
        window!.SetForeground();
        Thread.Sleep(300);
        var ui = ShownLanguage();
        var content = ui;
        if (ui != expectedUi || content != expectedContent)
        {
            failures.Add($"{language.Code} run {run} launch: languages after start were '{ui}'/'{content}', expected '{expectedUi}'/'{expectedContent}'");
            languageChanges++;
            expectedUi = ui;
            expectedContent = content;
        }
    }

    private void CloseApp()
    {
        if (app is null || app.HasExited)
        {
            app = null;
            return;
        }

        try
        {
            window?.Close();
            var process = Process.GetProcessById(app.ProcessId);
            if (!process.WaitForExit(30000))
            {
                failures.Add("app did not close within 30 s; killed");
                process.Kill(entireProcessTree: true);
            }
        }
        catch (ArgumentException)
        {
            // Already gone.
        }

        app.Dispose();
        app = null;
        window = null;
        projectionExpected = false;
    }

    private void RecoverAfterFailure(LanguageCase language, int run)
    {
        try
        {
            if (app is null || app.HasExited)
            {
                Launch(language, run);
                return;
            }

            // No Esc here: in the operator window Esc closes the live projection when nothing
            // else uses it, and that would turn the next step into a false "projection lost".
            DismissModalDialogs();
            Foreground();
            // 1.0.13: no drop-down of the operator window can be left open by the keys any more.
        }
        catch (Exception ex)
        {
            Log($"recovery failed: {ex.Message}; restarting the app");
            try
            {
                app?.Kill();
            }
            catch
            {
            }

            app = null;
            Launch(language, run);
        }
    }

    private void DismissModalDialogs()
    {
        if (window is null)
        {
            return;
        }

        foreach (var modal in window.ModalWindows)
        {
            modalDialogs++;
            var title = modal.Title;
            var text = string.Join(" | ", modal.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text)).Select(t => t.Name).Take(3));
            Log($"modal dialog '{title}': {text}");
            failures.Add($"modal dialog appeared: {title}: {text}");
            modal.Close();
        }
    }

    // ---------- helpers ----------

    private void SelectTab(string digit)
    {
        Foreground();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, digit switch
        {
            "1" => VirtualKeyShort.KEY_1,
            "2" => VirtualKeyShort.KEY_2,
            "3" => VirtualKeyShort.KEY_3,
            "4" => VirtualKeyShort.KEY_4,
            "5" => VirtualKeyShort.KEY_5,
            "6" => VirtualKeyShort.KEY_6,
            _ => throw new ArgumentOutOfRangeException(nameof(digit))
        });
        Thread.Sleep(150);
    }

    private void Foreground()
    {
        if (!options.Church)
        {
            MoveProjectionToSecondScreen();
        }

        if (window is null || app is null)
        {
            return;
        }

        // Another program (an editor, a notification) can take the foreground; keys typed then
        // would go to it. Bring the operator window back and check it really has the keyboard.
        for (var attempt = 0; attempt < 30; attempt++)
        {
            InputGuard.BringToFront(window.Properties.NativeWindowHandle.ValueOrDefault);
            Thread.Sleep(60 + Math.Min(attempt, 10) * 40);
            // Compare the window, not the process: the projection window belongs to the app too,
            // and on one screen it takes the keyboard after each projection (Ctrl+1 is lost there,
            // Esc closes it).
            if (NativeMethods.GetForegroundWindow() == window.Properties.NativeWindowHandle.ValueOrDefault)
            {
                return;
            }
        }

        InputGuard.NeedKeyboard();
        throw new StepFailure($"focus: another program kept the foreground ({ForegroundTitle()})");
    }

    private static string ForegroundTitle()
    {
        var text = new StringBuilder(256);
        NativeMethods.GetWindowText(NativeMethods.GetForegroundWindow(), text, text.Capacity);
        return text.ToString();
    }

    /// <summary>Waits for a line the app writes in its log after this point.</summary>
    private void WaitForAppLog(long from, string contains, string failure, int seconds = 8)
    {
        WaitUntil(() =>
        {
            using var stream = new FileStream(AppLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            stream.Seek(from, SeekOrigin.Begin);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Contains(contains, StringComparison.Ordinal);
        }, TimeSpan.FromSeconds(seconds), failure);
    }

    private string AppLogSince(long from)
    {
        using var stream = new FileStream(AppLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        stream.Seek(from, SeekOrigin.Begin);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private string LastAppLog(string contains)
    {
        using var stream = new FileStream(AppLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n').Last(line => line.Contains(contains, StringComparison.Ordinal)).Trim();
    }

    private long AppLogLength() => File.Exists(AppLog) ? new FileInfo(AppLog).Length : 0;

    /// <summary>
    /// The test PC has one 1280x720 screen, so the projection (topmost) would cover the operator
    /// window and catch the mouse. A church has a second screen: put the projection where that
    /// screen would be, to the right of the main one. Its content and state are not touched.
    /// </summary>
    private void MoveProjectionToSecondScreen()
    {
        if (app is null || window is null)
        {
            return;
        }

        try
        {
            var mainHandle = window.Properties.NativeWindowHandle.ValueOrDefault;
            foreach (var other in app.GetAllTopLevelWindows(automation))
            {
                var handle = other.Properties.NativeWindowHandle.ValueOrDefault;
                if (handle == IntPtr.Zero || handle == mainHandle || !IsProjectionWindow(other))
                {
                    continue;
                }

                var bounds = other.BoundingRectangle;
                var screenWidth = System.Windows.Forms.Screen.PrimaryScreen!.Bounds.Width;
                if (bounds.Left < screenWidth)
                {
                    NativeMethods.SetWindowPos(handle, IntPtr.Zero, screenWidth + 10, 0, 0, 0, 0x0001 | 0x0004 | 0x0010);
                }
            }
        }
        catch
        {
            // The window list changes while the app works; next call tries again.
        }
    }

    private static bool IsProjectionWindow(AutomationElement candidate)
    {
        try
        {
            // The projection window's title in the three languages (Projection_Title).
            var title = candidate.Name ?? string.Empty;
            return title.Contains("Projection", StringComparison.OrdinalIgnoreCase) ||
                   title.Contains("Projekta", StringComparison.OrdinalIgnoreCase) ||
                   title.Contains("Onyesho", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Any window that is neither the operator window nor the projection: report and close it.</summary>
    private void CloseUnexpectedWindows()
    {
        if (app is null || window is null)
        {
            return;
        }

        var mainHandle = window.Properties.NativeWindowHandle.ValueOrDefault;
        foreach (var other in app.GetAllTopLevelWindows(automation))
        {
            if (other.Properties.NativeWindowHandle.ValueOrDefault == mainHandle || IsProjectionWindow(other))
            {
                continue;
            }

            // Tool tips and drop-down popups are top-level windows without a title: not dialogs.
            var className = other.Properties.ClassName.ValueOrDefault ?? "";
            if (other.Properties.ControlType.ValueOrDefault == FlaUI.Core.Definitions.ControlType.ToolTip ||
                (string.IsNullOrEmpty(other.Name) && className.Contains("Popup", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var title = other.Title;
            modalDialogs++;
            Log($"unexpected window '{title}'");
            Screenshot($"window-{modalDialogs}");
            failures.Add($"unexpected window appeared: {title}");
            try
            {
                other.Close();
            }
            catch
            {
            }
        }
    }

    private void Screenshot(string name)
    {
        try
        {
            FlaUI.Core.Capturing.Capture.Screen().ToFile(Path.Combine(options.Out, $"{DateTime.Now:HHmmss}-{name}.png"));
        }
        catch
        {
        }
    }

    private AutomationElement Find(string id)
    {
        AutomationElement? found = null;
        var end = DateTime.UtcNow.AddSeconds(5);
        while ((found = TryFind(id)) is null && DateTime.UtcNow < end)
        {
            Thread.Sleep(100);
        }

        return found ?? throw new StepFailure($"control {id} not found");
    }

    private AutomationElement? TryFind(string id)
    {
        if (window is null)
        {
            return null;
        }

        // The free page editor is drawn over the reading panel, which stays in the tree below it:
        // after the longest sermon is opened, a search of the whole window walks its paragraphs
        // and takes 5-10 s. Free page controls are looked for inside the free page only.
        if (id.StartsWith("FreePage", StringComparison.Ordinal) || id is "ProjectFreePageButton" or "SaveFreePageButton")
        {
            if (!ReferenceEquals(freePageScopeWindow, window) || freePageScope is null)
            {
                freePageScope = window.FindFirstDescendant(cf => cf.ByAutomationId("FreePageWorkspace"));
                freePageScopeWindow = window;
            }

            try
            {
                if (freePageScope?.FindFirstDescendant(cf => cf.ByAutomationId(id)) is { } inside)
                {
                    return inside;
                }
            }
            catch
            {
                freePageScope = null;
            }
        }

        return window.FindFirstDescendant(cf => cf.ByAutomationId(id));
    }

    private AutomationElement? freePageScope;
    private Window? freePageScopeWindow;

    private int ItemCount(string id) => TryFind(id)?.FindAllChildren(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem)).Length ?? 0;

    private bool IsChecked(string id)
    {
        var element = TryFind(id);
        if (element is null)
        {
            return false;
        }

        if (element.Patterns.SelectionItem.TryGetPattern(out var selection))
        {
            return selection.IsSelected.Value;
        }

        return element.Patterns.Toggle.TryGetPattern(out var toggle) && toggle.ToggleState.Value == FlaUI.Core.Definitions.ToggleState.On;
    }

    private void Click(string id)
    {
        Foreground();
        var element = Find(id);
        // Not the mouse: on this 1280x720 test screen the Windows taskbar covers the bottom of the
        // operator window, and a click there hit MessageFlow's taskbar button (it minimised it).
        if (element.Patterns.SelectionItem.TryGetPattern(out var selection))
        {
            selection.Select();
        }
        else if (element.Patterns.Invoke.TryGetPattern(out var invoke))
        {
            invoke.Invoke();
        }
        else if (element.Patterns.Toggle.TryGetPattern(out var toggle))
        {
            toggle.Toggle();
        }
        else
        {
            Mouse.Click(element.GetClickablePoint());
        }

        Thread.Sleep(150);
    }

    private void Invoke(string id)
    {
        var button = Find(id).AsButton();
        WaitUntil(() => button.IsEnabled, TimeSpan.FromSeconds(10), $"{id} stayed disabled");
        button.Invoke();
    }

    private void TryInvoke(string id)
    {
        var element = TryFind(id);
        if (element is { IsEnabled: true })
        {
            element.AsButton().Invoke();
        }
    }

    private string ComboText(string id)
    {
        var combo = TryFind(id)?.AsComboBox();
        if (combo is null)
        {
            return "(missing)";
        }

        // Never expand the drop-down to read it (FlaUI's SelectedItem may expand a WPF combo box):
        // the Value pattern gives the shown text while the list stays closed.
        try
        {
            if (combo.Patterns.Value.TryGetPattern(out var value) && !string.IsNullOrEmpty(value.Value.Value))
            {
                return value.Value.Value;
            }

            if (combo.Patterns.Selection.TryGetPattern(out var selection))
            {
                var selected = selection.Selection.Value;
                if (selected.Length > 0)
                {
                    return selected[0].Name;
                }
            }
        }
        catch
        {
        }

        return combo.Name;
    }

    private void SelectComboItem(string id, string text)
    {
        Foreground();
        var combo = Find(id).AsComboBox();
        combo.Expand();
        Thread.Sleep(200);
        var item = combo.Items.FirstOrDefault(candidate => candidate.Text == text) ?? throw new StepFailure($"{text} not in {id}");
        item.Select();
        Thread.Sleep(100);
        combo.Collapse();
        Thread.Sleep(200);
    }

    private string CurrentContentCode() => Cases.Values.First(language => language.NativeName == expectedContent).Code;

    private int TopLevelWindowCount()
    {
        try
        {
            return app is null ? 0 : app.GetAllTopLevelWindows(automation).Length;
        }
        catch
        {
            return 0;
        }
    }

    private void PasteFile(string path)
    {
        Foreground();
        Find("LibraryTabs").Focus();
        var thread = new Thread(() =>
        {
            var files = new StringCollection { path };
            System.Windows.Forms.Clipboard.SetFileDropList(files);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
        Thread.Sleep(500);
    }

    private static void WaitUntil(Func<bool> condition, TimeSpan timeout, string failure)
    {
        var end = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < end)
        {
            try
            {
                if (condition())
                {
                    return;
                }
            }
            catch
            {
                // The tree is changing; look again.
            }

            Thread.Sleep(50);
        }

        throw new StepFailure(failure);
    }

    private void Record(string name, long milliseconds)
    {
        if (!timings.TryGetValue(name, out var list))
        {
            timings[name] = list = [];
        }

        list.Add(milliseconds);
    }

    private void SampleMemory()
    {
        if (app is null || app.HasExited)
        {
            return;
        }

        try
        {
            var process = Process.GetProcessById(app.ProcessId);
            process.Refresh();
            memory.Add((DateTime.Now, process.PrivateMemorySize64 / 1048576, process.WorkingSet64 / 1048576));
        }
        catch
        {
        }
    }

    private void ReadNewLogErrors()
    {
        if (!File.Exists(AppLog))
        {
            return;
        }

        using var stream = new FileStream(AppLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length < logOffset)
        {
            logOffset = 0;
        }

        stream.Seek(logOffset, SeekOrigin.Begin);
        using var reader = new StreamReader(stream);
        var added = reader.ReadToEnd();
        logOffset = stream.Length;
        foreach (var line in added.Split('\n'))
        {
            if (line.Contains("Unhandled", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("Unobserved", StringComparison.OrdinalIgnoreCase))
            {
                logErrorsSeen++;
                failures.Add($"app log: {line.Trim()}");
            }
        }
    }

    private static bool EnoughMemoryReading(int minimum)
    {
        using var counter = new PerformanceCounter("Memory", "Available MBytes");
        return counter.NextValue() >= minimum;
    }

    private bool EnoughMemory()
    {
        if (EnoughMemoryReading(options.MinAvailableMb))
        {
            return true;
        }

        // Two readings 30 s apart before stopping, as Josué's rule asks.
        Thread.Sleep(30000);
        return EnoughMemoryReading(options.MinAvailableMb);
    }

    public void Abort(Exception ex)
    {
        Log($"ABORT: {ex}");
        failures.Add($"bench aborted: {ex.Message}");
        WriteSummary(stoppedForMemory: false);
    }

    private void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}";
        Console.WriteLine(line);
        log.WriteLine(line);
    }

    private void WriteSummary(bool stoppedForMemory)
    {
        var summary = new
        {
            options.Seed,
            Languages = options.Languages,
            options.Runs,
            options.SoakMinutes,
            StoppedForMemory = stoppedForMemory,
            Crashes = crashes,
            UnintendedLanguageChanges = languageChanges,
            LostProjections = lostProjections,
            ModalDialogs = modalDialogs,
            LogErrors = logErrorsSeen,
            FailureCount = failures.Count,
            Failures = failures.Take(200),
            Timings = timings.ToDictionary(
                pair => pair.Key,
                pair => new
                {
                    Count = pair.Value.Count,
                    MedianMs = Percentile(pair.Value, 0.5),
                    P95Ms = Percentile(pair.Value, 0.95),
                    MaxMs = pair.Value.Max()
                }),
            Memory = memory.Count == 0 ? null : new
            {
                FirstPrivateMb = memory[0].PrivateMb,
                LastPrivateMb = memory[^1].PrivateMb,
                MaxPrivateMb = memory.Max(sample => sample.PrivateMb),
                FirstWorkingMb = memory[0].WorkingMb,
                LastWorkingMb = memory[^1].WorkingMb,
                Samples = memory.Count
            }
        };
        var name = options.Buttons ? "summary-buttons.json" : options.Acceptance ? $"summary-acceptance-{string.Join('-', options.Languages)}.json" : options.SoakMinutes > 0 ? $"summary-soak-{string.Join('-', options.Languages)}.json" : $"summary-{string.Join('-', options.Languages)}.json";
        File.WriteAllText(Path.Combine(options.Out, name), JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllLines(Path.Combine(options.Out, name.Replace(".json", "-memory.csv")), memory.Select(sample => $"{sample.When:HH:mm:ss},{sample.PrivateMb},{sample.WorkingMb}"));
        Log($"=== summary: crashes={crashes} languageChanges={languageChanges} lostProjections={lostProjections} modal={modalDialogs} logErrors={logErrorsSeen} failures={failures.Count}");
    }

    private static long Percentile(List<long> values, double percentile)
    {
        var sorted = values.Order().ToList();
        return sorted[Math.Min(sorted.Count - 1, (int)Math.Floor(percentile * sorted.Count))];
    }

    public void Dispose()
    {
        try
        {
            if (app is { HasExited: false })
            {
                app.Kill();
            }
        }
        catch
        {
        }

        log.Dispose();
        steps.Dispose();
        automation.Dispose();
    }
}

internal static class NativeMethods
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
}
