using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.WindowsAPI;
using MessageFlow.Core.Localization;
using ComboBox = FlaUI.Core.AutomationElements.ComboBox;

namespace OperatorScenarios;

/// <summary>
/// --buttons 1: clicks every button, chip, check box, list and shortcut of every window once, with
/// the real mouse and keyboard, and checks what it really did (the projector's picture and text,
/// the window it opened, the setting written to disk). One line per control in buttons.tsv.
/// </summary>
internal sealed partial class Runner
{
    private const string Pin = "4826";
    private string auditLanguage = "en";
    private string auditWindow = "";

    private sealed class NotShown(string why) : Exception(why);

    private void RunButtonAudit(LanguageCase language)
    {
        auditLanguage = language.Code;
        Localizer.Instance.SetLanguage(language.Code);
        var data = Acceptance[language.Code];
        Log($"--- button audit {language.Code}");
        foreach (var file in new[] { "admin-pin.txt", "right-panel.json", "church-logo.txt", "projection-size.txt", "ui-theme.txt", "projection-display.txt", "projection-theme.json" })
        {
            File.Delete(Path.Combine(AppDirectory, "settings", file));
        }

        UseOwnSongFolder();
        EnsureRunning(language, 0);
        Group("nav", () => AuditNavigation());
        Group("sermons", () => AuditSermons(language, data));
        Group("live", () => AuditLivePanel(data));
        Group("bible", () => AuditBible(language, data));
        Group("phrase", () => AuditBiblePhrase());
        Group("songs", () => AuditSongs(data));
        Group("editor", () => AuditSongEditor());
        Group("today", () => AuditProjectedToday());
        Group("panel", () => AuditTicksAndPanel(language, data));
        Group("favorites", () => AuditFavoritesAndHistory());
        Group("free", () => AuditFreePage());
        Group("video", () => AuditVideo());
        Group("themes", () => AuditThemes());
        Group("settings", () => AuditSettings(language));
        Group("admin", () =>
        {
            // The editor group's "Delete song" already chose a PIN: the administration starts from the first PIN.
            File.Delete(Path.Combine(AppDirectory, "settings", "admin-pin.txt"));
            AuditAdministration(language);
        });
        Group("stability", () => AuditStability(language));
        Group("keys", () => AuditKeys(data));
        Group("projector", () => AuditProjectorKeys(data));
        CloseApp();
    }

    private void Group(string name, Action body)
    {
        if (options.Only.Length > 0 && !options.Only.Contains(name))
        {
            return;
        }

        Log($"-- {auditLanguage} {name}");
        try
        {
            body();
        }
        catch (Exception ex)
        {
            failures.Add($"{auditLanguage} group {name} stopped: {ex.Message}");
            Log($"GROUP STOPPED {name}: {ex.Message}");
            Row($"({name})", "the whole group runs", "BROKEN", "stopped: " + ex.Message);
            Screenshot($"group-{auditLanguage}-{name}");
            LogState();
        }

        CloseExtraWindows();
        ReadNewLogErrors();
        if (app is null || app.HasExited)
        {
            crashes++;
            failures.Add($"{auditLanguage} {name}: MessageFlow closed by itself");
            app = null;
            Launch(Cases[auditLanguage], 0);
        }
    }

    /// <summary>One control: what it should do, and a check that throws when it did not.</summary>
    private void Audit(string control, string expected, Func<string> check)
    {
        try
        {
            Row(control, expected, "OK", check());
        }
        catch (NotShown ex)
        {
            Row(control, expected, "HIDDEN", ex.Message);
        }
        catch (Exception ex)
        {
            failures.Add($"{auditLanguage} {auditWindow} / {control}: {ex.Message}");
            Row(control, expected, "BROKEN", ex.Message);
            Screenshot($"broken-{auditLanguage}-{failures.Count}");
            LogState();
        }
    }

    /// <summary>Where the keyboard is and what is projected, to tell a fault of the app from one of this tool.</summary>
    private void LogState()
    {
        try
        {
            var focus = window?.Automation.FocusedElement();
            Log($"  state: front '{ForegroundTitle()}', focus {focus?.ClassName} '{Shorten(focus?.Name ?? "")}' id '{focus?.Properties.AutomationId.ValueOrDefault}', " +
                $"projection window {ProjectionWindow() is not null}, text '{Shorten(ProjectionText())}'");
        }
        catch (Exception ex)
        {
            Log($"  state: unreadable ({ex.Message})");
        }
    }

    private void Row(string control, string expected, string result, string detail)
    {
        static string Clean(string text) => text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        File.AppendAllText(Path.Combine(options.Out, "buttons.tsv"),
            string.Join('\t', auditLanguage, auditWindow, Clean(control), Clean(expected), result, Clean(detail)) + "\n", Encoding.UTF8);
        Log($"{result,-6} {auditWindow} / {control}: {Shorten(Clean(detail))}");
    }

    private static string T(string key) => Localizer.Instance.Get(key);

    private static void Need(bool condition, string failure)
    {
        if (!condition)
        {
            throw new StepFailure(failure);
        }
    }

    private static void Wait(Func<bool> condition, string failure, double seconds = 5) =>
        WaitUntil(condition, TimeSpan.FromSeconds(seconds), failure);

    // ---------- groups ----------

    private void AuditNavigation()
    {
        auditWindow = "Main window";
        (string Nav, string Tab, string Key)[] tabs =
        [
            ("NavBibleButton", "BibleTab", "Nav_Bible"), ("NavSongsButton", "SongsTab", "Nav_Songs"), ("NavFavoritesButton", "FavoritesTab", "Nav_Favorites"),
            ("NavHistoryButton", "HistoryTab", "Nav_History"), ("NavFreePageButton", "FreePageTab", "Nav_FreePage"), ("NavSermonsButton", "SermonsTab", "Nav_Sermons"),
        ];
        foreach (var (nav, tab, key) in tabs)
        {
            Audit($"Left bar icon: {Localizer.Instance.Get(key)}", "opens its tab", () =>
            {
                Press(Find(nav));
                Wait(() => IsChecked(tab), $"{tab} is not selected");
                Need(Find(nav).Name == T(key), $"its name is '{Find(nav).Name}'");
                return $"{T(key)} open";
            });
        }

        foreach (var (nav, tab, key) in tabs)
        {
            Audit($"Tab: {Localizer.Instance.Get(key)}", "opens the tab, the left icon lights up", () =>
            {
                Press(Find(tab));
                Wait(() => IsChecked(tab) && IsChecked(nav), $"{tab} or its icon is not selected");
                return $"{T(key)} open";
            });
        }
    }

    private void AuditSermons(LanguageCase language, AcceptanceCase data)
    {
        auditWindow = "Main window, Sermons";
        SelectTab("1");
        LeaveSermon();
        ClearBox("SearchBox");
        Audit("Filter: Brother Branham", "lists only Brother Branham", () =>
        {
            Press(Ctl(window!, "Author_Branham", ControlType.RadioButton));
            Wait(() => FirstItemsText("SermonResultsList", 2).Contains("branham", StringComparison.Ordinal), "the list does not show Brother Branham's sermons", 15);
            Need(!FirstItemsText("SermonResultsList", 3).Contains("frank", StringComparison.Ordinal), "Brother Frank is in the list");
            return Shorten(FirstItemsText("SermonResultsList", 1));
        });
        Audit("\"Show all\" link", "shows the whole list instead of the first part", () =>
        {
            var link = window!.FindFirstDescendant(cf => cf.ByControlType(ControlType.Hyperlink)) ?? throw new StepFailure("the link is not there");
            var before = ScrollExtent("SermonResultsList");
            link.Patterns.Invoke.Pattern.Invoke();
            Wait(() => window!.FindFirstDescendant(cf => cf.ByControlType(ControlType.Hyperlink)) is null, "the link is still there");
            var after = ScrollExtent("SermonResultsList");
            Need(after < before, $"the list is not longer (visible part {before:0.##} % -> {after:0.##} %)");
            return $"visible part of the list {before:0.##} % -> {after:0.##} %";
        });
        Audit("Filter: Brother Frank", "lists only Brother Frank", () =>
        {
            var pill = CtlOrNull(window!, "Author_Frank", ControlType.RadioButton);
            if (pill is null)
            {
                Need(language.Code == "sw", "the pill is missing");
                throw new NotShown("no Brother Frank text in Kiswahili: hidden on purpose");
            }

            Press(pill);
            Wait(() => FirstItemsText("SermonResultsList", 2).Contains("frank", StringComparison.Ordinal), "the list does not show Brother Frank's texts", 15);
            return Shorten(FirstItemsText("SermonResultsList", 1));
        });
        Audit("Filter: All sources", "both authors again", () =>
        {
            Press(Ctl(window!, "Filter_AllSources", ControlType.RadioButton));
            Wait(() => Selected(Ctl(window!, "Filter_AllSources", ControlType.RadioButton)), "not selected");
            return "selected";
        });
        Audit("Year list", "lists only that year", () =>
        {
            var combo = Ctl(window!, "Tip_YearFilter", ControlType.ComboBox).AsComboBox();
            PickCombo(combo, text => text.Contains("1962", StringComparison.Ordinal));
            Wait(() => FirstItemsText("SermonResultsList", 3).Contains("1962", StringComparison.Ordinal), "1962 is not applied", 15);
            var shown = Shorten(FirstItemsText("SermonResultsList", 1));
            PickCombo(combo, (_, index) => index == 0);
            return shown;
        });
        Audit("All languages", "finds sermons of the other languages too", () =>
        {
            var other = language.Code == "sw" ? "FRN62-0318" : "SWA62-0318";
            SearchAndWait(other);
            Need(!FirstItemsText("SermonResultsList", 3).Contains(Fold(other), StringComparison.Ordinal), $"{other} is listed while the box is off");
            Press(Find("AllLanguagesBox"));
            Wait(() => IsChecked("AllLanguagesBox"), "the box is not ticked");
            SearchAndWait(other);
            Wait(() => FirstItemsText("SermonResultsList", 3).Contains(Fold(other), StringComparison.Ordinal), $"{other} is not found with the box on");
            Press(Find("AllLanguagesBox"));
            Wait(() => !IsChecked("AllLanguagesBox"), "the box stays ticked");
            return $"{other} only with the box on";
        });
        Audit("Search box", "finds a sermon by its code", () =>
        {
            SearchAndWait(data.ShortCode);
            Wait(() => FirstItemsText("SermonResultsList", 1).Contains(Fold(data.ShortCode), StringComparison.Ordinal), "the sermon is not first");
            return Shorten(FirstItemsText("SermonResultsList", 1));
        });
        Audit("Open button on the card", "opens the sermon", () => OpenWith(() => Find("SermonResultsList").FindFirstDescendant(cf => cf.ByControlType(ControlType.Button))!));
        Audit("Back to the results", "closes the sermon, the results come back", () =>
        {
            Press(Ctl(window!, "Sermon_Back"));
            Wait(() => TryFind("SermonResultsList") is { IsOffscreen: false } && ItemCount("SermonResultsList") > 0, "the results did not come back");
            return "results shown";
        });
        Audit("Open button in the right panel", "opens the selected sermon", () => OpenWith(() => Ctl(window!, "Sermon_OpenSelectedTooltip")));
        Audit("Chip: This sermon", "puts the cursor in the find box of the open sermon", () =>
        {
            LeaveSermon();
            Press(Find("ThisSermonChip"));
            Wait(() => TryFind("SermonWithinSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true, "the find box did not get the keyboard");
            return "find box ready";
        });
        OpenByCodeForAudit(data.LongCode);
        Find("SermonWithinSearchBox").Focus();
        Keyboard.Type(data.FindWord);
        Wait(() => FindStatus().Contains('§'), $"no match for '{data.FindWord}' in the sermon");
        Audit("Next match", "goes to the next paragraph found", () => Changes(FindStatus, () => Press(Ctl(window!, "Tip_NextMatch"))));
        Audit("Previous match", "goes back to the paragraph before", () => Changes(FindStatus, () => Press(Ctl(window!, "Tip_PreviousMatch"))));
        Audit("Clear (find)", "empties the find box", () =>
        {
            Press(Ctl(window!, "Tip_ClearFind"));
            Wait(() => ValueOf("SermonWithinSearchBox").Length == 0, "the box keeps its text");
            return "empty";
        });
    }

    private void AuditLivePanel(AcceptanceCase data)
    {
        auditWindow = "Main window, right panel";
        SelectTab("1");
        OpenByCodeForAudit(data.LongCode);
        SelectParagraph(2);
        Audit("Project", "the paragraph appears on the projector", () =>
        {
            Press(Ctl(window!, "Tip_Project"));
            Wait(() => ProjectionText().Length > 20, "the projector shows no text", 10);
            projectionExpected = true;
            return Shorten(ProjectionText());
        });
        Audit("Copy", "puts the paragraph in the clipboard", () =>
        {
            SetClipboard("empty");
            Press(Ctl(window!, "Tip_Copy"));
            Wait(() => GetClipboard().Length > 20, "the clipboard did not change");
            return Shorten(GetClipboard());
        });
        Audit("Next paragraph", "the projector moves on", () => Changes(ProjectionText, () => Press(Ctl(window!, "Tip_NextItem"))));
        Audit("Previous paragraph", "the projector goes back", () => Changes(ProjectionText, () => Press(Ctl(window!, "Tip_PreviousItem"))));
        Audit("A-", "smaller text on the projector", () => ChangesPicture(() => Press(Named(window!, "A-"))));
        Audit("Auto (best size)", "back to the best size", () => ChangesPicture(() => Press(Ctl(window!, "Toolbar_FitTextTooltip"))));
        Audit("A+", "larger text on the projector", () =>
        {
            // Already the largest that fits: the button is grey, so start from a smaller one.
            if (!Named(window!, "A+").IsEnabled)
            {
                Press(Named(window!, "A-"));
                Press(Named(window!, "A-"));
                Thread.Sleep(700);
            }

            return ChangesPicture(() => Press(Named(window!, "A+")));
        });
        Press(Ctl(window!, "Toolbar_FitTextTooltip"));
        AuditPages();
        Audit("Background: White", "white projector, kept for next time", () =>
        {
            Press(Find("LiveBackgroundWhite"));
            Wait(() => IsChecked("LiveBackgroundWhite") && Brightness() > 190, $"the projector is not white (brightness {Brightness():0})");
            return $"brightness {Brightness():0}/255, {SettingHint("projection-theme.json")}";
        });
        Audit("Background: Black", "black projector", () =>
        {
            Press(Find("LiveBackgroundBlack"));
            Wait(() => IsChecked("LiveBackgroundBlack") && Brightness() < 90, $"the projector is not black (brightness {Brightness():0})");
            return $"brightness {Brightness():0}/255";
        });
        Audit("Background: Theme…", "opens Backgrounds and themes", () =>
        {
            Press(Find("LiveBackgroundTheme"));
            var dialog = Dialog("ThemeEditor_Title");
            PressIn(dialog, Ctl(dialog, "Theme_Close"));
            WaitClosed("ThemeEditor_Title");
            Wait(() => IsChecked("LiveBackgroundBlack") && !IsChecked("LiveBackgroundTheme"), "closed without a choice: the Theme chip stays lit although the background is black");
            return "window opened and closed, the Black chip is lit again";
        });
        Audit("Favourite", "adds the paragraph to Favorites", () =>
        {
            SelectTab("1");
            SelectParagraph(2);
            AddToFavorites("FavoritesList");
            return "in Favorites";
        });
    }

    private void AuditPages()
    {
        // A paragraph that needs several screens: the page buttons only exist then.
        OpenByCodeForAudit(auditLanguage switch { "en" => "64-0401", "fr" => "FRN54-0515", _ => "SWA64-0401" });
        SelectParagraph(0);
        Press(Ctl(window!, "Tip_Project"));
        Wait(() => CtlOrNull(window!, "Tip_NextPage") is { IsOffscreen: false }, "no page buttons for a very long paragraph", 10);
        Audit("Next page", "next part of a long paragraph on the projector", () =>
        {
            var next = Ctl(window!, "Tip_NextPage");
            return Changes(ProjectionText, () => Press(next));
        });
        Audit("Previous page", "the part before", () =>
        {
            var previous = Ctl(window!, "Tip_PreviousPage");
            return Changes(ProjectionText, () => Press(previous));
        });
        OpenByCodeForAudit(Acceptance[auditLanguage].LongCode);
        SelectParagraph(2);
        Press(Ctl(window!, "Tip_Project"));
        Thread.Sleep(600);
    }

    private void AuditBible(LanguageCase language, AcceptanceCase data)
    {
        auditWindow = "Main window, Bible";
        var chapter = language.Code switch { "en" => "John 1", "fr" => "Jean 1", _ => "Yohana 1" };
        var word = language.Code switch { "en" => "light", "fr" => "lumière", _ => "nuru" };
        SelectTab("2");
        ClearBox("BibleSearchBox");
        Audit("Bible translation list", "changes the translation", () =>
        {
            var combo = CtlOrNull(window!, "Tip_BibleTranslation", ControlType.ComboBox) ?? throw new NotShown("one translation per language: the name is shown instead of a list");
            combo.AsComboBox().Expand();
            var count = combo.AsComboBox().Items.Length;
            combo.AsComboBox().Collapse();
            return $"{count} translations";
        });
        Audit("Search box (words)", "finds verses", () =>
        {
            TypeBible(data.BiblePhrases[^1]);
            Wait(() => FirstItemsText("BibleNavigationList", 3).Contains(Fold(data.BibleExpected[^1]), StringComparison.Ordinal), "the verse is not in the first three");
            return Shorten(FirstItemsText("BibleNavigationList", 1));
        });
        Audit("Click on a verse found", "opens its chapter", () =>
        {
            var first = Find("BibleNavigationList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[1];
            Press(first);
            Wait(() => CtlOrNull(window!, "Tip_BibleBackToResults") is { IsOffscreen: false }, "the chapter did not open");
            return "chapter open";
        });
        Audit("Click on a chapter heading", "opens the chapter, with a way back to the results", () =>
        {
            Press(Ctl(window!, "Tip_BibleBackToResults"));
            Thread.Sleep(500);
            Press(Find("BibleNavigationList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[0]);
            Wait(() => CtlOrNull(window!, "Tip_BibleBackToResults") is { IsOffscreen: false }, "no way back to the results");
            return "chapter open, Back shown";
        });
        Audit("Back to results", "the list of verses found comes back", () =>
        {
            Press(Ctl(window!, "Tip_BibleBackToResults"));
            Wait(() => FirstItemsText("BibleNavigationList", 3).Contains(Fold(data.BibleExpected[^1]), StringComparison.Ordinal), "the results did not come back");
            return "results shown";
        });
        Audit("Did you mean…", "searches the corrected words", () =>
        {
            string[] typos = language.Code switch
            {
                "en" => ["trumpat archangel", "rightousness kingdm", "shepperd"],
                "fr" => ["trompete archange", "resurection", "bergé brebi"],
                _ => ["malaika mkku parapnda", "ufufo", "mchngaji mwema"],
            };
            foreach (var typo in typos)
            {
                ClearBox("BibleSearchBox");
                TypeBible(typo);
                Thread.Sleep(900);
                if (CtlOrNull(window!, "Tip_BibleDidYouMean") is { IsOffscreen: false } link)
                {
                    var offer = link.Name;
                    Press(link);
                    Wait(() => ValueOf("BibleSearchBox") != typo && ItemCount("BibleNavigationList") > 0, "the corrected words were not searched");
                    return $"'{typo}' -> '{offer}' -> '{ValueOf("BibleSearchBox")}'";
                }
            }

            throw new NotShown($"nothing offered for {string.Join(", ", typos)} (the verses are found directly)");
        });
        Audit("Recent searches", "runs the earlier search again", () =>
        {
            ClearBox("BibleSearchBox");
            TypeBible(data.BiblePhrases[0]);
            Keyboard.Type(VirtualKeyShort.RETURN);
            Thread.Sleep(500);
            ClearBox("BibleSearchBox");
            Wait(() => CtlOrNull(window!, data.BiblePhrases[0], ControlType.Button, literal: true) is { IsOffscreen: false }, "the search is not in the recent list");
            Press(CtlOrNull(window!, data.BiblePhrases[0], ControlType.Button, literal: true)!);
            Wait(() => ValueOf("BibleSearchBox") == data.BiblePhrases[0] && ItemCount("BibleNavigationList") > 0, "the search was not run");
            return data.BiblePhrases[0];
        });
        TypeBible(chapter);
        Keyboard.Type(VirtualKeyShort.RETURN);
        Thread.Sleep(900);
        Find("BibleNavigationList").Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
        Wait(() => TryFind("BibleFindBox") is { IsOffscreen: false }, "Ctrl+F did not open the find bar");
        Keyboard.Type(Fold(word));
        Thread.Sleep(500);
        Audit("Find bar ↓", "goes to the next verse found", () => Changes(SelectedVerse, () => Press(Ctl(window!, "Tip_BibleFindNext"))));
        Audit("Find bar ↑", "goes back to the verse before", () => Changes(SelectedVerse, () => Press(Ctl(window!, "Tip_BibleFindPrevious"))));
        Audit("Find bar ✕", "closes the bar", () =>
        {
            Press(Ctl(window!, "Tip_BibleFindClose"));
            Wait(() => TryFind("BibleFindBox") is null or { IsOffscreen: true }, "the bar is still open");
            return "closed";
        });
        Audit("Project (verse)", "the verse appears on the projector", () =>
        {
            var before = ProjectionText();
            Press(Ctl(window!, "Tip_Project"));
            Wait(() => ProjectionText() is { Length: > 10 } now && now != before, "the projector did not change");
            return Shorten(ProjectionText());
        });
        Audit("Copy (verse)", "puts the verse in the clipboard", () =>
        {
            SetClipboard("empty");
            Press(Ctl(window!, "Tip_Copy"));
            Wait(() => GetClipboard().Length > 20, "the clipboard did not change");
            return Shorten(GetClipboard());
        });
        Audit("Next verse", "the projector moves on", () => Changes(ProjectionText, () => Press(Ctl(window!, "Tip_NextItem"))));
        Audit("Previous verse", "the projector goes back", () => Changes(ProjectionText, () => Press(Ctl(window!, "Tip_PreviousItem"))));
        Audit("Favourite (verse)", "adds the verse to Favorites", () =>
        {
            AddToFavorites("BibleFavoritesList");
            return "in Favorites";
        });
    }

    private void AuditSongs(AcceptanceCase data)
    {
        auditWindow = "Main window, Songs";
        Audit("Search box (songs)", "finds songs", () =>
        {
            SearchSong(data.SongTitle);
            return Shorten(FirstItemsText("SongResultsList", 1));
        });
        Audit("Click on a song", "shows its parts", () =>
        {
            Press(Find("SongResultsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem))!);
            Wait(() => ItemCount("SongSectionsList") > 1, "no part shown");
            return $"{ItemCount("SongSectionsList")} parts";
        });
        Audit("Project (song)", "the part appears on the projector", () =>
        {
            Press(Find("SongSectionsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem))!);
            var before = ProjectionText();
            Press(Ctl(window!, "Tip_Project"));
            Wait(() => ProjectionText() is { Length: > 10 } now && now != before, "the projector did not change");
            return Shorten(ProjectionText());
        });
        Audit("Next part", "the projector moves on", () => Changes(ProjectionText, () => Press(Ctl(window!, "Tip_NextItem"))));
        Audit("Previous part", "the projector goes back", () => Changes(ProjectionText, () => Press(Ctl(window!, "Tip_PreviousItem"))));
        Audit("Copy (song)", "puts the part in the clipboard", () =>
        {
            SetClipboard("empty");
            Press(Ctl(window!, "Tip_Copy"));
            Wait(() => GetClipboard().Length > 10, "the clipboard did not change");
            return Shorten(GetClipboard());
        });
    }

    private void AuditProjectedToday()
    {
        auditWindow = "Main window, Already projected";
        SelectTab("1");
        OpenProjectedPanel();
        Wait(() => ItemCount("ProjectedTodayList") > 1, "nothing in the list after projecting");
        Audit("Star", "keeps the line at the top, saved on disk", () =>
        {
            var lines = Find("ProjectedTodayList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem));
            var line = lines[^1];
            var text = ItemText(line);
            Press(line.FindFirstDescendant(cf => cf.ByAutomationId("ProjectedTodayPin"))!);
            Wait(() => Find("ProjectedTodayList").FindAllDescendants(cf => cf.ByAutomationId("ProjectedTodayPin")).Any(pin => ItemText(pin).Contains('★')), "no line has a full star");
            Wait(() => ReadSetting("projected-today.json").Contains("true", StringComparison.OrdinalIgnoreCase), "the star was not saved");
            return Shorten(text);
        });
        Audit("Star again", "lets the line go", () =>
        {
            var pin = Find("ProjectedTodayList").FindAllDescendants(cf => cf.ByAutomationId("ProjectedTodayPin")).First(candidate => ItemText(candidate).Contains('★'));
            Press(pin);
            Wait(() => !Find("ProjectedTodayList").FindAllDescendants(cf => cf.ByAutomationId("ProjectedTodayPin")).Any(candidate => ItemText(candidate).Contains('★')), "the star stays full");
            return "empty star";
        });
        Audit("Click on a line", "shows it in the preview, the projector does not change", () =>
        {
            var before = ProjectionText();
            var line = Find("ProjectedTodayList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[2];
            Press(line);
            Thread.Sleep(1500);
            Need(ProjectionText() == before, "the projector changed");
            Need(line.Patterns.SelectionItem.Pattern.IsSelected.Value || ItemCount("ProjectedTodayList") > 0, "the line is not selected");
            return "projector unchanged";
        });
        Audit("Enter on a line", "projects it again", () => Changes(ProjectionText, () =>
        {
            Foreground();
            Keyboard.Type(VirtualKeyShort.RETURN);
        }));

        // Task A: "New service" empties the list after a question; Undo for 10 seconds.
        bool UndoShown() => TryFind("UndoNewServiceButton") is { IsOffscreen: false } undo && undo.BoundingRectangle.Height > 0;
        var count = ItemCount("ProjectedTodayList");
        Audit("New service, answered No", "asks first; No keeps the list", () =>
        {
            Press(Find("NewServiceButton"));
            Answer("ProjectedToday_NewService", yes: false);
            Thread.Sleep(500);
            Need(ItemCount("ProjectedTodayList") == count, "the list changed");
            return $"{count} lines kept";
        });
        Audit("New service, answered Yes", "empties the list and the ticks, Undo in the status bar", () =>
        {
            Press(Find("NewServiceButton"));
            Answer("ProjectedToday_NewService", yes: true);
            Wait(() => ItemCount("ProjectedTodayList") == 0, "the list is not empty");
            Wait(UndoShown, "no Undo in the status bar");
            Screenshot("new-service");
            return "empty, Undo shown";
        });
        Audit("Undo (new service)", "puts the list back", () =>
        {
            Press(Find("UndoNewServiceButton"));
            Wait(() => ItemCount("ProjectedTodayList") == count, "the list did not come back");
            Need(!UndoShown(), "Undo stays");
            return $"{count} lines back";
        });
        Audit("Undo after 10 seconds", "is gone, the new service stays", () =>
        {
            Press(Find("NewServiceButton"));
            Answer("ProjectedToday_NewService", yes: true);
            Wait(() => ItemCount("ProjectedTodayList") == 0, "the list is not empty");
            Thread.Sleep(11000);
            Need(!UndoShown(), "Undo is still there after 10 seconds");
            Need(ItemCount("ProjectedTodayList") == 0, "the list came back");
            ProjectSomething();
            return "Undo gone";
        });
    }

    private void AuditFavoritesAndHistory()
    {
        // Run alone, this group makes its own favourites.
        SelectTab("4");
        if (ItemCount("FavoritesList") == 0)
        {
            OpenByCodeForAudit(Acceptance[auditLanguage].LongCode);
            SelectParagraph(2);
            AddToFavorites("FavoritesList");
        }

        SelectTab("4");
        if (ItemCount("BibleFavoritesList") == 0)
        {
            SelectTab("2");
            ClearBox("BibleSearchBox");
            TypeBible(Acceptance[auditLanguage].BiblePhrases[^1]);
            Keyboard.Type(VirtualKeyShort.RETURN);
            Thread.Sleep(900);
            AddToFavorites("BibleFavoritesList");
        }

        // As in a service: the favourites are used while another sermon is open.
        OpenByCodeForAudit(Acceptance[auditLanguage].ShortCode);
        ProjectSomething();
        auditWindow = "Main window, Favorites";
        SelectTab("4");
        Wait(() => ItemCount("FavoritesList") > 0 && ItemCount("BibleFavoritesList") > 0, "the favourites added before are missing");
        Audit("Project (paragraph)", "the favourite appears on the projector", () => Changes(ProjectionText, () => Press(Ctl(Find("FavoritesList"), "Tip_ProjectFavorite"))));
        SelectTab("4");
        Audit("Project (verse)", "the verse appears on the projector", () => Changes(ProjectionText, () => Press(Ctl(Find("BibleFavoritesList"), "Tip_ProjectFavorite"))));
        SelectTab("4");
        Audit("Copy (verse)", "puts the verse in the clipboard", () =>
        {
            SetClipboard("empty");
            Press(Ctl(Find("BibleFavoritesList"), "Tip_CopyFavorite"));
            Wait(() => GetClipboard().Length > 20, "the clipboard did not change");
            return Shorten(GetClipboard());
        });
        Audit("Remove (verse)", "takes it out of the list", () => Removes("BibleFavoritesList"));
        Audit("Remove (paragraph)", "takes it out of the list", () => Removes("FavoritesList"));

        OpenByCodeForAudit(Acceptance[auditLanguage].ShortCode);
        auditWindow = "Main window, History";
        SelectTab("5");
        Wait(() => ItemCount("HistoryList") > 1, "the history is empty");
        Audit("Project", "projects that line again", () => Changes(ProjectionText, () =>
        {
            var lines = Find("HistoryList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem));
            Press(Ctl(lines[1], "Tip_ProjectHistory"));
        }));
        SelectTab("5");
        Audit("Clear: No", "asks first, No keeps everything", () =>
        {
            Press(Ctl(window!, "Tip_ClearHistory"));
            Answer("Confirm_ClearHistoryTitle", yes: false);
            Thread.Sleep(400);
            Need(ItemCount("HistoryList") > 0, "the history was emptied");
            return $"{ItemCount("HistoryList")} lines kept";
        });
        Audit("Clear: Yes", "empties the history", () =>
        {
            Press(Ctl(window!, "Tip_ClearHistory"));
            Answer("Confirm_ClearHistoryTitle", yes: true);
            Wait(() => ItemCount("HistoryList") == 0, "the history is not empty");
            return "empty";
        });
    }

    private void AuditFreePage()
    {
        auditWindow = "Free page";
        SelectTab("6");
        var name = $"Audit {auditLanguage} {DateTime.Now:HHmmss}";
        Audit("New page", "an empty page", () =>
        {
            Press(Ctl(window!, "FreePage_New"));
            Thread.Sleep(300);
            Press(Find("FreePageKindText"));
            Wait(() => TryFind("FreePageTextBox") is { IsOffscreen: false } && ValueOf("FreePageTextBox").Length == 0, "the page is not empty");
            return "empty";
        });
        Audit("Kind: Text", "shows the text boxes", () =>
        {
            Press(Find("FreePageKindText"));
            Wait(() => IsChecked("FreePageKindText") && TryFind("FreePageTextBox") is { IsOffscreen: false }, "no text box");
            return "text box shown";
        });
        Find("FreePageTextBox").Patterns.Value.Pattern.SetValue($"{name}\nMungu ni upendo, Dieu est amour");
        Find("FreePageNameBox").Patterns.Value.Pattern.SetValue(name);
        Thread.Sleep(500);
        Audit("Project", "the text appears on the projector", () =>
        {
            Press(Find("ProjectFreePageButton"));
            Wait(() => ProjectionText().Contains(name, StringComparison.Ordinal), "the text is not on the projector");
            projectionExpected = true;
            return Shorten(ProjectionText());
        });
        Audit("Text size list", "changes the size of the preview", () => ChangesPreview(() => PickCombo(window!.FindAllDescendants(cf => cf.ByControlType(ControlType.ComboBox)).First(c => !c.IsOffscreen && c.BoundingRectangle.Left > Find("FreePageTextBox").BoundingRectangle.Left - 5).AsComboBox(), (_, index) => index == 1)));
        Audit("Bold", "bold text in the preview", () => ChangesPreview(() => Press(Ctl(FreeScope(), "FreePage_Bold"))));
        foreach (var key in new[] { "FreePage_AlignLeft", "FreePage_AlignRight", "FreePage_AlignCenter" })
        {
            Audit($"Align: {Localizer.Instance.Get(key)}", "moves the text in the preview", () => ChangesPreview(() => Press(Ctl(FreeScope(), key))));
        }

        Audit("Theme in the gallery", "the preview takes the theme", () => ChangesPreview(() => Press(Find("FreePageThemeList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[3])));
        Audit("Themes…, Use for the free page", "the preview takes the theme chosen in the window", () => ChangesPreview(() =>
        {
            Press(Ctl(FreeScope(), "Theme_Manage"));
            var dialog = Dialog("ThemeEditor_Title");
            PressIn(dialog, dialog.FindFirstDescendant(cf => cf.ByAutomationId("ThemeGallery")).FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[5]);
            PressIn(dialog, Ctl(dialog, "Theme_UseForFreePage"));
            if (DialogOrNull("ThemeEditor_Title") is null)
            {
                return;
            }

            PressIn(dialog, Ctl(dialog, "Theme_Close"));
            WaitClosed("ThemeEditor_Title");
        }));
        Audit("Themes…", "opens Backgrounds and themes", () =>
        {
            Press(Ctl(FreeScope(), "Theme_Manage"));
            var dialog = Dialog("ThemeEditor_Title");
            PressIn(dialog, Ctl(dialog, "Theme_Close"));
            WaitClosed("ThemeEditor_Title");
            return "window opened and closed";
        });
        Audit("Save", "the page is in Saved pages", () =>
        {
            Press(Find("SaveFreePageButton"));
            Wait(() => ListHasText("SavedFreePagesList", name), "not in the list");
            return name;
        });
        Audit("Screen: Black", "black projector", () =>
        {
            Press(Ctl(window!, "Tip_ScreenBlack"));
            Wait(() => Brightness() < 2, $"not black (brightness {Brightness():0})");
            return "black";
        });
        Audit("Screen: Back", "the page comes back", () =>
        {
            Press(Ctl(window!, "Tip_ScreenBack"));
            Wait(() => Brightness() >= 2, "still black");
            return Shorten(ProjectionText());
        });
        Audit("Screen: Logo", "church logo screen (black when no logo is chosen)", () =>
        {
            var mark = AppLogLength();
            var result = ChangesPicture(() => Press(Ctl(window!, "Tip_ScreenLogo")));
            WaitForAppLog(mark, "Projector overlay: Logo", "the logo screen was not shown");
            Press(Ctl(window!, "Tip_ScreenBack"));
            return result;
        });
        Audit("Kind: Picture", "shows the picture controls", () =>
        {
            Press(Find("FreePageKindImage"));
            Wait(() => CtlOrNull(FreeScope(), "FreePage_Paste") is { IsOffscreen: false }, "no picture controls");
            return "shown";
        });
        Audit("Choose a file…", "opens the file window and loads the picture", () => ChangesPreview(() =>
        {
            Press(Ctl(FreeScope(), "FreePage_ChooseFile"));
            ChooseFile(@"E:\Cache\mf\media\picture.png");
        }));
        Audit("Picture: fill", "fills the screen", () => ChangesPreview(() => Press(Ctl(FreeScope(), "FreePage_ImageFill"))));
        Audit("Picture: whole", "shows the whole picture", () => ChangesPreview(() => Press(Ctl(FreeScope(), "FreePage_ImageFit"))));
        Audit("Paste picture", "loads the copied picture", () =>
        {
            var mark = MediaCount();
            OnSta(() => System.Windows.Forms.Clipboard.SetImage(Checkers()));
            Press(Ctl(FreeScope(), "FreePage_Paste"));
            Wait(() => MediaCount() > mark, "no picture was added");
            return "added";
        });
        Audit("Project (picture)", "the picture is on the projector", () => ChangesPicture(() => Press(Find("ProjectFreePageButton"))));
        Audit("Saved page in the list", "opens the page again", () =>
        {
            Press(FindItem("SavedFreePagesList", name)!);
            Wait(() => ValueOf("FreePageTextBox").Contains(name, StringComparison.Ordinal), "its text did not come back");
            return name;
        });
        Audit("Delete", "asks, then removes the saved page", () =>
        {
            Press(Ctl(window!, "FreePage_Delete"));
            Answer("Nav_FreePage", yes: true);
            Wait(() => !ListHasText("SavedFreePagesList", name), "the page is still in the list");
            return "removed";
        });
    }

    private void AuditVideo()
    {
        auditWindow = "Free page, video";
        SelectTab("6");
        Audit("Kind: Video", "shows the video controls", () =>
        {
            Press(Find("FreePageKindVideo"));
            Wait(() => TryFind("FreePagePlayPauseButton") is { IsOffscreen: false }, "no video controls");
            return "shown";
        });
        PasteFile(@"E:\Cache\mf\media\h264-720p.mp4");
        Wait(() => VideoSeconds().Total > 0, "the length of the video does not appear", 20);
        Audit("Play", "the video runs", () =>
        {
            if (!WaitFor(() => VideoSeconds().Position > 0.5, TimeSpan.FromSeconds(1)))
            {
                Press(Find("FreePagePlayPauseButton"));
            }

            Wait(() => VideoSeconds().Position > 0.5, "the time does not move", 8);
            return TimeText();
        });
        Audit("Pause", "the video stops", () =>
        {
            Press(Find("FreePagePlayPauseButton"));
            Thread.Sleep(500);
            var at = VideoSeconds().Position;
            Thread.Sleep(1300);
            Need(Math.Abs(VideoSeconds().Position - at) < 0.6, "the time still moves");
            return TimeText();
        });
        Audit("Position bar", "jumps in the video", () =>
        {
            var target = Math.Round(VideoSeconds().Total / 2);
            Find("FreePageVideoSlider").Patterns.RangeValue.Pattern.SetValue(target);
            Wait(() => Math.Abs(VideoSeconds().Position - target) < 2, $"not at {target} s ({TimeText()})");
            return TimeText();
        });
        Audit("Repeat", "ticks and unticks", () =>
        {
            var before = IsChecked("FreePageVideoLoopBox");
            Press(Find("FreePageVideoLoopBox"));
            Wait(() => IsChecked("FreePageVideoLoopBox") != before, "does not change");
            Press(Find("FreePageVideoLoopBox"));
            Wait(() => IsChecked("FreePageVideoLoopBox") == before, "does not change back");
            return "both ways";
        });
        Audit("Volume", "moves", () =>
        {
            var volume = Find("FreePageVideoVolumeSlider").Patterns.RangeValue.Pattern;
            var before = volume.Value.Value;
            volume.SetValue(0.3);
            Wait(() => Math.Abs(volume.Value.Value - 0.3) < 0.01, "does not move");
            volume.SetValue(before);
            return $"{before:0.0} -> 0.3 -> {volume.Value.Value:0.0}";
        });
        Audit("Project (video)", "the video runs on the projector", () =>
        {
            Press(Find("ProjectFreePageButton"));
            projectionExpected = true;
            Wait(() => VideoSeconds().Position > 0, "no time", 10);
            Thread.Sleep(1500);
            using var first = ProjectorPicture();
            Thread.Sleep(1500);
            using var second = ProjectorPicture();
            var difference = Difference(first, second);
            Need(difference > 0.2, $"the projector's picture does not move ({difference:0.00})");
            return $"picture moves ({difference:0.0})";
        });
        var media = MediaFiles();
        PasteFile(@"E:\Cache\mf\media\hevc-long.mp4");
        Audit("Heavy video: the copy starts by itself", "progress bar for an iPhone (HEVC) video, original kept", () =>
        {
            Wait(() => CtlOrNull(FreeScope(), "Common_Cancel") is { IsOffscreen: false }, "no conversion for an iPhone (HEVC) video", 20);
            Screenshot($"f4-{auditLanguage}-converting");
            return "converting";
        });
        Audit("Cancel (optimise)", "stops the conversion", () =>
        {
            if (!WaitFor(() => CtlOrNull(FreeScope(), "Common_Cancel") is { IsOffscreen: false }, TimeSpan.FromSeconds(3)))
            {
                throw new NotShown("the conversion of the short test video was already finished");
            }

            Press(Ctl(FreeScope(), "Common_Cancel"));
            Wait(() => CtlOrNull(FreeScope(), "Common_Cancel") is null or { IsOffscreen: true }, "still converting", 15);
            return "stopped";
        });
        Audit("Optimise the video", "starts the conversion again after Cancel; the copy is then the one opened", () =>
        {
            Wait(() => TryFind("OptimizeVideoButton") is { IsOffscreen: false, IsEnabled: true }, "not offered after Cancel", 15);
            var mark = AppLogLength();
            Press(Find("OptimizeVideoButton"));
            WaitForAppLog(mark, ": done.", "the conversion did not finish", 120);
            Wait(() => TryFind("ProjectFreePageButton") is { IsEnabled: true }, "the copy cannot be projected", 15);
            Screenshot($"f4-{auditLanguage}-converted");
            return "converted";
        });
        Audit("Project (easy copy)", "the copy runs on the projector, with the numbers in the log", () =>
        {
            Press(Find("ProjectFreePageButton"));
            Wait(() => VideoSeconds().Position > 1, "no time", 10);
            var mark = AppLogLength();
            ProjectSomething();
            WaitForAppLog(mark, "Video on the projector:", "no numbers in the log", 15);
            return LastAppLog("Video on the projector:");
        });
        Log($"media before optimise: {media}, after: {MediaFiles()}");
        SelectTab("1");
    }

    private void AuditThemes()
    {
        auditWindow = "Backgrounds and themes";
        ProjectSomething();
        Press(Find("LiveBackgroundTheme"));
        var dialog = Dialog("ThemeEditor_Title");
        var gallery = () => dialog.FindFirstDescendant(cf => cf.ByAutomationId("ThemeGallery"));
        var count = () => gallery().FindAllChildren(cf => cf.ByControlType(ControlType.ListItem)).Length;
        string Preview(Action action) => Changes2(() => PreviewBelow(dialog, "FreePage_Preview"), action);
        AutomationElement Combo(int index) => dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.ComboBox)).Where(c => !c.IsOffscreen || c.BoundingRectangle.Height > 0).ElementAt(index);

        Audit("Theme in the gallery", "the preview shows it", () => Preview(() => PressIn(dialog, gallery().FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[2])));
        Audit("Background: Gradient", "gradient list and preview", () =>
        {
            PressIn(dialog, Ctl(dialog, "Theme_KindGradient"));
            Wait(() => Selected(Ctl(dialog, "Theme_KindGradient")), "not chosen");
            return Preview(() => PickCombo(Combo(0).AsComboBox(), (_, index) => index == 2));
        });
        Audit("Background: Colour", "colour list and preview", () =>
        {
            PressIn(dialog, Ctl(dialog, "Theme_KindColour"));
            Wait(() => Selected(Ctl(dialog, "Theme_KindColour")), "not chosen");
            return Preview(() => PickCombo(Combo(0).AsComboBox(), (_, index) => index == 3));
        });
        Audit("Motif list", "draws the motif in the preview", () => Preview(() => PickCombo(Combo(1).AsComboBox(), (_, index) => index == 1)));
        Audit("Motif: watermark", "large motif behind the text", () => ToPreviewPair(dialog, "Theme_MotifWatermark", "Theme_MotifCorners", Preview));
        Audit("Motif: corners", "motif in the corners", () => ToPreviewPair(dialog, "Theme_MotifCorners", "Theme_MotifWatermark", Preview));
        Audit("Font list", "changes the letters of the preview", () => Preview(() => PickCombo(Combo(2).AsComboBox(), (_, index) => index == 2)));
        Audit("Text colour list", "changes the colour of the letters", () => Preview(() => PickCombo(Combo(3).AsComboBox(), (_, index) => index == 3)));
        Audit("Margin slider", "changes the margins", () => Preview(() =>
        {
            var slider = dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Slider))[^1].Patterns.RangeValue.Pattern;
            slider.SetValue(slider.Value.Value > 12 ? 4 : 18);
        }));
        Audit("Background: Picture", "shows Choose a picture", () =>
        {
            PressIn(dialog, Ctl(dialog, "Theme_KindPicture"));
            Wait(() => CtlOrNull(dialog, "Theme_ChoosePicture") is { IsOffscreen: false }, "no button to choose a picture");
            return "shown";
        });
        Audit("Choose a picture", "opens the file window, the picture is in the preview", () => Preview(() =>
        {
            PressIn(dialog, Ctl(dialog, "Theme_ChoosePicture"));
            ChooseFile(@"E:\Cache\mf\media\picture.png");
        }));
        Audit("Dark/light slider", "darkens the picture", () => Preview(() => dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Slider))[0].Patterns.RangeValue.Pattern.SetValue(-0.8)));
        PressIn(dialog, Ctl(dialog, "Theme_KindColour"));
        PickCombo(Combo(0).AsComboBox(), (_, index) => index == 0);
        PickCombo(Combo(3).AsComboBox(), (_, index) => index == 0);
        var before = count();
        Audit("Save as new", "one theme more in the gallery", () =>
        {
            PressIn(dialog, Ctl(dialog, "Theme_SaveAsNew"));
            Wait(() => count() == before + 1, $"still {before} themes");
            return $"{before} -> {count()}";
        });
        Audit("Save", "saves the change, no new theme", () =>
        {
            var name = dialog.FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit)).AsTextBox();
            var text = $"Audit {auditLanguage}";
            name.Patterns.Value.Pattern.SetValue(text);
            PressIn(dialog, Ctl(dialog, "Theme_Save"));
            var file = Path.Combine(AppDirectory, "user-content", "themes", "themes.json");
            Wait(() => File.Exists(file) && File.ReadAllText(file).Contains(text, StringComparison.Ordinal), "not saved on disk");
            Need(count() == before + 1, "another theme was created");
            return text;
        });
        Audit("Use for sermons, Bible and songs", "the projector takes the theme", () =>
        {
            PressIn(dialog, gallery().FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[4]);
            Thread.Sleep(400);
            var mark = AppLogLength();
            var result = ChangesPicture(() => PressIn(dialog, Ctl(dialog, "Theme_UseForLibrary")));
            WaitForAppLog(mark, "Theme for sermons, Bible and songs", "not applied");
            return result;
        });
        Audit("Box: also for sermons, Bible and songs", "off: the projector goes back to the default", () =>
        {
            var box = dialog.FindFirstDescendant(cf => cf.ByAutomationId("ApplyToLibraryBox"));
            Need(box.Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.On, "not ticked after Use");
            return ChangesPicture(() => PressIn(dialog, box));
        });
        Audit("Delete", "asks, then removes the theme", () =>
        {
            var mine = gallery().FindAllChildren(cf => cf.ByControlType(ControlType.ListItem)).Last();
            PressIn(dialog, mine);
            Thread.Sleep(300);
            PressIn(dialog, Ctl(dialog, "Theme_Delete"));
            Answer("ThemeEditor_Title", yes: true);
            Wait(() => count() == before, $"{count()} themes, expected {before}");
            return $"{before + 1} -> {count()}";
        });
        Audit("Close", "closes the window", () =>
        {
            PressIn(dialog, Ctl(dialog, "Theme_Close"));
            WaitClosed("ThemeEditor_Title");
            return "closed";
        });
        Press(Find("LiveBackgroundBlack"));
    }

    private static string ToPreviewPair(AutomationElement dialog, string wanted, string other, Func<Action, string> preview)
    {
        // Start from the other one, so the click really changes something.
        Ctl(dialog, other).Patterns.SelectionItem.Pattern.Select();
        Thread.Sleep(400);
        return preview(() => PressIn(dialog, Ctl(dialog, wanted)));
    }

    private void AuditSettings(LanguageCase language)
    {
        auditWindow = "Settings";
        ProjectSomething();
        AutomationElement dialog = window!;
        Audit("Settings button (main window)", "opens Settings", () =>
        {
            Press(Find("SettingsButton"));
            dialog = Dialog("Settings_Title");
            return "open";
        });
        AutomationElement Box(string id) => dialog.FindFirstDescendant(cf => cf.ByAutomationId(id)) ?? throw new StepFailure($"{id} not found");
        Audit("Language", "menus change at once, choice saved", () =>
        {
            var other = Cases[language.Code == "fr" ? "en" : "fr"];
            PickCombo(Box("SettingsLanguageBox").AsComboBox(), text => text == other.NativeName);
            Wait(() => ShownLanguage() == other.NativeName && ReadSetting("ui-language.txt").Trim() == other.Code, $"still {ShownLanguage()}");
            PickCombo(Box("SettingsLanguageBox").AsComboBox(), text => text == language.NativeName);
            Wait(() => ShownLanguage() == language.NativeName && ReadSetting("ui-language.txt").Trim() == language.Code, $"did not come back ({ShownLanguage()})");
            return $"{language.NativeName} -> {other.NativeName} -> {language.NativeName}";
        });
        Audit("Projector screen list", "changes the screen, choice saved", () =>
        {
            var combo = Box("SettingsProjectorBox").AsComboBox();
            var names = ComboTexts(combo);
            var before = ReadSetting("projection-display.txt");
            PickCombo(combo, (_, index) => index == names.Count - 1);
            Wait(() => ReadSetting("projection-display.txt") != before, "the choice was not saved");
            PickCombo(combo, (_, index) => index == 0);
            return string.Join(" / ", names);
        });
        Audit("Test the projector", "shows a test picture, again closes nothing else", () => TestScreen(dialog));
        Audit("Default size list", "changes the projector's text, choice saved", () =>
        {
            var combo = Box("SettingsSizeBox").AsComboBox();
            var names = ComboTexts(combo);
            var result = ChangesPicture(() => PickCombo(combo, (_, index) => index == 0));
            Need(ReadSetting("projection-size.txt").Length > 0, "the choice was not saved");
            PickCombo(combo, (_, index) => index == names.Count - 1);
            return $"{string.Join(" / ", names)}; {result}; saved '{ReadSetting("projection-size.txt").Trim()}'";
        });
        Audit("Choose the logo", "opens the file window, logo saved", () =>
        {
            PressIn(dialog, Ctl(dialog, "Logo_Choose"));
            ChooseFile(@"E:\Cache\mf\media\picture.png");
            Wait(() => ReadSetting("church-logo.txt").Length > 0, "the logo was not saved");
            return ReadSetting("church-logo.txt").Trim();
        });
        Audit("Remove the logo", "the logo is forgotten", () =>
        {
            PressIn(dialog, Ctl(dialog, "Logo_Remove"));
            Wait(() => ReadSetting("church-logo.txt").Length == 0, "the logo is still saved");
            return "removed";
        });
        Audit("Light theme", "light window, choice saved", () =>
        {
            var before = Average(PictureOf(dialog));
            var box = Ctl(dialog, "Theme_Light");
            PressIn(dialog, box);
            Wait(() => Math.Abs(Average(PictureOf(dialog)) - before) > 60, "the window keeps its colours");
            var saved = ReadSetting("ui-theme.txt").Trim();
            PressIn(dialog, box);
            Wait(() => Math.Abs(Average(PictureOf(dialog)) - before) < 30, "the dark colours did not come back");
            return $"saved '{saved}' then '{ReadSetting("ui-theme.txt").Trim()}'";
        });
        Audit("Themes…", "opens Backgrounds and themes", () =>
        {
            PressIn(dialog, Ctl(dialog, "Admin_Themes"));
            var themes = Dialog("ThemeEditor_Title");
            PressIn(themes, Ctl(themes, "Theme_Close"));
            WaitClosed("ThemeEditor_Title");
            return "window opened and closed";
        });
        Audit("Close", "closes Settings", () =>
        {
            PressIn(dialog, Box("SettingsCloseButton"));
            WaitClosed("Settings_Title");
            return "closed";
        });
    }

    private void AuditAdministration(LanguageCase language)
    {
        auditWindow = "Administration, PIN";
        ProjectSomething();
        void OpenSettings()
        {
            Press(Find("SettingsButton"));
            var settings = Dialog("Settings_Title");
            PressIn(settings, settings.FindFirstDescendant(cf => cf.ByAutomationId("SettingsAdministrationButton")));
        }

        AutomationElement PinBox(string id = "AdminPinBox")
        {
            AutomationElement? box = null;
            Wait(() => (box = AppWindows().Select(w => w.FindFirstDescendant(cf => cf.ByAutomationId(id))).FirstOrDefault(found => found is { IsOffscreen: false })) is not null, "no PIN window");
            return box!;
        }

        bool PinOpen() => AppWindows().Any(w => w.Properties.NativeWindowHandle.ValueOrDefault != window!.Properties.NativeWindowHandle.ValueOrDefault && w.FindFirstDescendant(cf => cf.ByAutomationId("AdminPinBox")) is not null);
        AutomationElement PinWindow() => PinBox().Parent;
        void TypePin(string id, string pin)
        {
            PinBox(id).Focus();
            Keyboard.Type(pin);
        }

        Audit("Administration… (Settings)", "asks for the PIN, never opens without it", () =>
        {
            OpenSettings();
            PinBox();
            Need(!AppWindows().Any(w => CtlOrNull(w, "Admin_BackupDatabaseTooltip") is not null), "the administration opened without a PIN");
            return "PIN asked";
        });
        Audit("Cancel (PIN)", "back to Settings, administration closed", () =>
        {
            Press2(Ctl(PinWindow(), "Common_Cancel"));
            Wait(() => !PinOpen(), "the PIN window stays");
            Need(DialogOrNull("Admin_Title") is null, "the administration opened");
            return "closed";
        });
        Audit("OK (first PIN)", "keeps the new PIN, opens the administration", () =>
        {
            var settings = Dialog("Settings_Title");
            PressIn(settings, settings.FindFirstDescendant(cf => cf.ByAutomationId("SettingsAdministrationButton")));
            TypePin("AdminPinBox", Pin);
            TypePin("AdminPinConfirmBox", Pin);
            Press2(Ctl(PinWindow(), "Pin_Ok"));
            Dialog("Admin_Title");
            Need(ReadSetting("admin-pin.txt").StartsWith("v1:", StringComparison.Ordinal) && !ReadSetting("admin-pin.txt").Contains(Pin, StringComparison.Ordinal), "the PIN was not saved as a hash");
            return "PIN kept (hash only), administration open";
        });
        var admin = Dialog("Admin_Title");
        Audit("Close (administration)", "closes it", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_CloseTooltip"));
            WaitClosed("Admin_Title");
            return "closed";
        });
        Audit("OK with a wrong PIN", "refused with a message", () =>
        {
            Foreground();
            Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.KEY_A);
            TypePin("AdminPinBox", "1111");
            Press2(Ctl(PinWindow(), "Pin_Ok"));
            Thread.Sleep(700);
            // In French the PIN window and the administration have the same title.
            Need(PinOpen() && !AppWindows().Any(w => CtlOrNull(w, "Admin_BackupDatabaseTooltip") is not null), "a wrong PIN opened the administration");
            Need(ItemText(PinWindow()).Contains(T("Pin_Wrong"), StringComparison.Ordinal), "no message");
            return T("Pin_Wrong");
        });
        TypePin("AdminPinBox", Pin);
        Keyboard.Type(VirtualKeyShort.RETURN);

        auditWindow = "Administration";
        admin = AdminWindow();
        Audit("Screen list", "changes the screen, choice saved", () =>
        {
            var combo = admin.FindFirstDescendant(cf => cf.ByControlType(ControlType.ComboBox)).AsComboBox();
            var names = ComboTexts(combo);
            PickCombo(combo, (_, index) => index == names.Count - 1);
            var first = ReadSetting("projection-display.txt");
            PickCombo(combo, (_, index) => index == 0);
            Wait(() => ReadSetting("projection-display.txt") != first, "the choice was not saved");
            return string.Join(" / ", names);
        });
        Audit("Test the projector", "shows a test picture", () => TestScreen(admin));
        Audit("Projection preview", "opens the preview window", () =>
        {
            var button = Ctl(admin, "Admin_OpenProjectionPreviewTooltip");
            Need(button.IsEnabled, "grey although a paragraph is selected");
            var before = ProjectionWindows();
            PressIn(admin, button);
            Thread.Sleep(1200);
            var after = ProjectionWindows();
            Need(after > 0, "no projection window");
            return $"projection windows {before} -> {after}";
        });
        Audit("Refresh the screens", "reads the list of screens again", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_RefreshDisplaysTooltip"));
            Thread.Sleep(500);
            var names = ComboTexts(admin.FindFirstDescendant(cf => cf.ByControlType(ControlType.ComboBox)).AsComboBox());
            Need(names.Count > 1, "the list is empty");
            return string.Join(" / ", names);
        });
        Audit("Themes", "opens Backgrounds and themes", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_Themes"));
            var themes = Dialog("ThemeEditor_Title");
            PressIn(themes, Ctl(themes, "Theme_Close"));
            WaitClosed("ThemeEditor_Title");
            return "window opened and closed";
        });
        Audit("Choose the logo", "opens the file window, logo saved", () =>
        {
            PressIn(admin, Ctl(admin, "Logo_Choose"));
            ChooseFile(@"E:\Cache\mf\media\picture.png");
            Wait(() => ReadSetting("church-logo.txt").Length > 0, "the logo was not saved");
            return ReadSetting("church-logo.txt").Trim();
        });
        Audit("Remove the logo", "the logo is forgotten", () =>
        {
            PressIn(admin, Ctl(admin, "Logo_Remove"));
            Wait(() => ReadSetting("church-logo.txt").Length == 0, "the logo is still saved");
            return "removed";
        });
        AuditImports(admin);
        AuditMaintenance(admin);
        Audit("Change the PIN", "the new PIN replaces the old one", () =>
        {
            var before = ReadSetting("admin-pin.txt");
            PressIn(admin, admin.FindFirstDescendant(cf => cf.ByAutomationId("AdminChangePinButton")));
            TypePin("AdminPinBox", "9751");
            TypePin("AdminPinConfirmBox", "9751");
            Press2(Ctl(PinWindow(), "Pin_Ok"));
            Wait(() => ReadSetting("admin-pin.txt") != before && !PinOpen(), "the PIN did not change");
            return "changed";
        });
        Audit("One-time cleanup tools", "no longer offered", () =>
        {
            Need(CtlOrNull(admin, "Admin_AdvancedCleanup") is null, "still there");
            return "gone";
        });
        PressIn(admin, Ctl(admin, "Admin_CloseTooltip"));
        WaitClosed("Admin_Title");
    }

    private void AuditImports(AutomationElement admin)
    {
        Audit("Library import", "opens the import window", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_OpenLibraryImportTooltip"));
            Dialog("LibraryImport_Title");
            return "open";
        });
        auditWindow = "Administration, Library import";
        var import = Dialog("LibraryImport_Title");
        Audit("Kind list", "sermons or songs", () =>
        {
            var combo = import.FindFirstDescendant(cf => cf.ByAutomationId("ContentTypeBox")).AsComboBox();
            var names = ComboTexts(combo);
            PickCombo(combo, (_, index) => index == 1);
            Need(names.Contains(T("LibraryImport_AdditionalSongs")), $"not in the menu language: {string.Join(" / ", names)}");
            return string.Join(" / ", names);
        });
        Audit("Choose files", "reads the chosen song file", () =>
        {
            var song = Path.Combine(options.Out, "Audit song.txt");
            File.WriteAllText(song, "Audit song\r\n\r\nVerse 1\r\nThis file is only a test of the import window\r\nand it is never imported\r\n");
            PressIn(import, Ctl(import, "LibraryImport_BrowseFilesTooltip"));
            ChooseFile(song);
            Wait(() => ItemText(import).Contains("Audit song", StringComparison.Ordinal), "the file is not in the list", 10);
            return "file listed";
        });
        Audit("Choose a folder", "opens the folder window", () =>
        {
            PressIn(import, Ctl(import, "LibraryImport_BrowseFolderTooltip"));
            return CancelNative();
        });
        Audit("Import the selection", "without a ticked file: a message, nothing imported", () =>
        {
            var box = import.FindFirstDescendant(cf => cf.ByControlType(ControlType.DataGrid))?.FindFirstDescendant(cf => cf.ByControlType(ControlType.CheckBox));
            if (box?.Patterns.Toggle.PatternOrDefault?.ToggleState.Value == ToggleState.On)
            {
                Press2(box);
                Thread.Sleep(200);
                if (box.Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.On)
                {
                    Press2(box);
                }
            }

            PressIn(import, Ctl(import, "LibraryImport_ImportSelectedTooltip"));
            return CloseBox();
        });
        Audit("Close", "closes the window", () =>
        {
            PressIn(import, Ctl(import, "Common_Close"));
            WaitClosed("LibraryImport_Title");
            return "closed";
        });

        auditWindow = "Administration";
        Audit("Manage the sources", "opens the list of sources", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_ManageSourcesTooltip"));
            Dialog("ManageSources_Title");
            return "open";
        });
        auditWindow = "Administration, Sources";
        var sources = Dialog("ManageSources_Title");
        Audit("Source in the list", "shows its details", () =>
        {
            var items = sources.FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem));
            Need(items.Length > 0, "no source");
            PressIn(sources, items[0]);
            return $"{items.Length} sources";
        });
        Audit("Show the test sources", "ticks and unticks", () =>
        {
            var box = Ctl(sources, "ManageSources_ShowTestSources");
            PressIn(sources, box);
            Wait(() => box.Patterns.Toggle.Pattern.ToggleState.Value == ToggleState.On, "not ticked");
            PressIn(sources, box);
            return "both ways";
        });
        Audit("Import", "looks at the source's folder, writes nothing without confirmation", () =>
        {
            PressIn(sources, Ctl(sources, "Common_Import"));
            return CloseBox(8, "ImportPreview_Title");
        });
        Audit("Repair the information", "asks or reports, no text changed", () =>
        {
            PressIn(sources, Ctl(sources, "ManageSources_RepairMetadata"));
            return CloseBox(20, optional: true);
        });
        Audit("Add a source", "opens the form", () =>
        {
            PressIn(sources, Ctl(sources, "ManageSources_AddSource"));
            var form = Dialog("AddSource_Title");
            PressIn(form, Ctl(form, "Common_Cancel"));
            WaitClosed("AddSource_Title");
            return "opened and cancelled";
        });
        Audit("Close", "closes the window", () =>
        {
            PressIn(sources, Ctl(sources, "Common_Close"));
            WaitClosed("ManageSources_Title");
            return "closed";
        });

        auditWindow = "Administration";
        Audit("Add a sermon source", "opens the form", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_AddSermonSourceTooltip"));
            Dialog("AddSource_Title");
            return "open";
        });
        auditWindow = "Administration, Add a source";
        var add = Dialog("AddSource_Title");
        Audit("Browse", "opens the folder window", () =>
        {
            PressIn(add, Ctl(add, "Common_Browse"));
            return CancelNative();
        });
        Audit("Save the source", "an empty form is refused with a message", () =>
        {
            PressIn(add, Ctl(add, "AddSource_Save"));
            Wait(() => ItemText(add).Contains(T("AddSource_NameRequired"), StringComparison.Ordinal), "no message in the menu language");
            return T("AddSource_NameRequired");
        });
        Audit("Cancel", "closes the form, nothing saved", () =>
        {
            PressIn(add, Ctl(add, "Common_Cancel"));
            WaitClosed("AddSource_Title");
            return "closed";
        });

        auditWindow = "Administration";
        Audit("Import the selected source", "looks at the source's folder, writes nothing without confirmation", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_ImportSelectedSourceTooltip"));
            return CloseBox(8, "ImportPreview_Title");
        });
        Audit("Import a Bible", "opens the form", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_ImportBibleTooltip"));
            Dialog("ImportBible_Title");
            return "open";
        });
        auditWindow = "Administration, Import a Bible";
        var bible = Dialog("ImportBible_Title");
        var csv = Path.Combine(options.Out, "audit-bible.csv");
        File.WriteAllText(csv, "Book,Chapter,Verse,Text\r\nGenesis,1,1,Audit test line that is never imported\r\n");
        Audit("Browse", "opens the file window", () =>
        {
            PressIn(bible, Ctl(bible, "Common_Browse"));
            ChooseFile(csv);
            Wait(() => bible.FindFirstDescendant(cf => cf.ByAutomationId("FilePathBox")).AsTextBox().Text.Contains("audit-bible", StringComparison.Ordinal), "the file is not in the box");
            return "file chosen";
        });
        Audit("Preview", "counts the verses of the file", () =>
        {
            PressIn(bible, Ctl(bible, "Common_Preview"));
            Wait(() => bible.FindFirstDescendant(cf => cf.ByAutomationId("PreviewVerseCountText"))?.Name is { } n && n != "0" || NativeDialog() != IntPtr.Zero, "no count");
            return NativeDialog() != IntPtr.Zero ? "message: " + CloseBox() : $"{bible.FindFirstDescendant(cf => cf.ByAutomationId("PreviewVerseCountText")).Name} verse(s)";
        });
        Audit("Start the import", "only possible after a clean preview (not pressed: it would add a Bible)", () =>
        {
            var start = Ctl(bible, "ImportBible_StartImport");
            return start.IsEnabled ? "active after the preview" : "grey without a clean preview";
        });
        Audit("Cancel", "closes, nothing imported", () =>
        {
            PressIn(bible, Ctl(bible, "Common_Cancel"));
            WaitClosed("ImportBible_Title");
            return "closed";
        });
        auditWindow = "Administration";
    }

    private void AuditMaintenance(AutomationElement admin)
    {
        Audit("Repair the information of the source", "asks or reports, no text changed", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_RepairMetadataTooltip"));
            return CloseBox(20, optional: true);
        });
        Audit("Rebuild the search index", "asks first; No changes nothing", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_RebuildIndexTooltip"));
            Answer("Confirm_RebuildIndexTitle", yes: false);
            return "asked, answered No";
        });
        Audit("Verify the library", "shows the report", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_VerifyProductionDataTooltip"));
            var report = Dialog("Verify_Title", 60);
            var lines = ItemText(report);
            PressIn(report, Ctl(report, "Common_Close"));
            WaitClosed("Verify_Title");
            return Shorten(lines);
        });
        var backup = Path.Combine(options.Out, $"audit-{auditLanguage}.db");
        File.Delete(backup);
        Audit("Back up", "writes a complete copy of the library", () =>
        {
            Wait(() => Ctl(admin, "Admin_BackupDatabaseTooltip").IsEnabled, "grey", 20);
            PressIn(admin, Ctl(admin, "Admin_BackupDatabaseTooltip"));
            ChooseFile(backup);
            var text = CloseBox(180);
            var size = new FileInfo(backup).Length;
            Need(size > 1_000_000_000, $"only {size:N0} bytes");
            return $"{size / 1048576:N0} MB; {text}";
        });
        Audit("Open the backup folder", "opens the folder in Windows", () =>
        {
            Wait(() => Ctl(admin, "Admin_OpenBackupFolderTooltip").IsEnabled, "grey after a backup", 10);
            var folder = new DirectoryInfo(options.Out).Name;
            PressIn(admin, Ctl(admin, "Admin_OpenBackupFolderTooltip"));
            var explorer = IntPtr.Zero;
            Wait(() => (explorer = ExplorerWindow(folder)) != IntPtr.Zero, "no Windows folder opened", 15);
            AuditNative.PostMessage(explorer, AuditNative.WmClose, IntPtr.Zero, IntPtr.Zero);
            return folder;
        });
        Audit("Restore", "puts the copy back; the library still answers", () =>
        {
            PressIn(admin, Ctl(admin, "Admin_RestoreDatabaseTooltip"));
            ChooseFile(backup);
            Answer("Confirm_RestoreDatabaseTitle", yes: true);
            return CloseBox(240);
        });
        File.Delete(backup);
    }

    private void AuditKeys(AcceptanceCase data)
    {
        auditWindow = "Shortcuts, main window";
        (string Digit, string Tab)[] digits = [("2", "BibleTab"), ("3", "SongsTab"), ("4", "FavoritesTab"), ("5", "HistoryTab"), ("6", "FreePageTab"), ("1", "SermonsTab")];
        foreach (var (digit, tab) in digits)
        {
            Audit($"Ctrl+{digit}", "opens its tab", () =>
            {
                SelectTab(digit);
                Wait(() => IsChecked(tab), $"{tab} is not open");
                return tab;
            });
        }

        LeaveSermon();
        OpenByCodeForAudit(data.LongCode);
        SelectParagraph(2);
        Audit("Ctrl+P", "projects", () =>
        {
            Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_P);
            Wait(() => ProjectionText().Length > 20, "nothing on the projector", 10);
            projectionExpected = true;
            return Shorten(ProjectionText());
        });
        Audit("Ctrl+C", "copies the paragraph", () =>
        {
            SetClipboard("empty");
            Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_C);
            Wait(() => GetClipboard().Length > 20, "the clipboard did not change");
            return Shorten(GetClipboard());
        });
        foreach (var (name, key) in new[]
        {
            ("→", VirtualKeyShort.RIGHT), ("←", VirtualKeyShort.LEFT),
            ("Page Down", VirtualKeyShort.NEXT), ("Page Up", VirtualKeyShort.PRIOR), ("Space", VirtualKeyShort.SPACE),
        })
        {
            Audit(name, "moves the projector", () => Changes(ProjectionText, () => Type(key)));
        }

        foreach (var (name, key) in new[] { ("↓", VirtualKeyShort.DOWN), ("↑", VirtualKeyShort.UP) })
        {
            Audit(name + " in a list", "moves the chosen line; the projector waits for Enter", () =>
            {
                var projected = ProjectionText();
                var result = Changes(SelectedParagraph, () => Type(key));
                Need(ProjectionText() == projected, "the projector changed");
                return result;
            });
        }

        Audit("Ctrl+−", "smaller text", () => ChangesPicture(() => Type(VirtualKeyShort.CONTROL, VirtualKeyShort.SUBTRACT)));
        Audit("Ctrl+0", "best size", () => ChangesPicture(() => Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_0)));
        Type(VirtualKeyShort.CONTROL, VirtualKeyShort.SUBTRACT);
        Type(VirtualKeyShort.CONTROL, VirtualKeyShort.SUBTRACT);
        Thread.Sleep(600);
        Audit("Ctrl++", "larger text", () => ChangesPicture(() => Type(VirtualKeyShort.CONTROL, VirtualKeyShort.ADD)));
        Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_0);
        Audit("B", "black screen, B again brings the text back", () =>
        {
            Type(VirtualKeyShort.KEY_B);
            Wait(() => Brightness() < 1, "not black");
            Type(VirtualKeyShort.KEY_B);
            Wait(() => Brightness() >= 1, "the text did not come back");
            return "both ways";
        });
        Audit("L", "logo screen, L again brings the text back", () =>
        {
            var mark = AppLogLength();
            Type(VirtualKeyShort.KEY_L);
            WaitForAppLog(mark, "Projector overlay: Logo", "no logo screen");
            Type(VirtualKeyShort.KEY_L);
            WaitForAppLog(mark, "Projector overlay: None", "the text did not come back");
            return "both ways";
        });
        Audit("Esc on a black screen", "brings the text back", () =>
        {
            Type(VirtualKeyShort.KEY_B);
            Wait(() => Brightness() < 1, "not black");
            Type(VirtualKeyShort.ESCAPE);
            Wait(() => Brightness() >= 1, "still black");
            Need(ProjectionWindow() is not null, "the projection closed");
            return "text back";
        });
        Audit("Ctrl+F in a sermon", "find box of the sermon", () =>
        {
            Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
            Wait(() => TryFind("SermonWithinSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true, "the find box did not get the keyboard");
            return "ready";
        });
        Keyboard.Type(data.FindWord);
        Wait(() => FindStatus().Contains('§'), "no match");
        Audit("↓ in the find box", "next paragraph found", () => Changes(FindStatus, () => Type(VirtualKeyShort.DOWN)));
        Audit("↑ in the find box", "paragraph before", () => Changes(FindStatus, () => Type(VirtualKeyShort.UP)));
        Type(VirtualKeyShort.DOWN);
        Audit("Shift+Enter in the find box", "paragraph before", () => Changes(FindStatus, () => Type(VirtualKeyShort.SHIFT, VirtualKeyShort.RETURN)));
        Type(VirtualKeyShort.DOWN);
        Thread.Sleep(300);
        Type(VirtualKeyShort.DOWN);
        Thread.Sleep(300);
        Audit("Enter in the find box", "projects the paragraph found", () => Changes(ProjectionText, () => Type(VirtualKeyShort.RETURN)));
        Audit("Esc in the find box", "empties it", () =>
        {
            Find("SermonWithinSearchBox").Focus();
            Type(VirtualKeyShort.ESCAPE);
            Wait(() => ValueOf("SermonWithinSearchBox").Length == 0, "keeps its text");
            return "empty";
        });
        Audit("Enter on a paragraph", "projects it", () => Changes(ProjectionText, () =>
        {
            SelectParagraph(1, different: true);
            Type(VirtualKeyShort.RETURN);
        }));
        Audit("Esc in an open sermon", "back to the results, the projection stays", () =>
        {
            Type(VirtualKeyShort.ESCAPE);
            Wait(() => TryFind("SermonResultsList") is { IsOffscreen: false }, "the results did not come back");
            Need(ProjectionWindow() is not null, "the projection closed");
            return "results shown";
        });
        Audit("Enter in the search box", "searches at once", () =>
        {
            SearchAndWait(data.ShortCode);
            return Shorten(FirstItemsText("SermonResultsList", 1));
        });
        Audit("Ctrl+F in Bible (no chapter)", "cursor in the Bible search", () =>
        {
            SelectTab("2");
            ClearBox("BibleSearchBox");
            Find("LibraryTabs").Focus();
            Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
            Wait(() => TryFind("BibleSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true || TryFind("BibleFindBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true, "no search box got the keyboard");
            return "ready";
        });
        Audit("Enter, Enter in the Bible search", "shows the best verse, then projects it", () =>
        {
            ClearBox("BibleSearchBox");
            TypeBible(data.BiblePhrases[^1]);
            var before = ProjectionText();
            Type(VirtualKeyShort.RETURN);
            Thread.Sleep(900);
            Type(VirtualKeyShort.RETURN);
            Wait(() => ProjectionText() is { Length: > 10 } now && now != before, "the projector did not change");
            return Shorten(ProjectionText());
        });
        Audit("Ctrl+F in Songs", "cursor in the song search", () =>
        {
            SelectTab("3");
            Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_F);
            Wait(() => TryFind("SongSearchBox")?.Properties.HasKeyboardFocus.ValueOrDefault == true, "no keyboard in the song search");
            return "ready";
        });
        Audit("Ctrl+V on the free page", "pastes the copied picture", () =>
        {
            SelectTab("6");
            var before = MediaCount();
            OnSta(() => System.Windows.Forms.Clipboard.SetImage(Checkers()));
            Find("LibraryTabs").Focus();
            Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_V);
            Wait(() => MediaCount() > before, "nothing pasted");
            return "pasted";
        });
        Audit("Ctrl+Shift+A", "asks for the administration PIN", () =>
        {
            Type(VirtualKeyShort.CONTROL, VirtualKeyShort.SHIFT, VirtualKeyShort.KEY_A);
            AutomationElement? PinBox() => AppWindows().Select(w => w.FindFirstDescendant(cf => cf.ByAutomationId("AdminPinBox"))).FirstOrDefault(found => found is not null);
            Wait(() => PinBox() is not null, "no PIN asked");
            Need(!AppWindows().Any(w => CtlOrNull(w, "Admin_BackupDatabaseTooltip") is not null), "the administration opened without a PIN");
            PinBox()!.Focus();
            Keyboard.Type(VirtualKeyShort.ESCAPE);
            Wait(() => PinBox() is null, "Esc does not close it");
            return "PIN asked, Esc closes";
        });
        SelectTab("1");
    }

    private void AuditProjectorKeys(AcceptanceCase data)
    {
        auditWindow = "Shortcuts, projector window";
        OpenByCodeForAudit(data.LongCode); // the arrows move inside an open sermon, not in a list of results
        ProjectSomething();
        var projector = ProjectionWindow() ?? throw new StepFailure("no projection window");
        var handle = projector.Properties.NativeWindowHandle.ValueOrDefault;
        void Key(params VirtualKeyShort[] keys)
        {
            AuditNative.Activate(handle);
            Thread.Sleep(200);
            Need(NativeMethods.GetForegroundWindow() == handle, "the projector window did not take the keyboard");
            if (keys.Length == 1)
            {
                Keyboard.Type(keys[0]);
            }
            else
            {
                Keyboard.TypeSimultaneously(keys);
            }
        }

        foreach (var (name, key) in new[] { ("→", VirtualKeyShort.RIGHT), ("←", VirtualKeyShort.LEFT), ("↓", VirtualKeyShort.DOWN), ("↑", VirtualKeyShort.UP), ("Space", VirtualKeyShort.SPACE), ("Backspace", VirtualKeyShort.BACK), ("Page Down", VirtualKeyShort.NEXT), ("Page Up", VirtualKeyShort.PRIOR) })
        {
            Audit(name, "moves the text", () => Changes(ProjectionText, () => Key(key)));
        }

        Audit("Ctrl+−", "smaller text", () => ChangesPicture(() => Key(VirtualKeyShort.CONTROL, VirtualKeyShort.SUBTRACT)));
        Audit("Ctrl+0", "best size", () => ChangesPicture(() => Key(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_0)));
        Audit("B", "black, and back", () =>
        {
            Key(VirtualKeyShort.KEY_B);
            Wait(() => Brightness() < 1, "not black");
            Key(VirtualKeyShort.KEY_B);
            Wait(() => Brightness() >= 1, "the text did not come back");
            return "both ways";
        });
        Audit("L", "logo, and back", () =>
        {
            var mark = AppLogLength();
            Key(VirtualKeyShort.KEY_L);
            WaitForAppLog(mark, "Projector overlay: Logo", "no logo screen");
            Key(VirtualKeyShort.KEY_L);
            WaitForAppLog(mark, "Projector overlay: None", "the text did not come back");
            return "both ways";
        });
        Audit("Esc", "closes the projection", () =>
        {
            projectionExpected = false;
            Key(VirtualKeyShort.ESCAPE);
            Wait(() => ProjectionWindow() is null, "still open");
            return "closed";
        });
        Audit("Esc in the main window", "closes the projection when nothing else uses it", () =>
        {
            SelectTab("1");
            LeaveSermon();
            ProjectSomething();
            LeaveSermon();
            projectionExpected = false;
            Find("LibraryTabs").Focus();
            for (var i = 0; i < 3 && ProjectionWindow() is not null; i++)
            {
                Type(VirtualKeyShort.ESCAPE);
                Thread.Sleep(500);
            }

            Need(ProjectionWindow() is null, "still open");
            return "closed";
        });
    }

    // ---------- small actions ----------

    private void SearchAndWait(string query) => SearchSermon(query, "audit-search");

    private void OpenByCodeForAudit(string code)
    {
        SelectTab("1");
        LeaveSermon();
        OpenByCode(code, "audit-open");
    }

    private void LeaveSermon()
    {
        if (CtlOrNull(window!, "Sermon_Back") is { IsOffscreen: false, IsEnabled: true } back)
        {
            Press(back);
            Thread.Sleep(300);
        }
    }

    private void ProjectSomething()
    {
        SelectTab("1");
        if (ItemCount("ParagraphResultsList") == 0)
        {
            OpenByCodeForAudit(Acceptance[auditLanguage].LongCode);
        }

        SelectParagraph(2);
        Type(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_P);
        Wait(() => ProjectionText().Length > 5, "the projection did not open", 10);
        projectionExpected = true;
        Thread.Sleep(400);
    }

    private string OpenWith(Func<AutomationElement> button)
    {
        var mark = AppLogLength();
        Press(button());
        WaitForAppLog(mark, "Sermon opened:", "the sermon did not open");
        return LastLogLine(mark, "Sermon opened:") is { Length: > 0 } line ? line[(line.IndexOf("Sermon opened:", StringComparison.Ordinal) + 15)..] : "open";
    }

    private void SelectParagraph(int index, bool different = false)
    {
        var items = Find("ParagraphResultsList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem));
        var item = items[Math.Min(index, items.Length - 1)];
        if (different && item.Patterns.SelectionItem.Pattern.IsSelected.Value)
        {
            item = items[0];
        }

        item.Patterns.SelectionItem.Pattern.Select();
        Thread.Sleep(250);
        item.Focus();
    }

    private void AddToFavorites(string list)
    {
        Press(Find("FavoriteToggleButton"));
        Thread.Sleep(700);
        SelectTab("4");
        if (!WaitFor(() => ItemCount(list) > 0, TimeSpan.FromSeconds(3)))
        {
            throw new StepFailure("not in Favorites");
        }
    }

    private string Removes(string list)
    {
        var before = ItemCount(list);
        Press(Ctl(Find(list), "Tip_RemoveFavorite"));
        Wait(() => ItemCount(list) == before - 1, $"still {before}");
        return $"{before} -> {ItemCount(list)}";
    }

    private void TypeBible(string text)
    {
        var box = Find("BibleSearchBox");
        Foreground();
        box.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type(text);
        Thread.Sleep(900);
    }

    private void ClearBox(string id)
    {
        Find(id).Patterns.Value.Pattern.SetValue("");
        Thread.Sleep(500);
    }

    private string ValueOf(string id) => TryFind(id)?.Patterns.Value.PatternOrDefault?.Value.Value ?? "";

    private string FindStatus()
    {
        var parent = TryFind("SermonWithinSearchBox")?.Parent;
        return parent is null ? "" : string.Join(" ", window!.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).Select(t => t.Name).Where(name => name.Contains('§') && name.Contains(':')));
    }

    private string SelectedParagraph()
    {
        var selected = Find("ParagraphResultsList").Patterns.Selection.Pattern.Selection.Value;
        return selected.Length == 0 ? "" : ItemText(selected[0]);
    }

    private string SelectedVerse()
    {
        var selected = Find("BibleNavigationList").Patterns.Selection.Pattern.Selection.Value;
        return selected.Length == 0 ? "" : ItemText(selected[0]);
    }

    private double ScrollExtent(string id) => Find(id).Patterns.Scroll.Pattern.VerticalViewSize.Value;

    private AutomationElement FreeScope() => window!;

    private int MediaCount() => MediaFiles();

    private int MediaFiles()
    {
        var folder = Path.Combine(AppDirectory, "user-content");
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Count() : 0;
    }

    private string ReadSetting(string file)
    {
        try
        {
            var path = Path.Combine(AppDirectory, "settings", file);
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
        catch (IOException)
        {
            return "";
        }
    }

    private string SettingHint(string file) => ReadSetting(file).Length > 0 ? $"saved in {file}" : $"{file} not written";

    private string TestScreen(AutomationElement dialog)
    {
        var before = ProjectionWindows();
        PressIn(dialog, Ctl(dialog, "Admin_TestProjectionTooltip"));
        Thread.Sleep(1500);
        var windows = AppWindows().Where(IsProjectionWindow).ToList();
        Need(windows.Count > 0, "no test screen appeared");
        var text = string.Join(" | ", windows.SelectMany(w => w.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))).Where(t => !t.IsOffscreen).Select(t => t.Name));
        ScreenshotProjection($"test-screen-{auditLanguage}");
        return $"projection windows {before} -> {windows.Count}: {Shorten(text)}";
    }

    private int ProjectionWindows() => AppWindows().Count(IsProjectionWindow);

    // ---------- finding and pressing ----------

    /// <summary>A control by its text or its tool tip, as the app shows them in this language.</summary>
    private static AutomationElement Ctl(AutomationElement root, string key, ControlType? type = null)
    {
        AutomationElement? found = null;
        WaitFor(() => (found = CtlOrNull(root, key, type)) is not null, TimeSpan.FromSeconds(4));
        return found ?? throw new StepFailure($"'{T(key)}' is not on screen");
    }

    private static AutomationElement? CtlOrNull(AutomationElement root, string key, ControlType? type = null, bool literal = false)
    {
        var text = literal ? key : T(key);
        ControlType[] types = type is { } one ? [one] : [ControlType.Button, ControlType.RadioButton, ControlType.CheckBox, ControlType.ComboBox];
        var all = types.SelectMany(t => root.FindAllDescendants(cf => cf.ByControlType(t))).ToList();
        var matches = all.Where(e => e.Name == text || (e.Properties.HelpText.ValueOrDefault ?? "") == text).ToList();
        if (matches.Count == 0)
        {
            matches = all.Where(e => e.FindAllChildren(cf => cf.ByControlType(ControlType.Text)).Any(t => t.Name == text)).ToList();
        }

        return matches.FirstOrDefault(e => !e.IsOffscreen) ?? matches.FirstOrDefault(e => e.BoundingRectangle.Height > 0) ?? matches.FirstOrDefault();
    }

    private static AutomationElement Named(AutomationElement root, string name) =>
        CtlOrNull(root, name, ControlType.Button, literal: true) ?? throw new StepFailure($"'{name}' is not on screen");

    private static bool Selected(AutomationElement element) =>
        element.Patterns.SelectionItem.PatternOrDefault?.IsSelected.ValueOrDefault ?? element.Patterns.Toggle.PatternOrDefault?.ToggleState.ValueOrDefault == ToggleState.On;

    /// <summary>A real mouse click in the operator window.</summary>
    private void Press(AutomationElement element)
    {
        Foreground();
        Press2(element);
    }

    private static void PressIn(AutomationElement dialog, AutomationElement element)
    {
        AuditNative.Activate(dialog.Properties.NativeWindowHandle.ValueOrDefault);
        Press2(element);
    }

    /// <summary>True when a click in the middle of the control really reaches it.</summary>
    private static bool Reachable(AutomationElement element)
    {
        var box = element.BoundingRectangle;
        if (box.Width <= 0 || box.Height <= 0)
        {
            return false;
        }

        var view = element.Automation.TreeWalkerFactory.GetRawViewWalker();
        var hit = element.Automation.FromPoint(new Point(box.Left + box.Width / 2, box.Top + box.Height / 2));
        for (var depth = 0; hit is not null && depth < 12; depth++, hit = view.GetParent(hit))
        {
            if (hit.Equals(element))
            {
                return true;
            }
        }

        return false;
    }

    private static void Press2(AutomationElement element)
    {
        WaitFor(() => element.IsEnabled, TimeSpan.FromSeconds(4));
        if (!element.IsEnabled)
        {
            throw new StepFailure($"'{element.Name}' is grey");
        }

        element.Patterns.ScrollItem.PatternOrDefault?.ScrollIntoView();
        if (element.ControlType != ControlType.ListItem && !Reachable(element))
        {
            // Scrolled out of its panel: the keyboard focus brings it into view, like the Tab key.
            try
            {
                element.Focus();
                Thread.Sleep(250);
            }
            catch
            {
                // Cannot take the keyboard: scroll its panel instead.
            }

            if (!Reachable(element))
            {
                ScrollPanelsTo(element);
            }
        }

        if (element.IsOffscreen)
        {
            try
            {
                element.Focus();
            }
            catch
            {
                // Not focusable: the click below decides.
            }

            Thread.Sleep(150);
        }

        var box = element.BoundingRectangle;
        if (box.Width <= 0 || box.Height <= 0)
        {
            throw new StepFailure($"'{element.Name}' is not visible");
        }

        // Chips and cards: the middle; a list line: near its left end, away from its own buttons.
        // A check box is clicked on its square: its control is often wider than its text.
        var point = element.ControlType == ControlType.ListItem
            ? new Point(box.Left + Math.Min(60, box.Width / 2), box.Top + Math.Min(14, box.Height / 2))
            : element.ControlType == ControlType.CheckBox
            ? new Point(box.Left + Math.Min(12, box.Width / 2), box.Top + box.Height / 2)
            : new Point(box.Left + box.Width / 2, box.Top + box.Height / 2);
        var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        if (!screen.Contains(point))
        {
            // Below the small test screen or under the taskbar: the same action through UI Automation.
            if (element.Patterns.Invoke.PatternOrDefault is { } invoke)
            {
                invoke.Invoke();
            }
            else if (element.Patterns.Toggle.PatternOrDefault is { } toggle)
            {
                toggle.Toggle();
            }
            else if (element.Patterns.SelectionItem.PatternOrDefault is { } selection)
            {
                selection.Select();
            }

            Thread.Sleep(250);
            return;
        }
        Mouse.Click(point);
        Thread.Sleep(250);
    }

    /// <summary>Turns the wheel's way every panel around the control until its middle is really visible.</summary>
    private static void ScrollPanelsTo(AutomationElement element)
    {
        // The raw tree: a plain ScrollViewer is not in the control view.
        var walker = element.Automation.TreeWalkerFactory.GetRawViewWalker();
        for (var parent = walker.GetParent(element); parent is not null && parent.ControlType != ControlType.Window; parent = walker.GetParent(parent))
        {
            if (parent.Patterns.Scroll.PatternOrDefault is not { } scroll || !scroll.VerticallyScrollable.ValueOrDefault)
            {
                continue;
            }

            if (element.BoundingRectangle.Height <= 0)
            {
                // Entirely out of sight: WPF gives no place for it. Look from the top down.
                scroll.SetScrollPercent(-1, 0);
                Thread.Sleep(60);
                for (var page = 0; page < 60 && element.BoundingRectangle.Height <= 0 && scroll.VerticalScrollPercent.Value < 99.9; page++)
                {
                    scroll.Scroll(ScrollAmount.NoAmount, ScrollAmount.SmallIncrement);
                    Thread.Sleep(30);
                }
            }

            for (var step = 0; step < 60 && element.BoundingRectangle.Height > 0; step++)
            {
                var box = element.BoundingRectangle;
                var view = parent.BoundingRectangle;
                var middle = box.Top + box.Height / 2;
                var margin = Math.Min(24, box.Height / 2 + 2);
                var direction = middle + margin > view.Bottom ? ScrollAmount.SmallIncrement
                    : middle - margin < view.Top ? ScrollAmount.SmallDecrement
                    : ScrollAmount.NoAmount;
                if (direction == ScrollAmount.NoAmount)
                {
                    break;
                }

                var before = scroll.VerticalScrollPercent.Value;
                scroll.Scroll(ScrollAmount.NoAmount, direction);
                Thread.Sleep(25);
                if (Math.Abs(scroll.VerticalScrollPercent.Value - before) < 0.001)
                {
                    break;
                }
            }
        }
    }

    private void Type(params VirtualKeyShort[] keys)
    {
        Foreground();
        if (keys.Length == 1)
        {
            Keyboard.Type(keys[0]);
        }
        else
        {
            Keyboard.TypeSimultaneously(keys);
        }

        Thread.Sleep(200);
    }

    private static List<string> ComboTexts(ComboBox combo)
    {
        combo.Expand();
        Thread.Sleep(300);
        var names = combo.Items.Select(item => item.Text.Length > 0 ? item.Text : ItemText(item).Trim()).ToList();
        combo.Collapse();
        Thread.Sleep(150);
        return names;
    }

    private static void PickCombo(ComboBox combo, Func<string, bool> wanted) => PickCombo(combo, (text, _) => wanted(text));

    private static void PickCombo(ComboBox combo, Func<string, int, bool> wanted)
    {
        combo.Expand();
        Thread.Sleep(300);
        var items = combo.Items;
        for (var i = 0; i < items.Length; i++)
        {
            if (wanted(items[i].Text.Length > 0 ? items[i].Text : ItemText(items[i]), i))
            {
                items[i].Patterns.ScrollItem.PatternOrDefault?.ScrollIntoView();
                items[i].Patterns.SelectionItem.Pattern.Select();
                Thread.Sleep(150);
                combo.Collapse();
                Thread.Sleep(400);
                return;
            }
        }

        combo.Collapse();
        throw new StepFailure($"the wanted line is not in the list ({items.Length} lines)");
    }

    // ---------- checking an effect ----------

    private static string Changes(Func<string> read, Action action)
    {
        var before = read();
        action();
        Wait(() => read() is { Length: > 0 } now && now != before, $"nothing changed ('{Shorten(before)}')");
        return Shorten(read());
    }

    private string ChangesPicture(Action action) => Changes2(ProjectorPicture, action);

    private string ChangesPreview(Action action) => Changes2(() => PreviewBelow(window!, "FreePage_Preview"), action);

    private static string Changes2(Func<Bitmap> read, Action action)
    {
        using var before = read();
        action();
        var difference = 0d;
        var end = DateTime.UtcNow.AddSeconds(5);
        do
        {
            Thread.Sleep(60);
            using var after = read();
            difference = Difference(before, after);
            if (difference <= 0.15 && DateTime.UtcNow > end)
            {
                var name = DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture);
                before.Save($@"E:\Cache\mf\ui\{name}-before.png");
                after.Save($@"E:\Cache\mf\ui\{name}-after.png");
                throw new StepFailure($"the picture did not change ({difference:0.00})");
            }
        }
        while (difference <= 0.15);

        return $"picture changed ({difference:0.0})";
    }

    /// <summary>The projector window's own picture, also when it lies behind the main window (one screen).</summary>
    private Bitmap ProjectorPicture()
    {
        var projector = ProjectionWindow() ?? throw new StepFailure("no projection window");
        var handle = projector.Properties.NativeWindowHandle.ValueOrDefault;
        var size = projector.BoundingRectangle.Size;
        using var whole = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height));
        using (var target = Graphics.FromImage(whole))
        {
            var dc = target.GetHdc();
            var drawn = AuditNative.PrintWindow(handle, dc, AuditNative.RenderFullContent);
            target.ReleaseHdc(dc);
            Need(drawn, "the projection window could not be photographed");
        }

        var small = new Bitmap(160, 90);
        using var graphics = Graphics.FromImage(small);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        var edge = projector.BoundingRectangle.Height > 1000 ? 0 : 1;
        graphics.DrawImage(whole, new Rectangle(0, 0, small.Width, small.Height),
            new Rectangle(edge * 24, edge * 64, whole.Width - edge * 48, whole.Height - edge * 96), GraphicsUnit.Pixel);
        return small;
    }

    private static Bitmap PictureOf(AutomationElement element)
    {
        using var capture = FlaUI.Core.Capturing.Capture.Element(element);
        var small = new Bitmap(160, 90);
        using var graphics = Graphics.FromImage(small);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        graphics.DrawImage(capture.Bitmap, 0, 0, small.Width, small.Height);
        return small;
    }

    /// <summary>The preview stage has no automation peer: the picture just under its heading.</summary>
    private static Bitmap PreviewBelow(AutomationElement root, string headingKey)
    {
        var heading = root.FindAllDescendants(cf => cf.ByControlType(ControlType.Text)).FirstOrDefault(t => t.Name == T(headingKey) && t.BoundingRectangle.Height > 0)
                      ?? throw new StepFailure($"no '{T(headingKey)}' heading");
        var area = heading.BoundingRectangle;
        var width = root.BoundingRectangle.Right - area.Left - 40;
        using var capture = FlaUI.Core.Capturing.Capture.Rectangle(new Rectangle(area.Left, area.Bottom + 12, width, width * 9 / 16));
        var small = new Bitmap(160, 90);
        using var graphics = Graphics.FromImage(small);
        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
        graphics.DrawImage(capture.Bitmap, 0, 0, small.Width, small.Height);
        return small;
    }

    private static double Difference(Bitmap a, Bitmap b)
    {
        double sum = 0;
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                var p = a.GetPixel(x, y);
                var q = b.GetPixel(x, y);
                sum += Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B);
            }
        }

        return sum / (3d * a.Width * a.Height);
    }

    private static double Average(Bitmap picture)
    {
        double sum = 0;
        for (var y = 0; y < picture.Height; y++)
        {
            for (var x = 0; x < picture.Width; x++)
            {
                var p = picture.GetPixel(x, y);
                sum += (p.R + p.G + p.B) / 3d;
            }
        }

        picture.Dispose();
        return sum / (160 * 90);
    }

    private double Brightness() => Average(ProjectorPicture());

    private static Bitmap Checkers()
    {
        var picture = new Bitmap(320, 180);
        using var graphics = Graphics.FromImage(picture);
        graphics.Clear(Color.SteelBlue);
        graphics.FillRectangle(Brushes.Gold, 40, 30, 120, 90);
        graphics.DrawString(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), SystemFonts.DefaultFont, Brushes.White, 180, 80);
        return picture;
    }

    private static void OnSta(Action action)
    {
        var thread = new Thread(() =>
        {
            for (var i = 0; i < 10; i++)
            {
                try
                {
                    action();
                    return;
                }
                catch (ExternalException)
                {
                    Thread.Sleep(100);
                }
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    private static void SetClipboard(string text) => OnSta(() => System.Windows.Forms.Clipboard.SetText(text));

    private static string GetClipboard()
    {
        var text = "";
        OnSta(() => text = System.Windows.Forms.Clipboard.GetText());
        return text;
    }

    // ---------- windows ----------

    private List<AutomationElement> AppWindows()
    {
        var found = new List<AutomationElement>();
        foreach (var handle in AuditNative.Windows(app!.ProcessId))
        {
            try
            {
                found.Add(automation.FromHandle(handle));
            }
            catch
            {
                // Closed in the meantime.
            }
        }

        return found;
    }

    private AutomationElement? DialogOrNull(string titleKey)
    {
        var title = T(titleKey);
        foreach (var handle in AuditNative.Windows(app!.ProcessId))
        {
            if (AuditNative.Title(handle) == title && AuditNative.Class(handle) != "#32770")
            {
                return automation.FromHandle(handle);
            }
        }

        return null;
    }

    private AutomationElement Dialog(string titleKey, double seconds = 10)
    {
        AutomationElement? dialog = null;
        Wait(() => (dialog = DialogOrNull(titleKey)) is not null, $"the window '{T(titleKey)}' did not open", seconds);
        Thread.Sleep(350);
        return dialog!;
    }

    /// <summary>In French the PIN window and the administration have the same title: the one with the backup button.</summary>
    private AutomationElement AdminWindow()
    {
        AutomationElement? found = null;
        Wait(() => (found = AppWindows().FirstOrDefault(w => CtlOrNull(w, "Admin_BackupDatabaseTooltip") is { IsOffscreen: false })) is not null &&
                   !AppWindows().Any(w => w.FindFirstDescendant(cf => cf.ByAutomationId("AdminPinBox")) is not null), "the administration did not open", 10);
        return found!;
    }

    private void WaitClosed(string titleKey) => Wait(() => DialogOrNull(titleKey) is null, $"the window '{T(titleKey)}' did not close");

    private IntPtr NativeDialog() => AuditNative.Windows(app!.ProcessId).FirstOrDefault(handle => AuditNative.Class(handle) == "#32770");

    private IntPtr WaitNative(double seconds = 8)
    {
        var handle = IntPtr.Zero;
        Wait(() => (handle = NativeDialog()) != IntPtr.Zero, "no question or file window appeared", seconds);
        Thread.Sleep(500);
        return handle;
    }

    private void WaitNativeClosed(IntPtr handle) => Wait(() => !AuditNative.IsWindow(handle), "the window stays open", 10);

    /// <summary>Yes or No in a question whose title must be in the menu language.</summary>
    private void Answer(string titleKey, bool yes)
    {
        var handle = WaitNative();
        var title = AuditNative.Title(handle);
        AuditNative.PostMessage(handle, AuditNative.WmCommand, yes ? 6 : 7, IntPtr.Zero);
        WaitNativeClosed(handle);
        Need(title == T(titleKey), $"the question's title is '{title}'");
    }

    /// <summary>Reads and closes a message (or the window named); a confirmation is answered No.</summary>
    private string CloseBox(double seconds = 8, string? windowKey = null, bool optional = false)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < end)
        {
            if (windowKey is not null && DialogOrNull(windowKey) is { } dialog)
            {
                var text = ItemText(dialog);
                dialog.AsWindow().Close();
                WaitClosed(windowKey);
                return "window shown and closed: " + Shorten(text);
            }

            var handle = NativeDialog();
            if (handle != IntPtr.Zero)
            {
                Thread.Sleep(300);
                var text = ItemText(automation.FromHandle(handle));
                var question = AuditNative.GetDlgItem(handle, 7) != IntPtr.Zero;
                AuditNative.PostMessage(handle, question ? AuditNative.WmCommand : AuditNative.WmClose, question ? 7 : IntPtr.Zero, IntPtr.Zero);
                WaitNativeClosed(handle);
                return (question ? "asked, answered No: " : "message: ") + Shorten(text.Trim());
            }

            Thread.Sleep(200);
        }

        var status = TryFind("StatusBarText")?.Name ?? "";
        Need(optional && status.Length > 0, $"nothing happened (status line: '{status}')");
        return "status line: " + Shorten(status);
    }

    private string CancelNative()
    {
        var handle = WaitNative();
        var title = AuditNative.Title(handle);
        AuditNative.PostMessage(handle, AuditNative.WmCommand, 2, IntPtr.Zero);
        WaitNativeClosed(handle);
        return $"'{title}' opened and cancelled";
    }

    private void ChooseFile(string path)
    {
        var handle = WaitNative();
        AuditNative.Activate(handle);
        Thread.Sleep(400);
        // The file name box has the keyboard when the window opens.
        Keyboard.TypeSimultaneously(VirtualKeyShort.ALT, VirtualKeyShort.KEY_N);
        Thread.Sleep(150);
        var edit = automation.FromHandle(handle).FindAllDescendants(cf => cf.ByControlType(ControlType.Edit))
            .FirstOrDefault(box => box.AutomationId is "1148" or "1001" or "1152") ?? throw new StepFailure("no file name box");
        edit.Patterns.Value.Pattern.SetValue(path);
        Thread.Sleep(200);
        AuditNative.PostMessage(handle, AuditNative.WmCommand, 1, IntPtr.Zero);
        WaitNativeClosed(handle);
        Thread.Sleep(300);
    }

    private static IntPtr ExplorerWindow(string folder) =>
        AuditNative.Windows(null).FirstOrDefault(handle => AuditNative.Class(handle) == "CabinetWClass" && AuditNative.Title(handle).Contains(folder, StringComparison.OrdinalIgnoreCase));

    /// <summary>After a group: nothing but the main window and the projection stays open.</summary>
    private void CloseExtraWindows()
    {
        if (app is null || app.HasExited || window is null)
        {
            return;
        }

        var main = window.Properties.NativeWindowHandle.ValueOrDefault;
        for (var round = 0; round < 6; round++)
        {
            var extra = AuditNative.Windows(app.ProcessId)
                .FirstOrDefault(handle => handle != main && AuditNative.IsWindowEnabled(handle) && AuditNative.Title(handle).Length > 0 && !IsProjectionWindow(automation.FromHandle(handle)));
            if (extra == IntPtr.Zero)
            {
                return;
            }

            Log($"left open: '{AuditNative.Title(extra)}', closing it");
            AuditNative.PostMessage(extra, AuditNative.Class(extra) == "#32770" ? AuditNative.WmCommand : AuditNative.WmClose, AuditNative.Class(extra) == "#32770" ? 2 : IntPtr.Zero, IntPtr.Zero);
            Thread.Sleep(700);
        }
    }
}

internal static class AuditNative
{
    public const uint WmClose = 0x0010;
    public const uint WmCommand = 0x0111;
    public const uint RenderFullContent = 2;

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr handle, IntPtr dc, uint flags);

    private delegate bool EnumWindowsCallback(IntPtr handle, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr handle);

    [DllImport("user32.dll")]
    public static extern bool IsWindowEnabled(IntPtr handle);

    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr handle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr handle, StringBuilder text, int count);

    [DllImport("user32.dll")]
    public static extern bool PostMessage(IntPtr handle, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDlgItem(IntPtr handle, int id);

    public static void Activate(IntPtr handle)
    {
        for (var attempt = 0; attempt < 6 && NativeMethods.GetForegroundWindow() != handle; attempt++)
        {
            InputGuard.BringToFront(handle);
            Thread.Sleep(80);
        }
    }

    /// <summary>Visible top-level windows of a process (of every process when null).</summary>
    public static List<IntPtr> Windows(int? processId)
    {
        var handles = new List<IntPtr>();
        EnumWindows((handle, _) =>
        {
            GetWindowThreadProcessId(handle, out var owner);
            if ((processId is null || owner == processId) && IsWindowVisible(handle))
            {
                handles.Add(handle);
            }

            return true;
        }, IntPtr.Zero);
        return handles;
    }

    public static string Title(IntPtr handle)
    {
        var text = new StringBuilder(512);
        NativeMethods.GetWindowText(handle, text, text.Capacity);
        return text.ToString();
    }

    public static string Class(IntPtr handle)
    {
        var text = new StringBuilder(256);
        GetClassName(handle, text, text.Capacity);
        return text.ToString();
    }
}
