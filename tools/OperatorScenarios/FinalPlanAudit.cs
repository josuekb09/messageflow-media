using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;

namespace OperatorScenarios;

/// <summary>The screens added by docs/PLAN_FINAL_1.0.13.md (F2 to F6), clicked like the rest of the button audit.</summary>
internal sealed partial class Runner
{
    /// <summary>F2: "Search a phrase in 1 Samuel 2".</summary>
    private void AuditBiblePhrase()
    {
        auditWindow = "Main window, Bible, search inside a book or chapter";
        // Typed the operator's way: without accents, with a typing error.
        var (book, phrase, typo, verse) = auditLanguage switch
        {
            "en" => ("1 Samuel", "sons of Eli", "makteh poor", "12"),
            "fr" => ("1 Samuel", "fils eli", "enrichti", "12"),
            _ => ("1 Samweli", "watoto wa Eli", "maskni", "12"),
        };
        SelectTab("2");
        ClearBox("BibleSearchBox");
        Need(TryFind("OpenBiblePhraseButton") is null or { IsOffscreen: true }, "the button shows without a reference");
        Audit("\"Search a phrase in…\"", "a reference with a verse offers the whole chapter; the cursor goes to the second box", () =>
        {
            TypeBible(book + " 2:7");
            Wait(() => TryFind("OpenBiblePhraseButton") is { IsOffscreen: false }, "no button");
            var name = Find("OpenBiblePhraseButton").Name;
            Need(name.EndsWith(book + " 2", StringComparison.Ordinal), $"the button says '{name}'");
            Screenshot($"f2-{auditLanguage}-button");
            Press(Find("OpenBiblePhraseButton"));
            Wait(() => TryFind("BiblePhraseBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true, "the cursor is not in the second box");
            return $"{name} -> {Find("BiblePhraseScope").Name}";
        });
        Audit("Second box: a phrase", "only verses of the chapter, the right one first", () =>
        {
            Foreground();
            Keyboard.Type(phrase);
            Wait(() => FirstItemsText("BibleNavigationList", 1).Contains("2:" + verse, StringComparison.Ordinal), $"first: {Shorten(FirstItemsText("BibleNavigationList", 2))}");
            Screenshot($"f2-{auditLanguage}-results");
            return Shorten(FirstItemsText("BibleNavigationList", 1));
        });
        Audit("Click on a verse found there", "previews it, the list stays", () =>
        {
            var rows = ItemCount("BibleNavigationList");
            Press(Find("BibleNavigationList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[0]);
            Thread.Sleep(500);
            Need(ItemCount("BibleNavigationList") == rows && TryFind("BiblePhraseBox") is { IsOffscreen: false }, "the list changed");
            return $"{rows} verses, still there";
        });
        Audit("Project the verse found", "it is on the projector", () =>
        {
            Press(Ctl(window!, "Tip_Project"));
            Wait(() => Fold(ProjectionText()).Contains("eli", StringComparison.Ordinal), "the verse is not projected", 10);
            return Shorten(ProjectionText());
        });
        Audit("Second box: a typing error", "still finds the verse", () =>
        {
            TypeInto("BiblePhraseBox", typo);
            Wait(() => FirstItemsText("BibleNavigationList", 1).Contains("2:7", StringComparison.Ordinal), $"first: {Shorten(FirstItemsText("BibleNavigationList", 2))}");
            return $"{typo} -> {Shorten(FirstItemsText("BibleNavigationList", 1))}";
        });
        Audit("× of the second box", "back to the normal search", () =>
        {
            Press(Find("CloseBiblePhraseButton"));
            Wait(() => TryFind("BiblePhraseBox") is null or { IsOffscreen: true }, "the box is still there");
            Wait(() => TryFind("BibleSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true, "the cursor is not back in the search box");
            return "closed";
        });
        Audit("A book without a chapter", "searches the whole book", () =>
        {
            TypeBible(book);
            Wait(() => TryFind("OpenBiblePhraseButton") is { IsOffscreen: false }, "no button");
            Press(Find("OpenBiblePhraseButton"));
            Wait(() => TryFind("BiblePhraseBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true, "the cursor is not in the second box");
            Foreground();
            Keyboard.Type("goliath");
            Wait(() => FirstItemsText("BibleNavigationList", 1).Contains("17:", StringComparison.Ordinal), $"first: {Shorten(FirstItemsText("BibleNavigationList", 2))}");
            var rows = ItemCount("BibleNavigationList");
            Keyboard.Type(VirtualKeyShort.ESCAPE);
            Keyboard.Type(VirtualKeyShort.ESCAPE);
            Wait(() => TryFind("BiblePhraseBox") is null or { IsOffscreen: true }, "Esc twice did not close the box");
            return $"goliath: {rows} verses on screen; Esc closes";
        });
        Audit("× of the search box", "empties it", () =>
        {
            Press(Ctl(Find("BibleSearchBox"), "Tip_SearchClear"));
            Wait(() => ValueOf("BibleSearchBox").Length == 0, "not empty");
            return "empty";
        });
        Screenshot($"f2-{auditLanguage}-empty");
    }

    /// <summary>The "Already projected" list is closed by default on a small screen.</summary>
    private void OpenProjectedPanel()
    {
        if (TryFind("ProjectedTodayList") is null or { IsOffscreen: true })
        {
            Press(Find("ProjectedTodayHeader"));
            Wait(() => TryFind("ProjectedTodayList") is { IsOffscreen: false }, "the panel did not open");
        }
    }

    private string Ticks(string list) =>
        string.Join(' ', Find(list).FindAllDescendants(cf => cf.ByAutomationId("ProjectedBadge")).Where(badge => !badge.IsOffscreen).Select(badge => badge.Name));

    /// <summary>F3: "✓ 21:32" in the lists, and the panel that opens, closes and keeps its height.</summary>
    private void AuditTicksAndPanel(LanguageCase language, AcceptanceCase data)
    {
        auditWindow = "Main window, projected today";
        var clock = "";
        void Projected(string list)
        {
            Press(Ctl(window!, "Tip_Project"));
            clock = DateTime.Now.ToString("HH:mm");
            Wait(() => Ticks(list).Contains("✓ ", StringComparison.Ordinal), $"no tick in {list}", 8);
        }

        Audit("Tick on a verse", "✓ and the time on the verse projected", () =>
        {
            SelectTab("2");
            TypeBible(auditLanguage switch { "en" => "John 3:16", "fr" => "Jean 3:16", _ => "Yohana 3:16" });
            Projected("BibleNavigationList");
            Screenshot($"f3-{auditLanguage}-bible");
            return $"{Ticks("BibleNavigationList")} (projected at {clock})";
        });
        Audit("Tick on a song", "✓ and the time on the song projected", () =>
        {
            SelectTab("3");
            ClearBox("SongSearchBox");
            Wait(() => ItemCount("SongResultsList") > 0, "no song", 10);
            Press(Find("SongResultsList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[0]);
            Wait(() => ItemCount("SongSectionsList") > 0, "the song has no sections on screen", 10);
            Projected("SongResultsList");
            Screenshot($"f3-{auditLanguage}-songs");
            return Ticks("SongResultsList");
        });
        Audit("Tick on a paragraph and on its sermon", "✓ and the time in both lists", () =>
        {
            SelectTab("1");
            OpenByCodeForAudit(data.LongCode);
            SelectParagraph(0);
            Projected("ParagraphResultsList");
            var paragraph = Ticks("ParagraphResultsList");
            Screenshot($"f3-{auditLanguage}-reading");
            LeaveSermon();
            Wait(() => Ticks("SermonResultsList").Contains('✓'), "no tick on the sermon", 8);
            return $"paragraph {paragraph}; sermon {Ticks("SermonResultsList")}";
        });
        Audit("\"Already projected\" header", "opens and closes the list, remembered on disk", () =>
        {
            var name = Find("ProjectedTodayHeader").Name;
            Need(name.Any(char.IsDigit), $"no number in '{name}'");
            OpenProjectedPanel();
            Need(ReadSetting("right-panel.json").Contains("\"Open\":true", StringComparison.Ordinal), "open was not saved");
            Screenshot($"f3-{auditLanguage}-open");
            Press(Find("ProjectedTodayHeader"));
            Wait(() => TryFind("ProjectedTodayList") is null or { IsOffscreen: true }, "the panel did not close");
            Need(ReadSetting("right-panel.json").Contains("\"Open\":false", StringComparison.Ordinal), "closed was not saved");
            return name;
        });
        Audit("Drag handle of the list", "changes its height, remembered on disk", () =>
        {
            OpenProjectedPanel();
            Foreground();
            var before = Find("ProjectedTodayList").BoundingRectangle.Height;
            var grip = Find("ProjectedTodaySplitter").GetClickablePoint();
            FlaUI.Core.Input.Mouse.Drag(grip, new System.Drawing.Point(grip.X, grip.Y - 90));
            Thread.Sleep(500);
            var after = Find("ProjectedTodayList").BoundingRectangle.Height;
            Screenshot($"f3-{auditLanguage}-dragged");
            Need(after > before, $"height {before} -> {after}");
            Need(!ReadSetting("right-panel.json").Contains("\"Height\":null", StringComparison.Ordinal), "the height was not saved");
            Press(Find("ProjectedTodayHeader"));
            return $"{before} -> {after} px";
        });
    }

    private void TypeInto(string id, string text)
    {
        var box = Find(id);
        Foreground();
        box.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(text);
        Thread.Sleep(700);
    }
}
