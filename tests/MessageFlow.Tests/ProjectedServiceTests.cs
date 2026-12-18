using System.IO;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.13 task A: "Already projected" starts empty for each service: on another day, after four
/// hours without projection, or with "New service" (Undo for 10 seconds). Pinned lines stay.
/// </summary>
public sealed class ProjectedServiceTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "MessageFlowTests", "service-" + Guid.NewGuid().ToString("N"));
    private DateTime now = new(2026, 12, 20, 9, 0, 0);

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private ProjectedTodayLog Log()
    {
        var log = new ProjectedTodayLog(() => now) { SettingsPath = Path.Combine(folder, "projected-today.json") };
        log.Load();
        return log;
    }

    private static ProjectedTodayEntry Verse(int id) => new() { Kind = ProjectionContentType.Bible, SourceId = 1, ItemId = id, Label = $"Jean 3:{id}" };

    private static string Badge(ProjectedTodayLog log, int verseId) =>
        (string)new ProjectedTimeConverter().Convert(
            [BibleNavigationItemViewModel.ForVerse(new BibleVerseResultViewModel(new MessageFlow.Search.BibleSearchResult(verseId, 1, "LSG", "LSG", 43, "Jean", 43, 3, verseId, "…"))), log, 1],
            typeof(string), null, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void Opening_on_another_day_starts_an_empty_service_but_keeps_the_pinned_lines()
    {
        var log = Log();
        log.Record(Verse(16));
        log.Record(Verse(17));
        log.TogglePin(log.Entries[1]);

        now = new DateTime(2026, 12, 27, 9, 0, 0);
        var sunday = Log();

        Assert.Equal(["Jean 3:16"], sunday.Entries.Select(entry => entry.Label));
        Assert.True(sunday.Entries[0].IsPinned);
        Assert.Equal("", Badge(sunday, 16));
        Assert.Equal("", Badge(sunday, 17));
    }

    [Fact]
    public void Four_hours_without_projection_start_a_new_service_and_less_does_not()
    {
        var log = Log();
        log.Record(Verse(16));
        now = now.AddHours(3).AddMinutes(59);
        Assert.False(log.StartNewServiceIfNeeded());
        Assert.Equal("✓ 09:00", Badge(log, 16));

        log.Record(Verse(17));                // 12:59: same service, the gap starts again
        now = now.AddHours(4);                // 16:59
        Assert.True(log.StartNewServiceIfNeeded());
        Assert.Empty(log.Entries);
        Assert.Equal("", Badge(log, 17));

        // The evening service has its own list.
        log.Record(Verse(18));
        Assert.Equal(["Jean 3:18"], log.Entries.Select(entry => entry.Label));
    }

    [Fact]
    public void Reopening_after_a_four_hour_gap_the_same_day_starts_empty()
    {
        Log().Record(Verse(16));
        now = now.AddHours(5);

        Assert.Empty(Log().Entries);
    }

    [Fact]
    public void New_service_empties_the_list_and_the_marks_and_Undo_puts_them_back()
    {
        var log = Log();
        log.Record(Verse(16));
        log.Record(Verse(17));
        log.TogglePin(log.Entries[1]);
        now = now.AddMinutes(30);

        var reset = log.NewService();

        Assert.Equal(["Jean 3:16"], log.Entries.Select(entry => entry.Label));
        Assert.Equal("", Badge(log, 16));
        Assert.Equal("", Badge(log, 17));

        log.Undo(reset);
        Assert.Equal(["Jean 3:16", "Jean 3:17"], log.Entries.Select(entry => entry.Label));
        Assert.Equal("✓ 09:00", Badge(log, 17));

        // Undone is also what comes back after a restart.
        Assert.Equal(2, Log().Entries.Count);
    }

    [Fact]
    public void A_pinned_line_projected_again_gets_its_mark_back()
    {
        var log = Log();
        log.Record(Verse(16));
        log.TogglePin(log.Entries[0]);
        now = now.AddMinutes(5);
        log.NewService();
        now = now.AddMinutes(5);

        log.Record(Verse(16));

        Assert.Single(log.Entries);
        Assert.Equal("✓ 09:10", Badge(log, 16));
    }

    [Fact]
    public void The_button_asks_first_then_resets_and_offers_Undo() => Sta.Run(() =>
    {
        var viewModel = (MainViewModel)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(MainViewModel));
        var log = new ProjectedTodayLog(() => now) { SettingsPath = null };
        typeof(MainViewModel).GetField("projectedTodayLog", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(viewModel, log);
        log.Record(Verse(16));

        viewModel.ConfirmNewService = () => false;
        viewModel.NewServiceCommand.Execute(null);
        Assert.Single(log.Entries);
        Assert.False(viewModel.CanUndoNewService);

        viewModel.ConfirmNewService = () => true;
        viewModel.NewServiceCommand.Execute(null);
        Assert.Empty(log.Entries);
        Assert.True(viewModel.CanUndoNewService);

        viewModel.UndoNewServiceCommand.Execute(null);
        Assert.Single(log.Entries);
        Assert.False(viewModel.CanUndoNewService);

        // After the 10 seconds the reset can no longer be undone.
        viewModel.NewServiceCommand.Execute(null);
        viewModel.ForgetServiceReset();
        viewModel.UndoNewServiceCommand.Execute(null);
        Assert.Empty(log.Entries);
        Assert.Equal(TimeSpan.FromSeconds(10), MainViewModel.NewServiceUndoTime);
    });

    [Fact]
    public void History_is_not_touched_by_a_new_service()
    {
        // The reset only works on the column's own file; the History lives in the library database.
        var source = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), "src", "MessageFlow.App", "Services", "ProjectedToday.cs"));
        Assert.DoesNotContain("ProjectionHistor", source);
    }
}
