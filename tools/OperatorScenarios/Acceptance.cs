using System.Globalization;
using System.Text;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;

namespace OperatorScenarios;

/// <summary>What the acceptance pass looks for in one language: real titles, codes and texts of the library.</summary>
internal sealed record AcceptanceCase(
    string TitleWithTypo,
    string TitleExpected,
    string Date,
    string Code,
    string ShortCode,
    string LongCode,
    string LongestCode,
    string FindWord,
    string? FrankTitleWithTypo,
    string? FrankTitleExpected,
    string? FrankBroadcastCode,
    string? FrankBroadcastExpected,
    string[] BiblePhrases,
    string[] BibleExpected,
    string SongTitle,
    string SongLyrics);

/// <summary>
/// --acceptance: one deterministic pass per language over every feature the operator uses,
/// each step with its own check (the random runs only check that nothing breaks).
/// </summary>
internal sealed partial class Runner
{
    private static readonly Dictionary<string, AcceptanceCase> Acceptance = new()
    {
        ["en"] = new(
            "the spokn word is the orignal sed", "Spoken Word Is The Original Seed", "1962-03-18", "62-0318",
            "47-1123", "63-0728", "62-0318", "seed",
            "were does god stil get his due", "Where does God still get his due", "1992-02-23", "Christ is the Mystery of God",
            ["light shineth in darknes", "trump of god archangel"], ["darkness", "archangel"],
            "I remember Calvary", "learned to trust Him so"),
        ["fr"] = new(
            "la parole parlee est la semance originelle", "Semence Originelle", "18/03/1962", "FRN62-0318",
            "FRN58-1007", "FRN63-0728", "FRN62-0318", "semence",
            "la desobeisance pire que la sorcelerie", "sobéissance pire que la sorcellerie", "03/12/1983", "Les voies des hommes de Dieu",
            ["1 th trompete archange", "jean lumiere tenebres"], ["archange", "ténèbres"],
            "jamais vieillir", "parler d'un pays si lointain"),
        ["sw"] = new(
            "neno lililonenwa ndio mbegu ya asli", "Mbegu ya Asili", "18.03.1962", "SWA62-0318",
            "SWA53-1107", "SWA63-0728", "SWA62-0318", "mbegu",
            null, null, null, null,
            ["nuru yangaa gizani", "parapanda ya mungu malaika mkuu"], ["gizani", "malaika"],
            "Yesu rafiki", "aliye nipenda"),
    };

    private static readonly string[] Videos =
    [
        @"E:\Cache\mf\media\h264-720p.mp4",
        @"E:\Cache\mf\media\h264-1080p.mp4",
        @"E:\Cache\mf\media\vertical-phone.mp4",
        @"E:\Cache\mf\media\clip.mov",
        @"E:\Cache\mf\media\clip.wmv",
        @"E:\Cache\mf\media\hevc.mp4",
        @"E:\Cache\mf\media\large-200mb.mp4",
        @"E:\Cache\mf\media\big-buck-bunny.mp4",
    ];

    private static readonly string[] BrokenVideos =
    [
        @"E:\Cache\mf\media\broken.mp4",
    ];

    private readonly List<string> acceptanceLines = [];

    private void RunAcceptance(LanguageCase language)
    {
        var data = Acceptance[language.Code];
        Log($"--- acceptance {language.Code}");
        EnsureRunning(language, 0);
        var free = $"Annonce {language.Code} {DateTime.Now:HHmmss}";

        Check(language, "branham-title-typo", () => ExpectSermon(data.TitleWithTypo, data.TitleExpected));
        Check(language, "branham-date", () => ExpectSermon(data.Date, data.TitleExpected));
        Check(language, "branham-code", () => ExpectSermon(data.Code, data.TitleExpected));
        Check(language, "open-short", () => OpenByCode(data.ShortCode, "open-short"));
        Check(language, "open-long", () => OpenByCode(data.LongCode, "open-long"));
        Check(language, "open-longest", () => OpenByCode(data.LongestCode, "longest-sermon-open"));
        Check(language, "this-sermon-find", () => ThisSermonFind(data.FindWord));
        Check(language, "tracker-1014", () => Tracker1014(language.Code));
        Check(language, "printed-number", () => PrintedNumber(language.Code));
        Check(language, "project-arrows-30", () => ProjectAndStep(30));
        Check(language, "favorite-paragraph", AddFavorite);

        if (data.FrankTitleWithTypo is not null)
        {
            Check(language, "frank-title-typo", () => ExpectSermon(data.FrankTitleWithTypo, data.FrankTitleExpected!));
            Check(language, "frank-broadcast", () => { ExpectSermon(data.FrankBroadcastCode!, data.FrankBroadcastExpected!); OpenFirstResult("frank-open"); });
            Check(language, "frank-project-arrows", () => ProjectAndStep(10));
        }
        else
        {
            Note(language, "frank", "no Brother Frank document in Kiswahili in the library: nothing to test");

            // In English and French the Frank steps leave a short document open. With the longest
            // sermon still open, every UI Automation call takes 5-10 s (the app itself stays at 0 %
            // CPU when nothing automates it), which made the video timings meaningless.
            Check(language, "reopen-short", () => OpenByCode(data.ShortCode, "open-short"));
        }

        for (var i = 0; i < data.BiblePhrases.Length; i++)
        {
            var phrase = data.BiblePhrases[i];
            var expected = data.BibleExpected[i];
            Check(language, $"bible-phrase-{i + 1}", () => BiblePhrase(phrase, expected));
        }

        Check(language, "bible-find-in-chapter", () => BibleFindInChapter(language.Code switch { "en" => "John 1", "fr" => "Jean 1", _ => "Yohana 1" }, data.BibleExpected[^1]));
        Check(language, "bible-project-next-previous", () => ProjectAndStep(6));

        Check(language, "song-title", () => SongSearch(data.SongTitle));
        Check(language, "song-lyrics", () => SongSearch(data.SongLyrics));
        Check(language, "song-project-sections", () => { OpenFirstSong(); ProjectAndStep(4); });

        Check(language, "background-black-white", BackgroundBlackWhite);
        Check(language, "free-page-text", () => FreePageText(free));
        Check(language, "free-page-themes", FreePageThemes);
        Check(language, "free-page-image", FreePageImage);
        foreach (var video in Videos.Where(File.Exists))
        {
            Check(language, $"video-{Path.GetFileNameWithoutExtension(video)}", () => FreePageVideo(video));
        }

        foreach (var video in BrokenVideos.Where(File.Exists))
        {
            Check(language, $"video-{Path.GetFileNameWithoutExtension(video)}", () => FreePageBrokenVideo(video));
        }

        Check(language, "black-logo-keys", BlackLogoKeys);
        Check(language, "history", () => { SelectTab("5"); WaitUntil(() => ItemCount("HistoryList") > 0, TimeSpan.FromSeconds(5), "history is empty after projecting"); });
        Check(language, "close-reopen", () =>
        {
            CloseApp();
            Launch(language, 0);
            SelectTab("4");
            WaitUntil(() => ItemCount("FavoritesList") > 0, TimeSpan.FromSeconds(5), "the favorite was not kept after reopening");
            SelectTab("5");
            WaitUntil(() => ItemCount("HistoryList") > 0, TimeSpan.FromSeconds(5), "the history was not kept after reopening");
            SelectTab("6");
            WaitUntil(() => ListHasText("SavedFreePagesList", free), TimeSpan.FromSeconds(5), $"saved page '{free}' not listed after reopening");
            var saved = FindItem("SavedFreePagesList", free) ?? throw new StepFailure("saved page not found");
            saved.Patterns.SelectionItem.Pattern.Select();
            WaitUntil(() => TryFind("FreePageTextBox") is { } box && box.Patterns.Value.Pattern.Value.Value.Contains(free, StringComparison.Ordinal),
                TimeSpan.FromSeconds(5), "the saved page's text did not come back");
        });

        File.AppendAllLines(Path.Combine(options.Out, $"acceptance-{language.Code}.txt"), acceptanceLines);
        acceptanceLines.Clear();
    }

    private void Check(LanguageCase language, string name, Action body)
    {
        if (options.Only.Length > 0 && !options.Only.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
        {
            return;
        }

        var before = failures.Count;
        Step(language, 0, name, body);
        if (options.Only.Length > 0)
        {
            Log($"after {name}: main window {MainWindowState()}, keyboard on '{ForegroundTitle()}'");
            Screenshot($"after-{name}");
        }

        acceptanceLines.Add($"{name}\t{(failures.Count == before ? "OK" : "FAIL\t" + failures[^1])}");
    }

    private void Note(LanguageCase language, string name, string text)
    {
        Log($"NOTE {language.Code} {name}: {text}");
        acceptanceLines.Add($"{name}\tNOTE\t{text}");
    }

    // ---------- sermons ----------

    private void ExpectSermon(string query, string expected)
    {
        SearchSermon(query, "finder-search");
        WaitUntil(() => FirstItemsText("SermonResultsList", 3).Contains(Fold(expected), StringComparison.Ordinal),
            TimeSpan.FromSeconds(5), $"'{query}': '{expected}' not in the first three results ({Shorten(FirstItemsText("SermonResultsList", 3))})");
    }

    private void OpenByCode(string code, string timing)
    {
        SearchSermon(code, "code-search");
        WaitUntil(() => FirstItemsText("SermonResultsList", 1).Contains(Fold(code), StringComparison.Ordinal),
            TimeSpan.FromSeconds(5), $"'{code}' is not the first result ({Shorten(FirstItemsText("SermonResultsList", 1))})");
        OpenFirstResult(timing);
    }

    private void OpenFirstResult(string timing)
    {
        var first = Find("SermonResultsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem))
            ?? throw new StepFailure("no result to open");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var mark = AppLogLength();
        first.Patterns.SelectionItem.Pattern.Select();
        // A document found by its words shows the matching paragraphs first: "Open the sermon"
        // (the button on the result) opens it whole, which is what the arrows walk through.
        if (first.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button)) is { } open && open.IsEnabled)
        {
            open.AsButton().Invoke();
        }

        WaitForAppLog(mark, "Sermon opened:", "the sermon did not open");
        // The app's own measure: this tool's reading of a long sermon's tree takes longer than the opening.
        var shown = System.Text.RegularExpressions.Regex.Match(LastLogLine(mark, "Sermon opened:"), @"shown (\d+) ms");
        Record(timing, shown.Success ? long.Parse(shown.Groups[1].Value, CultureInfo.InvariantCulture) : watch.ElapsedMilliseconds);
        WaitUntil(() => ItemCount("ParagraphResultsList") > 0, TimeSpan.FromSeconds(30), "the paragraphs did not appear");
        if (shown.Success && timings[timing][^1] > 1000)
        {
            throw new StepFailure($"the sermon took {timings[timing][^1]} ms to appear (target: under 1 s)");
        }
    }

    private void ThisSermonFind(string word)
    {
        Foreground();
        Find("ParagraphResultsList").Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
        WaitUntil(() => TryFind("SermonWithinSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true,
            TimeSpan.FromSeconds(5), "Ctrl+F did not open 'This sermon'");
        Keyboard.Type(word);
        Keyboard.Type(VirtualKeyShort.RETURN);
        WaitUntil(() => Find("SermonWithinSearchBox").Patterns.Value.Pattern.Value.Value == word && ItemCount("ParagraphResultsList") > 0,
            TimeSpan.FromSeconds(5), "the find box did not keep the word or the sermon closed");
        Thread.Sleep(500);
        Log($"this sermon: chip lit={IsChecked("ThisSermonChip")}, status '{Shorten(TryFind("StatusBarText")?.Name ?? "")}'");
        Keyboard.Type(VirtualKeyShort.ESCAPE);
    }

    /// <summary>
    /// 1.0.14: a short word finds only itself, its place is shown on the card and in the preview, a
    /// search of the whole library highlights its cards, and a verse is whole on one screen. One
    /// picture of each, to be looked at.
    /// </summary>
    private void Tracker1014(string language)
    {
        var (code, words, phrase, verse) = language switch
        {
            "fr" => ("FRN57-1002", new[] { "roi" }, "la lumière du soir", "Tite 1:7"),
            "sw" => ("SWA62-0318", new[] { "moto" }, "neno la mungu", "Tito 1:7"),
            _ => ("47-1221", new[] { "king", "go" }, "the evening light", "Titus 1:7")
        };
        OpenByCode(code, "open-tracker");
        foreach (var word in words)
        {
            Foreground();
            Find("ParagraphResultsList").Focus();
            Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
            WaitUntil(() => TryFind("SermonWithinSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true,
                TimeSpan.FromSeconds(5), "Ctrl+F did not open 'This sermon'");
            Keyboard.Type(word);
            Thread.Sleep(1200);
            Screenshot($"tracker-{language}-{word}");
            Log($"tracker '{word}' in {code}: '{Shorten(TryFind("StatusBarText")?.Name ?? "")}'");
            if (word == "go")
            {
                // 47-1221 holds "go" in 7, 9, 13 and 16: the real buttons, forward and round, then back.
                string Selected() => Find("ParagraphResultsList").Patterns.Selection.Pattern.Selection.Value
                    .SelectMany(item => item.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))).FirstOrDefault()?.Name ?? "";
                foreach (var (button, number) in new[] { ("Next Match", 9), ("Next Match", 13), ("Next Match", 16), ("Next Match", 7), ("Previous Match", 16) })
                {
                    var found = window!.FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
                        .First(candidate => candidate.Name == button || candidate.FindFirstDescendant(cf => cf.ByName(button)) is not null);
                    found.AsButton().Invoke();
                    WaitUntil(() => Selected().EndsWith($" {number}", StringComparison.Ordinal), TimeSpan.FromSeconds(5), $"{button}: paragraph {number} expected, '{Selected()}' selected");
                }

                Screenshot($"tracker-{language}-{word}-16");
                Find("SermonWithinSearchBox").Focus();
            }

            Foreground();
            Keyboard.Type(VirtualKeyShort.ESCAPE);
            Thread.Sleep(300);
        }

        SearchSermon(phrase, "tracker-library");
        Thread.Sleep(800);
        Screenshot($"tracker-{language}-library");

        SearchBible(verse);
        Thread.Sleep(800);
        ProjectAndStep(1);
        Thread.Sleep(500);
        ScreenshotProjection($"verse-{language}");
    }

    /// <summary>1.0.14: the number typed is the one printed in the PDF; printed twice, both places are offered.</summary>
    private void PrintedNumber(string language)
    {
        var (code, typed, label, places) = language switch
        {
            "sw" => ("SWA62-0318", "17", "17", 2),
            "fr" => ("FRN57-1002", "500", "499-500", 1),
            _ => ("64-0823M", "33", "33", 1)
        };
        OpenByCode(code, "open-printed-number");
        Foreground();
        Find("ParagraphResultsList").Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
        WaitUntil(() => TryFind("SermonWithinSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true,
            TimeSpan.FromSeconds(5), "Ctrl+F did not open 'This sermon'");
        Keyboard.Type(typed);
        string Selected() => Find("ParagraphResultsList").Patterns.Selection.Pattern.Selection.Value
            .SelectMany(item => item.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))).FirstOrDefault()?.Name ?? "";
        WaitUntil(() => Selected().EndsWith(" " + label, StringComparison.Ordinal), TimeSpan.FromSeconds(10), $"paragraph {label} was not selected: '{Selected()}'");
        AutomationElement[] Choices() => window!.FindAllDescendants(cf => cf.ByAutomationId("PrintedNumberChoice"));
        var choices = Choices();
        if (choices.Length != (places > 1 ? places : 0))
        {
            throw new StepFailure($"{choices.Length} places offered for {typed}, expected {(places > 1 ? places : 0)}");
        }

        Screenshot($"printed-number-{language}");
        if (places > 1)
        {
            var secondStart = choices[1].Name[(choices[1].Name.IndexOf(": ", StringComparison.Ordinal) + 2)..];
            choices[1].AsButton().Invoke();
            Thread.Sleep(700);
            var second = Selected();
            if (!second.EndsWith(" " + label, StringComparison.Ordinal))
            {
                throw new StepFailure($"the second place selected '{second}'");
            }

            Screenshot($"printed-number-{language}-second");

            // The keyboard is back in the find box: Enter projects the chosen place, Escape only
            // closes the find and the sermon stays open.
            WaitUntil(() => TryFind("SermonWithinSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true,
                TimeSpan.FromSeconds(5), "after the choice the keyboard is not in the find box");
            Keyboard.Type(VirtualKeyShort.ENTER);
            WaitUntil(() => TopLevelWindowCount() >= 2, TimeSpan.FromSeconds(10), "Enter after the choice did not project");
            projectionExpected = true;
            var expected = secondStart[..Math.Min(25, secondStart.Length)];
            WaitUntil(() => ProjectionText().Contains(expected, StringComparison.Ordinal), TimeSpan.FromSeconds(5),
                $"Enter projected '{Shorten(ProjectionText())}' instead of the chosen place '{expected}'");
            Foreground();
            TryFind("SermonWithinSearchBox")?.Focus();
            Keyboard.Type(VirtualKeyShort.ESCAPE);
            Thread.Sleep(500);
            if (TryFind("SermonWithinSearchBox") is not { IsOffscreen: false })
            {
                throw new StepFailure("Escape after the choice left the sermon");
            }

            Log($"printed number: {code} {typed} -> chosen place projected with Enter, Escape kept the sermon open");
            return;
        }

        Log($"printed number: {code} {typed} -> '{Selected()}', {places} place(s)");
        Keyboard.Type(VirtualKeyShort.ESCAPE);
    }

    private void AddFavorite()
    {
        SelectTab("1");
        if (ItemCount("ParagraphResultsList") == 0)
        {
            throw new StepFailure("no open sermon");
        }

        var paragraph = Find("ParagraphResultsList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem)).Skip(1).First();
        paragraph.Patterns.SelectionItem.Pattern.Select();
        WaitUntil(() => TryFind("FavoriteToggleButton") is { IsOffscreen: false, IsEnabled: true }, TimeSpan.FromSeconds(5), "the favourite button did not appear for the selected paragraph");
        var mark = TryFind("StatusBarText")?.Name ?? "";
        Invoke("FavoriteToggleButton");
        WaitUntil(() => (TryFind("StatusBarText")?.Name ?? "") != mark, TimeSpan.FromSeconds(5), "no message after the favourite button");
        var message = TryFind("StatusBarText")?.Name ?? "";
        if (message.Contains("retir", StringComparison.OrdinalIgnoreCase) || message.Contains("removed", StringComparison.OrdinalIgnoreCase) || message.Contains("ondo", StringComparison.OrdinalIgnoreCase))
        {
            Invoke("FavoriteToggleButton");
        }

        SelectTab("4");
        WaitUntil(() => ItemCount("FavoritesList") > 0, TimeSpan.FromSeconds(5), $"the paragraph did not appear in Favorites ({message})");
        SelectTab("1");
    }

    /// <summary>Ctrl+P, then next/previous: the projected text must change and come back.</summary>
    private void ProjectAndStep(int count)
    {
        // As the operator does: click an item of the list on screen (paragraph, verse or song
        // part), then Ctrl+P; the keyboard stays in that list for the arrows.
        var listId = new[] { "SongSectionsList", "BibleNavigationList", "ParagraphResultsList" }
            .FirstOrDefault(id => TryFind(id) is { IsOffscreen: false } && ItemCount(id) > 0)
            ?? throw new StepFailure("no list on screen to project from");
        var items = Find(listId).FindAllChildren(cf => cf.ByControlType(ControlType.ListItem));
        // Start from the selected item, unless it is the last one (nothing comes after it).
        var item = items.Take(items.Length - 1).FirstOrDefault(candidate => candidate.Patterns.SelectionItem.Pattern.IsSelected.Value)
            ?? items[0];
        item.Patterns.SelectionItem.Pattern.Select();
        Thread.Sleep(300);
        Foreground();
        item.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_P);
        WaitUntil(() => TopLevelWindowCount() >= 2, TimeSpan.FromSeconds(10), "projection window did not open");
        projectionExpected = true;
        Thread.Sleep(500);
        var start = ProjectionText();
        if (start.Length == 0)
        {
            throw new StepFailure("the projection shows no text");
        }

        Foreground();
        for (var i = 0; i < count; i++)
        {
            Keyboard.Type(VirtualKeyShort.RIGHT);
            Thread.Sleep(120);
        }

        Thread.Sleep(400);
        var after = ProjectionText();
        if (after == start)
        {
            throw new StepFailure($"next did not change the projection ('{Shorten(start)}')");
        }

        for (var i = 0; i < count; i++)
        {
            Keyboard.Type(VirtualKeyShort.LEFT);
            Thread.Sleep(120);
        }

        Thread.Sleep(400);
        if (ProjectionText() != start)
        {
            throw new StepFailure($"previous x{count} did not come back to the start ('{Shorten(ProjectionText())}' instead of '{Shorten(start)}')");
        }

        CheckInvariants();
    }

    // ---------- Bible ----------

    private void BiblePhrase(string phrase, string expected)
    {
        SearchBible(phrase);
        WaitUntil(() => FirstItemsText("BibleNavigationList", 3).Contains(Fold(expected), StringComparison.Ordinal),
            TimeSpan.FromSeconds(5), $"'{phrase}': no verse with '{expected}' in the first three ({Shorten(FirstItemsText("BibleNavigationList", 3))})");
    }

    private void BibleFindInChapter(string chapter, string word)
    {
        // Ctrl+F finds words inside an open chapter: open one by its reference first.
        SearchBible(chapter);
        Thread.Sleep(800);
        Foreground();
        Find("BibleNavigationList").Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
        WaitUntil(() => TryFind("BibleFindBox") is { IsOffscreen: false }, TimeSpan.FromSeconds(5), $"Ctrl+F did not open the find bar in {chapter}");

        Keyboard.Type(Fold(word).Split(' ')[0]);
        Keyboard.Type(VirtualKeyShort.RETURN);
        Thread.Sleep(500);
        Keyboard.Type(VirtualKeyShort.ESCAPE);
    }

    // ---------- songs ----------

    private void SongSearch(string query)
    {
        SearchSong(query);
        WaitUntil(() => ItemCount("SongResultsList") > 0, TimeSpan.FromSeconds(5), $"no song for '{query}'");
    }

    private void OpenFirstSong()
    {
        var first = Find("SongResultsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem)) ?? throw new StepFailure("no song");
        first.Patterns.SelectionItem.Pattern.Select();
        WaitUntil(() => ItemCount("SongSectionsList") > 1, TimeSpan.FromSeconds(10), "the song's sections did not appear");
        var section = Find("SongSectionsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem))!;
        section.Patterns.SelectionItem.Pattern.Select();
    }

    // ---------- backgrounds and free page ----------

    private void BackgroundBlackWhite()
    {
        SelectTab("1");
        Click("LiveBackgroundWhite");
        WaitUntil(() => IsChecked("LiveBackgroundWhite"), TimeSpan.FromSeconds(5), "white background was not applied");
        Thread.Sleep(600);
        ScreenshotProjection("background-white");
        Click("LiveBackgroundBlack");
        WaitUntil(() => IsChecked("LiveBackgroundBlack"), TimeSpan.FromSeconds(5), "black background was not applied");
        Thread.Sleep(600);
        ScreenshotProjection("background-black");
    }

    private void ChooseKind(string id)
    {
        SelectTab("6");
        Find(id).Patterns.SelectionItem.Pattern.Select();
        Thread.Sleep(300);
    }

    private void FreePageText(string text)
    {
        ChooseKind("FreePageKindText");
        var box = Find("FreePageTextBox");
        box.Patterns.Value.Pattern.SetValue($"{text}\n« Dieu est amour » — l’Éternel");
        var name = TryFind("FreePageNameBox");
        name?.Patterns.Value.Pattern.SetValue(text);
        var mark = AppLogLength();
        Invoke("ProjectFreePageButton");
        projectionExpected = true;
        WaitForAppLog(mark, "Free page projected: Text", "the text page was not projected");
        Thread.Sleep(500);
        if (!Fold(ProjectionText()).Contains(Fold(text), StringComparison.Ordinal))
        {
            throw new StepFailure($"projected text is not the typed text ('{Shorten(ProjectionText())}')");
        }

        Invoke("SaveFreePageButton");
        WaitUntil(() => ListHasText("SavedFreePagesList", text), TimeSpan.FromSeconds(5), "the page was not saved");
    }

    private void FreePageThemes()
    {
        ChooseKind("FreePageKindText");
        var list = Find("FreePageThemeList");
        var items = list.FindAllChildren(cf => cf.ByControlType(ControlType.ListItem));
        if (items.Length < 4)
        {
            throw new StepFailure($"only {items.Length} themes");
        }

        // A gradient (Rayons de lumière / light rays) and a motif (Croix / cross, Livre ouvert / open book).
        var picks = items.Where(item => Fold(item.Name + ItemText(item)) is var t &&
            (t.Contains("rayon", StringComparison.Ordinal) || t.Contains("ray", StringComparison.Ordinal) || t.Contains("croix", StringComparison.Ordinal) ||
             t.Contains("cross", StringComparison.Ordinal) || t.Contains("msalaba", StringComparison.Ordinal) || t.Contains("livre", StringComparison.Ordinal) ||
             t.Contains("book", StringComparison.Ordinal) || t.Contains("kitabu", StringComparison.Ordinal) || t.Contains("mwanga", StringComparison.Ordinal)))
            .Take(3).ToList();
        if (picks.Count == 0)
        {
            picks = items.Skip(4).Take(3).ToList();
        }

        foreach (var item in picks)
        {
            item.Patterns.ScrollItem.PatternOrDefault?.ScrollIntoView();
            item.Patterns.SelectionItem.Pattern.Select();
            var mark = AppLogLength();
            Invoke("ProjectFreePageButton");
            WaitForAppLog(mark, "Free page projected: Text", "the themed page was not projected");
            Thread.Sleep(700);
            ScreenshotProjection($"theme-{Fold(ItemText(item)).Replace(' ', '-')}");
        }

        items[0].Patterns.SelectionItem.Pattern.Select();
    }

    private void FreePageImage()
    {
        ChooseKind("FreePageKindImage");
        var mark = AppLogLength();
        PasteFile(@"E:\Cache\mf\media\picture.png");
        Invoke("ProjectFreePageButton");
        WaitForAppLog(mark, "Free page projected: Image", "the pasted picture was not projected");
    }

    private void FreePageVideo(string path)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var marks = new List<string>();
        void Lap(string what) => marks.Add($"{what} {clock.ElapsedMilliseconds}");
        try
        {
            FreePageVideoSteps(path, Lap);
        }
        finally
        {
            Log($"video {Path.GetFileName(path)} timings (ms): {string.Join(", ", marks)}, end {clock.ElapsedMilliseconds}");
        }
    }

    private void FreePageVideoSteps(string path, Action<string> lap)
    {
        ChooseKind("FreePageKindVideo");
        lap("kind");
        var mark = AppLogLength();
        PasteFile(path);
        lap("paste");
        WaitUntil(() => TryFind("FreePagePlayPauseButton") is { IsOffscreen: false } && TryFind("FreePageVideoTime") is not null,
            TimeSpan.FromSeconds(10), "the video controls did not appear");
        lap("controls");
        WaitUntil(() => VideoSeconds().Total > 0 || AppLogSince(mark).Contains("could not be played", StringComparison.Ordinal),
            TimeSpan.FromSeconds(20), $"the video length never appeared ({TimeText()})");
        if (AppLogSince(mark).Contains("could not be played", StringComparison.Ordinal))
        {
            throw new StepFailure($"Windows could not play {Path.GetFileName(path)}: {LastLogLine(mark, "could not be played")}");
        }

        lap("length");
        // Play: the time moves. Pause: it stops.
        var playing = WaitFor(() => VideoSeconds().Position > 0.5, TimeSpan.FromSeconds(1));
        if (!playing)
        {
            Invoke("FreePagePlayPauseButton");
            WaitUntil(() => VideoSeconds().Position > 0.5, TimeSpan.FromSeconds(8), $"play did not start the video ({TimeText()})");
        }

        Invoke("FreePagePlayPauseButton");
        Thread.Sleep(500);
        var paused = VideoSeconds().Position;
        Thread.Sleep(1200);
        if (Math.Abs(VideoSeconds().Position - paused) > 0.6)
        {
            throw new StepFailure($"pause did not stop the video ({paused:0.0}s -> {VideoSeconds().Position:0.0}s)");
        }

        lap("play-pause");
        // Seek to the middle.
        var slider = Find("FreePageVideoSlider");
        var target = Math.Round(VideoSeconds().Total / 2);
        slider.Patterns.RangeValue.Pattern.SetValue(target);
        WaitUntil(() => Math.Abs(VideoSeconds().Position - target) < 2, TimeSpan.FromSeconds(5), $"seek to {target}s did not move the video ({TimeText()})");

        lap("seek");
        // Volume and loop.
        var volume = Find("FreePageVideoVolumeSlider");
        volume.Patterns.RangeValue.Pattern.SetValue(0.3);
        WaitUntil(() => Math.Abs(volume.Patterns.RangeValue.Pattern.Value.Value - 0.3) < 0.01, TimeSpan.FromSeconds(3), "volume did not change");
        var loop = Find("FreePageVideoLoopBox");
        var loopBefore = IsChecked("FreePageVideoLoopBox");
        loop.Patterns.Toggle.Pattern.Toggle();
        WaitUntil(() => IsChecked("FreePageVideoLoopBox") != loopBefore, TimeSpan.FromSeconds(3), "loop did not toggle");
        loop.Patterns.Toggle.Pattern.Toggle();

        lap("volume-loop");
        mark = AppLogLength();
        Invoke("ProjectFreePageButton");
        projectionExpected = true;
        WaitForAppLog(mark, "Free page projected: Video", "the video was not projected");
        lap("projected");
        Thread.Sleep(2500);
        if (AppLogSince(mark).Contains("could not be played", StringComparison.Ordinal))
        {
            throw new StepFailure($"the projector could not play {Path.GetFileName(path)}: {LastLogLine(mark, "could not be played")}");
        }

        ScreenshotProjection($"video-{Path.GetFileNameWithoutExtension(path)}");
        if (TopLevelWindowCount() < 2)
        {
            throw new StepFailure("the projection closed while playing the video");
        }
    }

    private void FreePageBrokenVideo(string path)
    {
        // Something known on the projector first: it must still be there after the broken video.
        var before = $"Avant la video {DateTime.Now:HHmmss}";
        ChooseKind("FreePageKindText");
        Find("FreePageTextBox").Patterns.Value.Pattern.SetValue(before);
        var mark = AppLogLength();
        Invoke("ProjectFreePageButton");
        projectionExpected = true;
        WaitForAppLog(mark, "Free page projected: Text", "the text page was not projected");

        ChooseKind("FreePageKindVideo");
        mark = AppLogLength();
        PasteFile(path);
        // Pressed at once, before Windows has found out that the file is broken.
        TryInvoke("ProjectFreePageButton");
        WaitUntil(() => AppLogSince(mark).Contains("could not be played", StringComparison.Ordinal),
            TimeSpan.FromSeconds(15), "a broken video gave no message");
        Thread.Sleep(1500);
        var log = AppLogSince(mark);
        if (log.Contains("Free page projected: Video", StringComparison.Ordinal))
        {
            throw new StepFailure("the broken video was sent to the projector");
        }

        if (!Fold(ProjectionText()).Contains(Fold(before), StringComparison.Ordinal))
        {
            throw new StepFailure($"the projector no longer shows the previous page ('{Shorten(ProjectionText())}')");
        }

        var status = TryFind("StatusBarText")?.Name ?? "";

        if (app is null || app.HasExited)
        {
            throw new StepFailure("the app closed on a broken video");
        }

        if (projectionExpected && TopLevelWindowCount() < 2)
        {
            throw new StepFailure("the projection closed on a broken video");
        }

        var shown = ProjectionText();
        Log($"broken video: message '{Shorten(status)}', projector shows '{Shorten(shown)}'");
        ScreenshotProjection("video-broken");
    }

    private void BlackLogoKeys()
    {
        SelectTab("1");
        Foreground();
        Find("LibraryTabs").Focus();
        var mark = AppLogLength();
        foreach (var key in new[] { VirtualKeyShort.KEY_B, VirtualKeyShort.KEY_B, VirtualKeyShort.KEY_L, VirtualKeyShort.KEY_L })
        {
            Keyboard.Type(key);
            Thread.Sleep(400);
        }

        var log = AppLogSince(mark);
        if (!log.Contains("Projector overlay: Black", StringComparison.Ordinal) || !log.Contains("Projector overlay: Logo", StringComparison.Ordinal))
        {
            throw new StepFailure($"B / L did not switch the projector ({Shorten(log)})");
        }
    }

    // ---------- reading the screen ----------

    private string MainWindowState()
    {
        try
        {
            if (window is null)
            {
                return "none";
            }

            var pattern = window.Patterns.Window.PatternOrDefault;
            var bounds = window.BoundingRectangle;
            return $"{pattern?.WindowVisualState.ValueOrDefault} at {bounds.Left},{bounds.Top} {bounds.Width}x{bounds.Height} offscreen={window.IsOffscreen}";
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    private AutomationElement? ProjectionWindow()
    {
        if (app is null || window is null)
        {
            return null;
        }

        var main = window.Properties.NativeWindowHandle.ValueOrDefault;
        return app.GetAllTopLevelWindows(automation)
            .FirstOrDefault(candidate => candidate.Properties.NativeWindowHandle.ValueOrDefault != main && IsProjectionWindow(candidate));
    }

    private string ProjectionText()
    {
        try
        {
            var projection = ProjectionWindow();
            if (projection is null)
            {
                return "";
            }

            var parts = projection.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                .Where(element => !element.IsOffscreen)
                .Select(element => element.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name));
            return string.Join(" | ", parts);
        }
        catch
        {
            return "";
        }
    }

    private void ScreenshotProjection(string name)
    {
        try
        {
            var projection = ProjectionWindow();
            if (projection is null)
            {
                return;
            }

            var file = Path.Combine(options.Out, $"{DateTime.Now:HHmmss}-{name}.png");
            FlaUI.Core.Capturing.Capture.Element(projection).ToFile(file);
        }
        catch (Exception ex)
        {
            Log($"projection screenshot failed: {ex.Message}");
        }
    }

    private string FirstItemsText(string id, int count)
    {
        var list = TryFind(id);
        if (list is null)
        {
            return "";
        }

        return string.Join(" | ", list.FindAllChildren(cf => cf.ByControlType(ControlType.ListItem)).Take(count).Select(item => Fold(ItemText(item))));
    }

    private static string ItemText(AutomationElement item) =>
        string.Join(' ', item.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(text => text.Name).Prepend(item.Name));

    private bool ListHasText(string id, string text) => FindItem(id, text) is not null;

    private AutomationElement? FindItem(string id, string text) =>
        TryFind(id)?.FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))
            .FirstOrDefault(item => Fold(ItemText(item)).Contains(Fold(text), StringComparison.Ordinal));

    private string TimeText() => TryFind("FreePageVideoTime")?.Name ?? "";

    /// <summary>Reads "0:12 / 1:05" (or "00:00:12 / 00:01:05").</summary>
    private (double Position, double Total) VideoSeconds()
    {
        var parts = TimeText().Split('/', StringSplitOptions.TrimEntries);
        return parts.Length == 2 ? (Seconds(parts[0]), Seconds(parts[1])) : (0, 0);

        static double Seconds(string text)
        {
            double total = 0;
            foreach (var piece in text.Split(':'))
            {
                total = total * 60 + (double.TryParse(piece, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0);
            }

            return total;
        }
    }

    private string LastLogLine(long from, string contains) =>
        AppLogSince(from).Split('\n').LastOrDefault(line => line.Contains(contains, StringComparison.Ordinal))?.Trim() ?? "";

    private static bool WaitFor(Func<bool> condition, TimeSpan timeout)
    {
        try
        {
            WaitUntil(condition, timeout, "");
            return true;
        }
        catch (StepFailure)
        {
            return false;
        }
    }

    /// <summary>Lower case, no accents, typographic apostrophes as plain ones.</summary>
    private static string Fold(string text)
    {
        var decomposed = text.Replace('’', '\'').ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string Shorten(string text) => text.Length <= 140 ? text : text[..140] + "…";
}
