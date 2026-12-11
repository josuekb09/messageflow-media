using MessageFlow.App.Localization;
using MessageFlow.Data;
using MessageFlow.Search;
using Microsoft.EntityFrameworkCore;

namespace MessageFlow.App.ViewModels;

/// <summary>
/// 1.0.12, operator feedback "finding a sermon is hard": the sermon search box now first finds
/// documents by title, date, code or place (typo tolerant, ranked, see <see cref="SermonFinder"/>),
/// and shows them above the paragraphs that contain the words.
/// </summary>
public sealed partial class MainViewModel
{
    /// <summary>Title matches weaker than this (about three words in four) are not shown.</summary>
    private const double SermonTitleMatchFloor = 2.8;

    private bool searchAllLanguages;

    /// <summary>
    /// Off by default: a French search returns French content only (same for English and
    /// Kiswahili). When on, sermons of every language are searched.
    /// </summary>
    public bool SearchAllLanguages
    {
        get => searchAllLanguages;
        set
        {
            if (SetProperty(ref searchAllLanguages, value))
            {
                QueueSearch();
            }
        }
    }

    /// <summary>The "This sermon" chip is lit while words are being found inside the open sermon.</summary>
    public bool IsThisSermonScope => !string.IsNullOrWhiteSpace(SermonWithinSearchText);

    /// <summary>
    /// "This sermon" (chip or Ctrl+F): opens the selected sermon for reading if needed, so the
    /// find bar searches inside it. False when no sermon is selected.
    /// </summary>
    public bool PrepareThisSermonFind()
    {
        if (IsSermonReadingMode)
        {
            return true;
        }

        if (SelectedSermon is { } sermon && OpenSermonCommand.CanExecute(sermon))
        {
            OpenSermonCommand.Execute(sermon);
            return true;
        }

        StatusText = Loc.T("Scope_ThisSermonNone");
        return false;
    }

    private async Task<IReadOnlyList<SearchResult>> FindSermonsByTitleAsync(
        MessageFlowDbContext dbContext,
        SearchSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(snapshot.QueryText))
        {
            return [];
        }

        var catalog = await SermonCatalog.GetAsync(dbContext.Database.GetDbConnection(), cancellationToken);
        var visible = snapshot.VisibleContentSourceIds?.ToHashSet();
        var matches = SermonFinder.Find(
                catalog,
                snapshot.QueryText,
                snapshot.AllLanguages ? null : snapshot.Language,
                author: null,
                maxResults: 25,
                filter: entry =>
                    (visible is null || entry.ContentSourceId is { } id && visible.Contains(id)) &&
                    (snapshot.ContentSourceId is null || entry.ContentSourceId == snapshot.ContentSourceId) &&
                    (snapshot.Year is null || entry.Year == snapshot.Year))
            .Where(match => match.Kind is not SermonMatchKind.Title and not SermonMatchKind.Place || match.Score >= SermonTitleMatchFloor)
            .ToList();
        if (matches.Count == 0)
        {
            return [];
        }

        var ids = matches.Select(match => match.Entry.SermonId).ToList();
        var firstNumbers = await dbContext.SermonParagraphs
            .AsNoTracking()
            .Where(paragraph => ids.Contains(paragraph.SermonId))
            .GroupBy(paragraph => paragraph.SermonId)
            .Select(group => new { SermonId = group.Key, Number = group.Min(paragraph => paragraph.ParagraphNumber) })
            .ToListAsync(cancellationToken);

        var results = new List<SearchResult>(matches.Count);
        foreach (var match in matches)
        {
            var first = firstNumbers.FirstOrDefault(item => item.SermonId == match.Entry.SermonId);
            if (first is null)
            {
                continue;
            }

            var row = await dbContext.SermonParagraphs
                .AsNoTracking()
                .Where(paragraph => paragraph.SermonId == match.Entry.SermonId && paragraph.ParagraphNumber == first.Number)
                .Select(paragraph => new
                {
                    paragraph.Id,
                    paragraph.ParagraphNumber,
                    paragraph.Text,
                    paragraph.PageNumber,
                    paragraph.Sermon!.SourceFilePath,
                    Author = paragraph.Sermon.Author != null ? paragraph.Sermon.Author.DisplayName : "",
                    Source = paragraph.Sermon.ContentSource != null ? paragraph.Sermon.ContentSource.DisplayName : "",
                    SourceType = paragraph.Sermon.ContentSource != null ? paragraph.Sermon.ContentSource.SourceType : "",
                    paragraph.Sermon.ContentType
                })
                .FirstOrDefaultAsync(cancellationToken);
            if (row is null)
            {
                continue;
            }

            var preview = row.Text.Length > 220 ? row.Text[..220] + "…" : row.Text;
            results.Add(new SearchResult(
                match.Entry.SermonId,
                row.Id,
                match.Entry.Title,
                match.Entry.Code,
                match.Entry.Year,
                row.ParagraphNumber,
                preview,
                row.Text,
                row.SourceFilePath,
                row.PageNumber,
                row.Author,
                row.Source,
                row.SourceType,
                row.ContentType ?? row.SourceType,
                match.Entry.Language));
        }

        return results;
    }

    /// <summary>Documents found by title, date, code or place come first; text matches follow.</summary>
    private static IReadOnlyList<SearchResult> MergeTitleHits(IReadOnlyList<SearchResult> titleHits, IReadOnlyList<SearchResult> textHits)
    {
        if (titleHits.Count == 0)
        {
            return textHits;
        }

        var titled = titleHits.Select(hit => hit.SermonId).ToHashSet();
        var merged = new List<SearchResult>(titleHits.Count + textHits.Count);
        merged.AddRange(titleHits);

        // Text matches inside a sermon already listed by title stay with it (they keep the
        // sermon's place); paragraphs of other sermons follow in their own order.
        merged.AddRange(textHits.Where(hit => titled.Contains(hit.SermonId) && titleHits.All(title => title.ParagraphId != hit.ParagraphId)));
        merged.AddRange(textHits.Where(hit => !titled.Contains(hit.SermonId)));
        return merged;
    }
}
