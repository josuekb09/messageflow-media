using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using MessageFlow.App.ViewModels;
using MessageFlow.Data;
using MessageFlow.Search;

namespace MessageFlow.App.Services;

/// <summary>One line of the "Already projected" column.</summary>
public sealed class ProjectedTodayEntry : INotifyPropertyChanged
{
    private bool isPinned;
    private int? itemId;
    private string detail = string.Empty;
    private DateTime projectedAt;

    public ProjectionContentType Kind { get; init; }

    /// <summary>Sermon, translation or song.</summary>
    public int? SourceId { get; init; }

    /// <summary>Paragraph, verse or song section (for a song: the last section projected).</summary>
    public int? ItemId
    {
        get => itemId;
        set => Set(ref itemId, value);
    }

    /// <summary>"Jean 3:16", "Frère Branham — La Semence §45", "Amazing Grace".</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>Translation, or the song section.</summary>
    public string Detail
    {
        get => detail;
        set => Set(ref detail, value);
    }

    public DateTime ProjectedAt
    {
        get => projectedAt;
        set
        {
            if (Set(ref projectedAt, value))
            {
                OnPropertyChanged(nameof(TimeText));
            }
        }
    }

    public string TimeText => ProjectedAt.ToString("HH:mm");

    public bool IsPinned
    {
        get => isPinned;
        set => Set(ref isPinned, value);
    }

    /// <summary>What is needed to show a verse again without a search.</summary>
    public BibleSearchResult? Verse { get; init; }

    /// <summary>What is needed to show a song again without a search.</summary>
    public SongSearchResult? Song { get; init; }

    /// <summary>Same sermon paragraph, same verse, or same song (any section).</summary>
    public bool SameItemAs(ProjectedTodayEntry other) =>
        Kind == other.Kind &&
        SourceId == other.SourceId &&
        (Kind == ProjectionContentType.Song || ItemId == other.ItemId);

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// 1.0.13 phase 6: what reached the church screen during this service, newest first, pinned
/// lines (star) above the others. It is kept on disk so a restart during the service loses
/// nothing. A new service starts empty (pinned lines stay): on another day, after
/// <see cref="ServiceGap"/> without any projection, or with the "New service" button.
/// </summary>
public sealed class ProjectedTodayLog
{
    public const int MaximumUnpinned = 150;

    /// <summary>No projection for this long: the next one belongs to a new service.</summary>
    public static readonly TimeSpan ServiceGap = TimeSpan.FromHours(4);

    /// <summary>What a reset took away, so "Undo" can put it back.</summary>
    public sealed record ServiceReset(IReadOnlyList<ProjectedTodayEntry> Entries, DateOnly Day, DateTime ServiceStart);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    private DateOnly day;

    public ProjectedTodayLog(Func<DateTime>? clock = null)
    {
        Clock = clock ?? (() => DateTime.Now);
        day = DateOnly.FromDateTime(Clock());
        ServiceStart = DateTime.MinValue;
    }

    /// <summary>
    /// When the current service began. Only lines projected since then carry a ✓; a pinned line
    /// kept from an earlier service stays in the list without one.
    /// </summary>
    public DateTime ServiceStart { get; private set; }

    /// <summary>The last projection of the current service, if any.</summary>
    public DateTime? LastProjection =>
        Entries.Where(entry => entry.ProjectedAt >= ServiceStart).Select(entry => (DateTime?)entry.ProjectedAt).Max();

    /// <summary>True when this line was projected during the current service.</summary>
    public bool InThisService(ProjectedTodayEntry entry) =>
        entry.ProjectedAt >= ServiceStart && DateOnly.FromDateTime(entry.ProjectedAt) == DateOnly.FromDateTime(Clock());

    /// <summary>Settings file; tests point it elsewhere. Null: nothing is written.</summary>
    public string? SettingsPath { get; set; } =
        Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "projected-today.json");

    public Func<DateTime> Clock { get; }

    public ObservableCollection<ProjectedTodayEntry> Entries { get; } = [];

    /// <summary>Adds a projection at the top (or moves it there when it was already projected today).</summary>
    public ProjectedTodayEntry Record(ProjectedTodayEntry entry)
    {
        StartNewServiceIfNeeded();
        var now = Clock();
        var existing = Entries.FirstOrDefault(candidate => candidate.SameItemAs(entry));
        if (existing is not null)
        {
            existing.ItemId = entry.ItemId;
            existing.Detail = entry.Detail;
            existing.ProjectedAt = now;
            Entries.Remove(existing);
            Entries.Insert(existing.IsPinned ? 0 : PinnedCount(), existing);
            Save();
            return existing;
        }

        entry.ProjectedAt = now;
        Entries.Insert(PinnedCount(), entry);
        while (Entries.Count(candidate => !candidate.IsPinned) > MaximumUnpinned)
        {
            Entries.Remove(Entries.Last(candidate => !candidate.IsPinned));
        }

        Save();
        return entry;
    }

    /// <summary>Star: a pinned line goes to the top and stays above the newer ones.</summary>
    public void TogglePin(ProjectedTodayEntry entry)
    {
        if (!Entries.Contains(entry))
        {
            return;
        }

        entry.IsPinned = !entry.IsPinned;
        Entries.Remove(entry);
        if (entry.IsPinned)
        {
            Entries.Insert(0, entry);
        }
        else
        {
            // Back among the others, by time.
            var index = PinnedCount();
            while (index < Entries.Count && Entries[index].ProjectedAt >= entry.ProjectedAt)
            {
                index++;
            }

            Entries.Insert(index, entry);
        }

        Save();
    }

    /// <summary>
    /// Starts a new service when the date changed, or when nothing was projected for
    /// <see cref="ServiceGap"/>. Returns true when the list was emptied.
    /// </summary>
    public bool StartNewServiceIfNeeded()
    {
        var now = Clock();
        var newDay = DateOnly.FromDateTime(now) != day;
        var quiet = LastProjection is { } last && now - last >= ServiceGap;
        if (!newDay && !quiet)
        {
            return false;
        }

        NewService();
        return true;
    }

    /// <summary>"New service": empties the list and the ✓ marks; pinned lines stay. History is not touched.</summary>
    public ServiceReset NewService()
    {
        var reset = new ServiceReset(Entries.ToList(), day, ServiceStart);
        var now = Clock();
        day = DateOnly.FromDateTime(now);
        ServiceStart = now;
        foreach (var entry in Entries.Where(entry => !entry.IsPinned).ToList())
        {
            Entries.Remove(entry);
        }

        Save();
        return reset;
    }

    /// <summary>"Undo": the list as it was before <see cref="NewService"/>.</summary>
    public void Undo(ServiceReset reset)
    {
        day = reset.Day;
        ServiceStart = reset.ServiceStart;
        Entries.Clear();
        foreach (var entry in reset.Entries)
        {
            Entries.Add(entry);
        }

        Save();
    }

    public void Load()
    {
        Entries.Clear();
        day = DateOnly.FromDateTime(Clock());
        ServiceStart = DateTime.MinValue;
        if (SettingsPath is null || !File.Exists(SettingsPath))
        {
            return;
        }

        try
        {
            var stored = JsonSerializer.Deserialize<StoredLog>(File.ReadAllText(SettingsPath), Json);
            if (stored is null)
            {
                return;
            }

            // Opened on another day: a new service; only the pinned lines come back.
            var sameDay = stored.Day == day;
            day = stored.Day;
            ServiceStart = stored.ServiceStart ?? DateTime.MinValue;

            foreach (var line in stored.Entries)
            {
                Entries.Add(new ProjectedTodayEntry
                {
                    Kind = line.Kind,
                    SourceId = line.SourceId,
                    ItemId = line.ItemId,
                    Label = line.Label,
                    Detail = line.Detail,
                    ProjectedAt = line.ProjectedAt,
                    IsPinned = line.IsPinned,
                    Verse = line.Verse,
                    Song = line.Song
                });
            }

            if (!sameDay)
            {
                NewService();
            }
            else
            {
                StartNewServiceIfNeeded();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            Entries.Clear();
        }
    }

    private int PinnedCount() => Entries.Count(candidate => candidate.IsPinned);

    private void Save()
    {
        if (SettingsPath is null)
        {
            return;
        }

        try
        {
            var stored = new StoredLog(day, ServiceStart, Entries.Select(entry => new StoredEntry(
                entry.Kind, entry.SourceId, entry.ItemId, entry.Label, entry.Detail, entry.ProjectedAt,
                entry.IsPinned, entry.Verse, entry.Song)).ToList());
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(stored, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The column still works for this session; only a restart would lose it.
        }
    }

    private sealed record StoredLog(DateOnly Day, DateTime? ServiceStart, List<StoredEntry> Entries);

    private sealed record StoredEntry(
        ProjectionContentType Kind,
        int? SourceId,
        int? ItemId,
        string Label,
        string Detail,
        DateTime ProjectedAt,
        bool IsPinned,
        BibleSearchResult? Verse,
        SongSearchResult? Song);
}
