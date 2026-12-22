using System.Drawing;
using System.Globalization;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.WindowsAPI;
using WinScreen = System.Windows.Forms.Screen;

namespace OperatorScenarios;

/// <summary>
/// --church 1: the real two-screen check of 1.0.14. In each language one Bible verse, one Branham
/// paragraph, one Brother Frank paragraph, one hymn and one church song are projected as the
/// operator does it; the whole projector screen is photographed and the part the words cover is
/// measured on the picture. The projection window is never moved by this tool: MessageFlow itself
/// must open it on the second screen.
/// </summary>
internal sealed partial class Runner
{
    private sealed record ChurchCase(string Verse, string Branham, string? Frank, string? Hymn, string Song);

    private static readonly Dictionary<string, ChurchCase> Church = new()
    {
        ["en"] = new("John 3:16", "47-1123", "Traditional Christianity", "25. I SURRENDER ALL", "I remember Calvary"),
        ["fr"] = new("Jean 3:16", "FRN58-1007", "EF-2018-06-03-KREFELD-REUN-FR071", null, "jamais vieillir"),
        ["sw"] = new("Yohana 3:16", "SWA53-1107", null, null, "Yesu rafiki"),
    };

    private void RunChurch(LanguageCase language)
    {
        var data = Church[language.Code];
        Log($"--- church screens {language.Code}");
        EnsureRunning(language, 0);
        if (options.Only is { Length: > 0 } only)
        {
            foreach (var part in only)
            {
                Check(language, part, () =>
                {
                    if (part == "bible")
                    {
                        SearchBible(data.Verse);
                        Thread.Sleep(900);
                        ProjectAndPhotograph(language, part, 0);
                        return;
                    }

                    var code = part == "frank" ? data.Frank! : data.Branham;
                    SearchSermon(code, "church-search");
                    OpenFirstResult("church-open");
                    ProjectAndPhotograph(language, part, 0);
                });
            }

            CloseApp();
            return;
        }

        Check(language, "bible", () => { SearchBible(data.Verse); Thread.Sleep(900); ProjectAndPhotograph(language, "bible", 0); });
        Check(language, "branham", () => { OpenByCode(data.Branham, "church-open"); ProjectAndPhotograph(language, "branham", 4); });
        if (data.Frank is { } frank)
        {
            Check(language, "frank", () => { SearchSermon(frank, "church-search"); OpenFirstResult("church-open-frank"); ProjectAndPhotograph(language, "frank", 6); });
        }
        else
        {
            Note(language, "frank", "no Brother Frank document in this language");
        }

        if (data.Hymn is { } hymn)
        {
            Check(language, "hymn", () => { SongSearch("25"); OpenSong(hymn); ProjectAndPhotograph(language, "hymn", 1); });
        }
        else
        {
            Note(language, "hymn", "The Christian Hymnal is in English");
        }

        Check(language, "song", () => { SongSearch(data.Song); OpenFirstSong(); ProjectAndPhotograph(language, "song", 1); });
        CloseApp();
    }

    /// <summary>Scrolls the open document down until a paragraph of more than 300 characters is on screen.</summary>
    private AutomationElement LongParagraph()
    {
        var list = Find("ParagraphResultsList");
        for (var page = 0; page < 60; page++)
        {
            var found = list.FindAllChildren(cf => cf.ByControlType(ControlType.ListItem))
                .FirstOrDefault(candidate => !candidate.IsOffscreen && ItemText(candidate).Length > 300);
            if (found is not null)
            {
                return found;
            }

            list.Patterns.Scroll.Pattern.Scroll(ScrollAmount.NoAmount, ScrollAmount.LargeIncrement);
            Thread.Sleep(250);
        }

        throw new StepFailure("no paragraph of more than 300 characters found");
    }

    private void OpenSong(string title)
    {
        var song = FindItem("SongResultsList", title) ?? throw new StepFailure($"'{title}' is not in the results");
        song.Patterns.SelectionItem.Pattern.Select();
        WaitUntil(() => ItemCount("SongSectionsList") > 1, TimeSpan.FromSeconds(10), "the song's sections did not appear");
        Thread.Sleep(400);
    }

    private void ProjectAndPhotograph(LanguageCase language, string name, int index)
    {
        var listId = new[] { "SongSectionsList", "BibleNavigationList", "ParagraphResultsList" }
            .FirstOrDefault(id => TryFind(id) is { IsOffscreen: false } && ItemCount(id) > 0)
            ?? throw new StepFailure("no list on screen to project from");
        var items = Find(listId).FindAllChildren(cf => cf.ByControlType(ControlType.ListItem));
        var item = listId == "BibleNavigationList"
            ? items.FirstOrDefault(candidate => candidate.Patterns.SelectionItem.Pattern.IsSelected.Value) ?? items[0]
            : listId == "ParagraphResultsList"
                // A real paragraph, not the address or a heading of the first page.
                ? LongParagraph()
                : items[Math.Min(index, items.Length - 1)];
        item.Patterns.SelectionItem.Pattern.Select();
        Thread.Sleep(300);
        Foreground();
        item.Focus();
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_P);
        WaitUntil(() => TopLevelWindowCount() >= 2, TimeSpan.FromSeconds(90), "projection window did not open");
        projectionExpected = true;
        Thread.Sleep(1500);

        var projector = WinScreen.AllScreens.FirstOrDefault(screen => !screen.Primary)
            ?? throw new StepFailure("no second screen connected");
        var bounds = projector.Bounds;
        var window = (ProjectionWindow() ?? throw new StepFailure("no projection window")).BoundingRectangle;
        using var picture = new Bitmap(bounds.Width, bounds.Height);
        using (var graphics = Graphics.FromImage(picture))
        {
            graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
        }

        picture.Save(Path.Combine(options.Out, $"{language.Code}-{name}.png"));
        var (words, tallest) = MeasureWords(picture);
        var width = 100.0 * words.Width / bounds.Width;
        var height = 100.0 * words.Height / bounds.Height;
        Log(string.Create(CultureInfo.InvariantCulture,
            $"{language.Code} {name}: screen {bounds}, window {window}; words {words} = {width:0} % x {height:0} %; tallest row of ink 1/{(double)bounds.Height / Math.Max(1, tallest):0.0}; '{Shorten(ProjectionText())}'"));
        if (!window.Contains(bounds))
        {
            throw new StepFailure($"the projection {window} does not cover the projector screen {bounds}");
        }

        if (words.Width < bounds.Width * 0.85 && words.Height < bounds.Height * 0.8)
        {
            throw new StepFailure($"small in the middle: {width:0} % x {height:0} % of the screen");
        }

        if (words.Left <= 1 || words.Top <= 1 || words.Right >= bounds.Width - 1 || words.Bottom >= bounds.Height - 1)
        {
            throw new StepFailure($"the words touch the edge: {words}");
        }
    }

    /// <summary>The area that differs from the background colour (top-left pixel), title line included.</summary>
    private static (Rectangle Words, int TallestInkRow) MeasureWords(Bitmap picture)
    {
        var back = picture.GetPixel(2, 2);
        int left = picture.Width, top = picture.Height, right = 0, bottom = 0, run = 0, tallest = 0;
        for (var y = 0; y < picture.Height; y += 2)
        {
            var ink = false;
            for (var x = 0; x < picture.Width; x += 2)
            {
                var pixel = picture.GetPixel(x, y);
                if (Math.Abs(pixel.R - back.R) + Math.Abs(pixel.G - back.G) + Math.Abs(pixel.B - back.B) > 300)
                {
                    ink = true;
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }
            }

            if (ink)
            {
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }

            run = ink ? run + 2 : 0;
            tallest = Math.Max(tallest, run);
        }

        return (right > left ? Rectangle.FromLTRB(left, top, right, bottom) : Rectangle.Empty, tallest);
    }
}
