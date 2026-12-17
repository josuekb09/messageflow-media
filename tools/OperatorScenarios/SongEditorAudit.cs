using System.Drawing;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.WindowsAPI;

namespace OperatorScenarios;

/// <summary>F5: the church's own songs, from the empty window to the .mfsong file.</summary>
internal sealed partial class Runner
{
    private const string SongFile = @"E:\Cache\mf\ui\audit.mfsong";

    /// <summary>The audit never writes in the real songs of this PC.</summary>
    private void UseOwnSongFolder()
    {
        var folder = Path.Combine(AppDirectory, "audit-songs");
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Environment.SetEnvironmentVariable("MESSAGEFLOW_USER_DIR", folder);
    }

    private void AuditSongEditor()
    {
        auditWindow = "Song editor";
        File.Delete(SongFile);
        var (title, lyrics, search, author) = auditLanguage switch
        {
            "fr" => ("Béni soit l'Éternel audit", "Couplet 1\nJe chanterai à l’Éternel\nTant que je vivrai\n\nRefrain\nGloire à l'Agneau\n\nIl m'a relevé\nde la poussière\n\nPont\nAlléluia, amen", "beni soit l'eternel audit", "Église locale"),
            "sw" => ("Asifiwe Bwana audit", "Ubeti 1\nNitamwimbia Bwana\nSiku zote\n\nKiitikio\nUtukufu kwa Mwana-Kondoo\n\nAliniinua\nkutoka mavumbini\n\nDaraja\nHaleluya, amina", "ASIFIWE bwana audit", "Kanisa letu"),
            _ => ("Blessed be the Lord audit", "Verse 1\nI will sing unto the Lord\nAs long as I live\n\nChorus\nGlory to the Lamb\n\nHe lifted me\nout of the dust\n\nBridge\nHallelujah, amen", "BLESSED be, the lord audit", "Local church"),
        };
        SelectTab("3");
        ClearBox("SongSearchBox");
        AutomationElement editor = null!;
        AutomationElement In(string id) => editor.FindFirstDescendant(cf => cf.ByAutomationId(id)) ?? throw new StepFailure($"'{id}' is not in the editor");
        string Value(string id) => In(id).Patterns.Value.Pattern.Value.Value;
        string Message() => In("SongMessage").Name;
        List<string> Labels() => In("SlideList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))
            .Select(item => item.Name.Split(": ", 2)[0]).ToList();
        List<string> Words() => In("SlideList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))
            .Select(item => item.Name.Split(": ", 2)[^1]).ToList();
        void Click(string id) => PressIn(editor, In(id));
        void Slide(int index) => PressIn(editor, In("SlideList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[index]);
        void TypeIn(string id, string text)
        {
            AuditNative.Activate(editor.Properties.NativeWindowHandle.ValueOrDefault);
            In(id).Focus();
            Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
            Keyboard.Type(text);
            Thread.Sleep(300);
        }

        string Preview(Action action) => Changes2(() => PreviewBelow(editor, "FreePage_Preview"), action);

        Audit("New song", "opens the editor", () =>
        {
            Press(Find("NewChurchSongButton"));
            editor = Dialog("ChurchSong_New");
            Wait(() => In("SongTitleBox").Properties.HasKeyboardFocus.ValueOrDefault, "the cursor is not in the title");
            return T("ChurchSong_New");
        });
        Audit("Save without a title", "says what is missing, saves nothing", () =>
        {
            Click("SaveSongButton");
            Wait(() => Message() == T("ChurchSong_NeedsTitle"), $"message: '{Message()}'");
            return Message();
        });
        Audit("Title, key, author", "typed", () =>
        {
            TypeIn("SongTitleBox", title);
            TypeIn("SongKeyBox", "Eb");
            TypeIn("SongAuthorBox", author);
            Need(Value("SongTitleBox") == title && Value("SongKeyBox") == "Eb" && Value("SongAuthorBox") == author, "a box lost letters");
            return title;
        });
        Audit("Paste the whole lyrics…", "shows the clipboard's text, then 4 slides with their kind", () =>
        {
            SetClipboard(lyrics);
            Click("PasteLyricsButton");
            Wait(() => Value("LyricsBox").Contains(lyrics.Split('\n')[1], StringComparison.Ordinal), "the clipboard is not in the box");
            Screenshot($"f5-{auditLanguage}-paste");
            Click("SplitLyricsButton");
            Wait(() => Labels().Count == 4, $"{Labels().Count} slides");
            Need(Labels().SequenceEqual([T("Song_VerseNumber").Replace("{0}", "1"), T("Song_Chorus"), T("Song_VerseNumber").Replace("{0}", "2"), T("Song_Bridge")]), "kinds: " + string.Join(", ", Labels()));
            return string.Join(", ", Labels());
        });
        Screenshot($"f5-{auditLanguage}-editor");
        Audit("Text size", "the preview changes", () => Preview(() => PickCombo(In("SlideSizeBox").AsComboBox(), (_, index) => index == 4)));
        Audit("Bold", "thin letters, then bold again", () => Preview(() => Click("BoldButton")));
        Audit("Italic", "italic letters", () => Preview(() => Click("ItalicButton")));
        Audit("Left", "the words go left", () => Preview(() => Click("AlignLeftButton")));
        Audit("Right", "the words go right", () => Preview(() => Click("AlignRightButton")));
        Audit("Text colour", "the words change colour", () => Preview(() => PickCombo(In("SlideColourBox").AsComboBox(), (_, index) => index == 7)));
        Audit("Background", "the background changes", () => Preview(() => PickCombo(In("SlideBackgroundBox").AsComboBox(), (_, index) => index == 3)));
        Audit("Themes…", "opens the backgrounds; the chosen one goes on the slide", () => Preview(() =>
        {
            Click("SlideThemesButton");
            var themes = Dialog("ThemeEditor_Title");
            PressIn(themes, themes.FindFirstDescendant(cf => cf.ByAutomationId("ThemeGallery")).FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))[5]);
            PressIn(themes, Ctl(themes, "ChurchSong_UseBackground"));
            PressIn(themes, Ctl(themes, "Common_Close"));
            WaitClosed("ThemeEditor_Title");
        }));
        Audit("Project this slide (not saved yet)", "the projector shows it like the preview", () =>
        {
            Click("ProjectSlideButton");
            Wait(() => Fold(ProjectionText()).Contains(Fold(lyrics.Split('\n')[1]), StringComparison.Ordinal), $"projector: '{Shorten(ProjectionText())}'", 10);
            Thread.Sleep(1200);
            Screenshot($"f5-{auditLanguage}-projected");
            using var projector = ProjectorPicture();
            AuditNative.Activate(editor.Properties.NativeWindowHandle.ValueOrDefault);
            Thread.Sleep(500);
            using var preview = PreviewBelow(editor, "FreePage_Preview");
            projector.Save(Path.Combine(options.Out, $"f5-{auditLanguage}-projector.png"));
            preview.Save(Path.Combine(options.Out, $"f5-{auditLanguage}-preview.png"));
            return $"{Message()}; difference with the preview {Difference(projector, preview):0.0}";
        });
        Audit("Apply to all slides", "the other slides look the same", () =>
        {
            Slide(1);
            Need(!Selected(In("AlignRightButton")), "the second slide was already changed");
            Slide(0);
            Click("ApplyToAllButton");
            Slide(1);
            Wait(() => Selected(In("AlignRightButton")) && Selected(In("ItalicButton")), "the second slide did not change");
            return T("ChurchSong_AppliedToAll");
        });
        Audit("Centre", "back to the middle", () => Preview(() => Click("AlignCentreButton")));
        Audit("Add", "an empty slide after this one", () =>
        {
            Click("AddSlideButton");
            Wait(() => Labels().Count == 5 && Words()[2].Length == 0, $"{Labels().Count} slides");
            TypeIn("SlideTextBox", "Amen");
            Wait(() => Words()[2] == "Amen", "the words are not in the list");
            return string.Join(", ", Labels());
        });
        Audit("Kind of slide", "Verse becomes Bridge", () =>
        {
            PickCombo(In("SlideKindBox").AsComboBox(), (_, index) => index == 2);
            Wait(() => Labels()[2] == T("Song_Bridge"), Labels()[2]);
            return Labels()[2];
        });
        Audit("Duplicate", "the same slide twice", () =>
        {
            Click("DuplicateSlideButton");
            Wait(() => Words().Count(word => word == "Amen") == 2, "not twice");
            return $"{Labels().Count} slides";
        });
        Audit("Delete", "takes the slide away", () =>
        {
            Click("DeleteSlideButton");
            Wait(() => Words().Count(word => word == "Amen") == 1, "still there");
            return $"{Labels().Count} slides";
        });
        Audit("▲ and ▼", "move the slide", () =>
        {
            Slide(0);
            var first = Words()[0];
            Click("MoveSlideDownButton");
            Wait(() => Words()[1] == first, "did not go down");
            Click("MoveSlideUpButton");
            Wait(() => Words()[0] == first, "did not go up");
            return "down, then up";
        });
        Audit("Drag a slide", "takes its new place", () =>
        {
            var items = In("SlideList").FindAllChildren(cf => cf.ByControlType(ControlType.ListItem));
            var first = Words()[0];
            AuditNative.Activate(editor.Properties.NativeWindowHandle.ValueOrDefault);
            Point Middle(AutomationElement item) => new(item.BoundingRectangle.Left + 60, item.BoundingRectangle.Top + item.BoundingRectangle.Height / 2);
            InputGuard.NeedPoint(Middle(items[0]));
            FlaUI.Core.Input.Mouse.MoveTo(Middle(items[0]));
            FlaUI.Core.Input.Mouse.Down(FlaUI.Core.Input.MouseButton.Left);
            Thread.Sleep(150);
            FlaUI.Core.Input.Mouse.MoveBy(0, 14);
            Thread.Sleep(200);
            FlaUI.Core.Input.Mouse.MoveTo(Middle(items[1]));
            FlaUI.Core.Input.Mouse.MoveBy(0, 30);
            Thread.Sleep(300);
            FlaUI.Core.Input.Mouse.Up(FlaUI.Core.Input.MouseButton.Left);
            Wait(() => Words()[1] == first, $"order: {string.Join(" / ", Words().Select(Shorten))}");
            Click("MoveSlideUpButton");
            Wait(() => Words()[0] == first, "did not go back");
            return "second place, then back";
        });
        Audit("Repeat the chorus", "ticked", () =>
        {
            Click("RepeatChorusBox");
            Wait(() => Selected(In("RepeatChorusBox")), "not ticked");
            return "ticked";
        });
        Audit("Save", "the song is in the list", () =>
        {
            Click("SaveSongButton");
            Wait(() => Message() == T("ChurchSong_Saved").Replace("{0}", title), $"message: '{Message()}'");
            Screenshot($"f5-{auditLanguage}-saved");
            return Message();
        });
        Audit("Export…", "writes the .mfsong file", () =>
        {
            Click("ExportSongButton");
            ChooseFile(SongFile);
            Wait(() => File.Exists(SongFile) && File.ReadAllText(SongFile).Contains(title, StringComparison.Ordinal), "no file");
            return $"{new FileInfo(SongFile).Length} bytes; {Message()}";
        });
        Audit("Close", "closes without a question when everything is saved", () =>
        {
            Click("CloseSongButton");
            WaitClosed("ChurchSong_EditTitle");
            return "closed";
        });

        auditWindow = "Main window, Songs, church songs";
        Audit("Church songs", "only the songs of the church", () =>
        {
            Press(Find("ChurchSongsChip"));
            Wait(() => ItemCount("SongResultsList") == 1 && FirstItemsText("SongResultsList", 1).Contains(Fold(title), StringComparison.Ordinal), FirstItemsText("SongResultsList", 2));
            Screenshot($"f5-{auditLanguage}-list");
            return Shorten(FirstItemsText("SongResultsList", 1));
        });
        Audit("All songs", "finds the church song with the same search, first", () =>
        {
            Press(Find("AllSongsChip"));
            SearchSong(search);
            Wait(() => FirstItemsText("SongResultsList", 1).Contains(Fold(title), StringComparison.Ordinal), $"first: {Shorten(FirstItemsText("SongResultsList", 1))}", 8);
            return $"{search} -> {Shorten(FirstItemsText("SongResultsList", 1))}";
        });
        Audit("Project, then Next", "the chorus comes back after each verse", () =>
        {
            Press(Find("SongResultsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem))!);
            // Verse, chorus, bridge (Amen), verse, chorus again, bridge.
            Wait(() => ItemCount("SongSectionsList") == 6, $"{ItemCount("SongSectionsList")} parts", 8);
            Press(Find("SongSectionsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem))!);
            Press(Ctl(window!, "Tip_Project"));
            Wait(() => Fold(ProjectionText()).Contains(Fold(lyrics.Split('\n')[1]), StringComparison.Ordinal), "the first verse is not projected");
            Press(Ctl(window!, "Tip_NextItem"));
            Wait(() => Fold(ProjectionText()).Contains(Fold(lyrics.Split("\n\n")[1].Split('\n')[1]), StringComparison.Ordinal), "the chorus is not projected");
            return Shorten(ProjectionText());
        });
        Audit("A song of the library after it", "has the usual look again", () =>
        {
            SearchSong(Acceptance[auditLanguage].SongTitle);
            Wait(() => !FirstItemsText("SongResultsList", 1).Contains(Fold(title), StringComparison.Ordinal) && ItemCount("SongResultsList") > 0, "the library song is not found");
            Thread.Sleep(600);
            Press(Find("SongResultsList").FindFirstChild(cf => cf.ByControlType(ControlType.ListItem))!);
            Need(!Find("EditChurchSongButton").IsEnabled, "Edit is offered for a library song");
            Wait(() => ItemCount("SongSectionsList") > 1, "no part shown");
            Press(Ctl(window!, "Tip_Project"));
            Wait(() => Brightness() < 90, $"the projector is not black (brightness {Brightness():0})");
            return $"black screen, brightness {Brightness():0}";
        });
        Audit("Edit", "opens the song again; closing asks to save", () =>
        {
            SearchSong(search);
            Wait(() => Find("EditChurchSongButton").IsEnabled, "Edit stays grey", 8);
            Press(Find("EditChurchSongButton"));
            editor = Dialog("ChurchSong_EditTitle");
            Need(Labels().Count == 5 && Value("SongTitleBox") == title && Value("SongAuthorBox") == author, $"the song came back with {Labels().Count} slides");
            TypeIn("SongKeyBox", "F");
            Click("CloseSongButton");
            Answer("ChurchSong_EditTitle", yes: true);
            WaitClosed("ChurchSong_EditTitle");
            Wait(() => FirstItemsText("SongResultsList", 1).Contains(Fold(T("Song_KeyLabel").Replace("{0}", "F")), StringComparison.Ordinal), $"the key did not change: {Shorten(FirstItemsText("SongResultsList", 1))}", 8);
            return "saved on closing";
        });
        Audit("Delete the song", "asks for the PIN and a confirmation", () =>
        {
            Press(Find("EditChurchSongButton"));
            editor = Dialog("ChurchSong_EditTitle");
            Click("DeleteSongButton");
            AutomationElement? PinBox(string id) => AppWindows().Select(w => w.FindFirstDescendant(cf => cf.ByAutomationId(id))).FirstOrDefault(found => found is { IsOffscreen: false });
            Wait(() => PinBox("AdminPinBox") is not null, "no PIN asked");
            Screenshot($"f5-{auditLanguage}-pin");
            PinBox("AdminPinBox")!.Focus();
            Keyboard.Type(Pin);
            if (PinBox("AdminPinConfirmBox") is { } confirm)
            {
                confirm.Focus();
                Keyboard.Type(Pin);
            }

            Keyboard.Type(VirtualKeyShort.RETURN);
            Answer("ChurchSong_Delete", yes: true);
            WaitClosed("ChurchSong_EditTitle");
            Press(Find("ChurchSongsChip"));
            ClearBox("SongSearchBox");
            Wait(() => ItemCount("SongResultsList") == 0, "the song is still there", 8);
            Screenshot($"f5-{auditLanguage}-empty");
            return "gone";
        });
        Audit("Import…", "brings the song back with its look", () =>
        {
            Press(Find("ImportChurchSongsButton"));
            ChooseFile(SongFile);
            Wait(() => ItemCount("SongResultsList") == 1, "the song did not come", 8);
            return Shorten(FirstItemsText("SongResultsList", 1));
        });
        Audit("Export all…", "writes every church song", () =>
        {
            File.Delete(SongFile);
            Press(Find("ExportChurchSongsButton"));
            ChooseFile(SongFile);
            Wait(() => File.Exists(SongFile), "no file");
            return $"{new FileInfo(SongFile).Length} bytes";
        });
        Press(Find("AllSongsChip"));
        ClearBox("SongSearchBox");
    }
}
