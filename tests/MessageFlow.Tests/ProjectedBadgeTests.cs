using System.IO;
using MessageFlow.App;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Search;

namespace MessageFlow.Tests;

/// <summary>1.0.13 F3: the "✓ 21:32" on list rows, and the panel as the operator left it.</summary>
public sealed class ProjectedBadgeTests
{
    private DateTime now = new(2026, 12, 17, 21, 32, 0);

    private ProjectedTodayLog Log() => new(() => now) { SettingsPath = null };

    private static string Badge(object row, ProjectedTodayLog log) =>
        (string)new ProjectedTimeConverter().Convert([row, log, 1], typeof(string), null, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void A_row_projected_today_shows_its_time_and_the_others_nothing()
    {
        var log = Log();
        log.Record(new ProjectedTodayEntry { Kind = ProjectionContentType.Song, SourceId = 7, ItemId = 70, Label = "Song" });
        log.Record(new ProjectedTodayEntry { Kind = ProjectionContentType.Bible, SourceId = 1, ItemId = 16, Label = "John 3:16" });
        log.Record(new ProjectedTodayEntry { Kind = ProjectionContentType.Sermon, SourceId = 5, ItemId = 501, Label = "§1" });
        now = now.AddMinutes(10);
        log.Record(new ProjectedTodayEntry { Kind = ProjectionContentType.Sermon, SourceId = 5, ItemId = 502, Label = "§2" });

        Assert.Equal("✓ 21:32", Badge(Song(7), log));
        Assert.Equal("", Badge(Song(8), log));
        Assert.Equal("✓ 21:32", Badge(Verse(16), log));
        Assert.Equal("", Badge(Verse(17), log));
        // A sermon shows its last paragraph.
        Assert.Equal("✓ 21:42", Badge(new SermonResultViewModel(5, "T", "C", 1965, 1), log));
        Assert.Equal("", Badge(new SermonResultViewModel(16, "T", "C", 1965, 1), log));
    }

    [Fact]
    public void After_midnight_the_ticks_are_gone()
    {
        var log = Log();
        log.Record(new ProjectedTodayEntry { Kind = ProjectionContentType.Song, SourceId = 7, ItemId = 70, Label = "Song" });
        now = now.AddHours(4);
        Assert.Equal("", Badge(Song(7), log));
    }

    [Fact]
    public void Open_or_closed_and_the_height_are_remembered()
    {
        var path = Path.Combine(Path.GetTempPath(), $"mf-panel-{Guid.NewGuid():N}.json");
        Assert.Equal(new RightPanelPreference(), RightPanelPreference.Load(path));
        new RightPanelPreference(true, 210).Save(path);
        Assert.Equal(new RightPanelPreference(true, 210), RightPanelPreference.Load(path));
        File.WriteAllText(path, "{broken");
        Assert.Equal(new RightPanelPreference(), RightPanelPreference.Load(path));
        File.Delete(path);
    }

    [Fact]
    public void The_dragged_height_is_used_where_there_is_room()
    {
        Assert.Equal(210, RightPanelLayout.Compute(820, 205, 230, true, 210).List);
        Assert.Equal(RightPanelLayout.ListMinHeight, RightPanelLayout.Compute(460, 205, 150, true, 210).List);
    }

    private static SongResultViewModel Song(int id) => new(new SongSearchResult(id, null, "Song", "", "", "", "", "", ""));

    private static BibleNavigationItemViewModel Verse(int id) =>
        BibleNavigationItemViewModel.ForVerse(new BibleVerseResultViewModel(new BibleSearchResult(id, 1, "King James", "KJV", 43, "John", 43, 3, 16, "For God so loved")));
}
