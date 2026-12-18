using System.IO;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Search;

namespace MessageFlow.Tests;

/// <summary>1.0.13 phase 6: the "Already projected" column.</summary>
public sealed class ProjectedTodayTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "MessageFlowTests", "today-" + Guid.NewGuid().ToString("N"));
    private DateTime now = new(2026, 12, 20, 10, 0, 0);

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private ProjectedTodayLog NewLog()
    {
        var log = new ProjectedTodayLog(() => now) { SettingsPath = Path.Combine(folder, "projected-today.json") };
        log.Load();
        return log;
    }

    private static ProjectedTodayEntry Verse(int id, string label) => new()
    {
        Kind = ProjectionContentType.Bible,
        SourceId = 1,
        ItemId = id,
        Label = label,
        Detail = "LSG",
        Verse = new BibleSearchResult(id, 1, "Louis Segond", "LSG", 43, "Jean", 43, 3, 16, "Car Dieu a tant aimé le monde…")
    };

    private static ProjectedTodayEntry Paragraph(int id, int number) => new()
    {
        Kind = ProjectionContentType.Sermon,
        SourceId = 7,
        ItemId = id,
        Label = $"Frère Branham — La Semence §{number}"
    };

    private static ProjectedTodayEntry SongSection(int sectionId, string label) => new()
    {
        Kind = ProjectionContentType.Song,
        SourceId = 99,
        ItemId = sectionId,
        Label = "Amazing Grace",
        Detail = label
    };

    [Fact]
    public void Every_projection_goes_to_the_top()
    {
        var log = NewLog();
        log.Record(Verse(1, "Jean 3:16"));
        now = now.AddMinutes(5);
        log.Record(Paragraph(100, 45));
        now = now.AddMinutes(5);
        log.Record(Verse(2, "Jean 3:17"));

        Assert.Equal(["Jean 3:17", "Frère Branham — La Semence §45", "Jean 3:16"], log.Entries.Select(entry => entry.Label));
        Assert.Equal("10:10", log.Entries[0].TimeText);
    }

    [Fact]
    public void Projecting_again_moves_the_line_up_instead_of_adding_one()
    {
        var log = NewLog();
        log.Record(Verse(1, "Jean 3:16"));
        log.Record(Verse(2, "Jean 3:17"));
        log.Record(Verse(1, "Jean 3:16"));

        Assert.Equal(["Jean 3:16", "Jean 3:17"], log.Entries.Select(entry => entry.Label));
    }

    [Fact]
    public void A_song_is_one_line_that_remembers_its_last_section()
    {
        var log = NewLog();
        log.Record(SongSection(501, "Verse 1"));
        log.Record(SongSection(502, "Chorus"));
        log.Record(SongSection(503, "Verse 2"));

        var line = Assert.Single(log.Entries);
        Assert.Equal(503, line.ItemId);
        Assert.Equal("Verse 2", line.Detail);
    }

    [Fact]
    public void A_pinned_line_stays_above_newer_projections()
    {
        var log = NewLog();
        log.Record(Verse(1, "Jean 3:16"));
        log.Record(Paragraph(100, 45));
        log.TogglePin(log.Entries.Single(entry => entry.Label == "Jean 3:16"));
        now = now.AddMinutes(1);
        log.Record(Verse(2, "Jean 3:17"));

        Assert.Equal(["Jean 3:16", "Jean 3:17", "Frère Branham — La Semence §45"], log.Entries.Select(entry => entry.Label));
        Assert.True(log.Entries[0].IsPinned);

        log.TogglePin(log.Entries[0]);
        Assert.Equal(["Jean 3:17", "Frère Branham — La Semence §45", "Jean 3:16"], log.Entries.Select(entry => entry.Label));
    }

    [Fact]
    public void A_restart_the_same_day_keeps_the_column_and_the_next_day_only_the_pinned_lines_stay()
    {
        var log = NewLog();
        log.Record(Verse(1, "Jean 3:16"));
        log.Record(Paragraph(100, 45));
        log.TogglePin(log.Entries[1]);

        now = now.AddHours(2);
        var restarted = NewLog();
        Assert.Equal(["Jean 3:16", "Frère Branham — La Semence §45"], restarted.Entries.Select(entry => entry.Label));
        Assert.True(restarted.Entries[0].IsPinned);
        Assert.Equal("Jean", restarted.Entries[0].Verse!.BookName);

        now = new DateTime(2026, 12, 21, 8, 0, 0);
        Assert.Equal(["Jean 3:16"], NewLog().Entries.Select(entry => entry.Label));

        // Left open overnight: the first projection of the new day empties yesterday's lines (not the pinned one).
        now = new DateTime(2026, 12, 20, 22, 0, 0);
        File.Delete(Path.Combine(folder, "projected-today.json"));
        var open = NewLog();
        open.Record(Verse(1, "Jean 3:16"));
        open.Record(Paragraph(100, 45));
        open.TogglePin(open.Entries[0]);
        now = new DateTime(2026, 12, 21, 9, 0, 0);
        open.Record(Verse(3, "Romains 8:28"));
        Assert.Equal(["Frère Branham — La Semence §45", "Romains 8:28"], open.Entries.Select(entry => entry.Label));
    }

    [Fact]
    public void A_long_service_keeps_the_newest_lines_and_every_pin()
    {
        var log = NewLog();
        log.Record(Verse(1, "Jean 3:16"));
        log.TogglePin(log.Entries[0]);
        for (var number = 1; number <= ProjectedTodayLog.MaximumUnpinned + 20; number++)
        {
            log.Record(Paragraph(1000 + number, number));
        }

        Assert.Equal(ProjectedTodayLog.MaximumUnpinned + 1, log.Entries.Count);
        Assert.Equal("Jean 3:16", log.Entries[0].Label);
        Assert.Equal($"Frère Branham — La Semence §{ProjectedTodayLog.MaximumUnpinned + 20}", log.Entries[1].Label);
    }

    [Fact]
    public void A_damaged_file_starts_an_empty_column()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "projected-today.json"), "{ not json");
        Assert.Empty(NewLog().Entries);
    }

    [Fact]
    public void The_column_is_in_the_preview_panel_and_is_not_a_new_tab()
    {
        var xaml = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App\MainWindow.xaml"));
        Assert.Contains("x:Name=\"ProjectedTodayList\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("<TabItem x:Name=\"ProjectedToday", xaml, StringComparison.Ordinal);

        var code = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), @"src\MessageFlow.App\MainWindow.xaml.cs"));
        var click = code[code.IndexOf("private async void ProjectedTodayList_MouseLeftButtonUp", StringComparison.Ordinal)..];
        click = click[..click.IndexOf("private void SelectTabFor", StringComparison.Ordinal)];
        // A click only fills the preview: nothing in it projects.
        Assert.Contains("OpenProjectedTodayAsync", click, StringComparison.Ordinal);
        Assert.DoesNotContain("Project", click.Replace("ProjectedToday", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }
}
