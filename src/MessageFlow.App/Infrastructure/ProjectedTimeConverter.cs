using System.Globalization;
using System.Windows.Data;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;

namespace MessageFlow.App.Infrastructure;

/// <summary>
/// 1.0.13 F3: "✓ 21:32" on every list row that was projected today, empty on the others.
/// Values: the row, the log of today, and a number that changes with the log.
/// </summary>
public sealed class ProjectedTimeConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length > 1 && values[1] is ProjectedTodayLog log && TimeOf(log, values[0]) is { } time
            ? "✓ " + time.ToString("HH:mm", CultureInfo.InvariantCulture)
            : string.Empty;

    internal static DateTime? TimeOf(ProjectedTodayLog log, object? row) => row switch
    {
        SermonResultViewModel sermon => Last(log, ProjectionContentType.Sermon, entry => entry.SourceId == sermon.SermonId),
        ParagraphResultViewModel paragraph => Last(log, ProjectionContentType.Sermon, entry => entry.ItemId == paragraph.ParagraphId),
        SavedParagraphViewModel saved => Last(log, ProjectionContentType.Sermon, entry => entry.ItemId == saved.ParagraphId),
        BibleNavigationItemViewModel { Verse: { } verse } => Last(log, ProjectionContentType.Bible, entry => entry.ItemId == verse.VerseId),
        BibleFavoriteVerseViewModel favorite => Last(log, ProjectionContentType.Bible, entry => entry.ItemId == favorite.VerseId),
        SongResultViewModel song => Last(log, ProjectionContentType.Song, entry => entry.SourceId == song.SongId),
        _ => null
    };

    private static DateTime? Last(ProjectedTodayLog log, ProjectionContentType kind, Func<ProjectedTodayEntry, bool> same)
    {
        DateTime? last = null;
        foreach (var entry in log.Entries)
        {
            if (entry.Kind == kind && same(entry) && (last is null || entry.ProjectedAt > last))
            {
                last = entry.ProjectedAt;
            }
        }

        // The log empties itself at the next projection; a tick of yesterday must not stay after midnight.
        return last?.Date == log.Clock().Date ? last : null;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
