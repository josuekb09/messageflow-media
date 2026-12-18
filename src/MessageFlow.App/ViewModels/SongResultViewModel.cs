using MessageFlow.Search;
using MessageFlow.App.Localization;

namespace MessageFlow.App.ViewModels;

public sealed class SongResultViewModel
{
    public SongResultViewModel(SongSearchResult result)
    {
        SongId = result.SongId;
        MatchedSectionId = result.MatchedSectionId;
        Title = result.Title;
        SourceFolder = result.SourceFolder;
        FileName = result.FileName;
        SourceFilePath = result.SourceFilePath;
        WarningSummary = result.WarningSummary;
        SectionLabel = CardLabels.SongSection(result.SectionLabel);
        LyricSnippet = result.LyricSnippet;
        MusicalKey = result.MusicalKey ?? string.Empty;
    }

    /// <summary>Songbook key, for the operator only (never projected).</summary>
    public string MusicalKey { get; }

    public bool HasMusicalKey => !string.IsNullOrWhiteSpace(MusicalKey);

    public string MusicalKeyText => HasMusicalKey ? Loc.F("Song_KeyLabel", MusicalKey) : string.Empty;

    public int SongId { get; }

    /// <summary>Written by the church itself (1.0.13 F5), not part of the library.</summary>
    public bool IsChurchSong => SongId < 0;

    public int? MatchedSectionId { get; }

    public string Title { get; }

    public string SourceFolder { get; }

    public string FileName { get; }

    public string SourceFilePath { get; }

    public string WarningSummary { get; }

    public string SectionLabel { get; }

    public string LyricSnippet { get; }

    public bool HasWarnings => !string.IsNullOrWhiteSpace(WarningSummary);

    public string SourceDisplay =>
        string.IsNullOrWhiteSpace(SourceFolder) ? Loc.T("Nav_Songs") : SourceFolder;

    public string MetaLine =>
        string.Join(" | ", new[] { SourceDisplay, MusicalKeyText, SectionLabel }.Where(part => !string.IsNullOrWhiteSpace(part)));

    public string TooltipText =>
        string.IsNullOrWhiteSpace(WarningSummary)
            ? SourceFilePath
            : $"{SourceFilePath}{Environment.NewLine}{WarningSummary}";
}
