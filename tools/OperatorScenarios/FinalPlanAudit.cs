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
