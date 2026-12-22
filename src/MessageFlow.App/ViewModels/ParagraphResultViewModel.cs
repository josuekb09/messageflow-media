using MessageFlow.App.Controls;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.Search;

namespace MessageFlow.App.ViewModels;

public sealed class ParagraphResultViewModel : ObservableObject
{
    private bool isFavorite;

    public ParagraphResultViewModel(SearchResult result)
        : this(
            result.SermonId,
            result.ParagraphId,
            result.SermonTitle,
            result.SermonCode,
            result.Year,
            result.ParagraphNumber,
            result.ParagraphTextPreview,
            result.FullParagraphText,
            result.SourceFilePath,
            result.PageNumber,
            result.AuthorDisplayName,
            result.SourceDisplayName,
            result.SourceType,
            result.ContentType,
            result.Language)
    {
    }

    public ParagraphResultViewModel(
        int sermonId,
        int paragraphId,
        string sermonTitle,
        string sermonCode,
        int year,
        int paragraphNumber,
        string paragraphTextPreview,
        string fullParagraphText,
        string sourceFilePath,
        int? pageNumber,
        string authorDisplayName = "",
        string sourceDisplayName = "",
        string sourceType = "",
        string contentType = "",
        string language = "")
    {
        SermonId = sermonId;
        ParagraphId = paragraphId;
        SermonTitle = sermonTitle;
        SermonCode = sermonCode;
        Year = year;
        ParagraphNumber = paragraphNumber;
        FullParagraphText = ParagraphDisplayTextCleaner.Clean(fullParagraphText);
        ParagraphTextPreview = ParagraphDisplayTextCleaner.CreatePreview(
            string.IsNullOrWhiteSpace(FullParagraphText) ? paragraphTextPreview : FullParagraphText);
        CardText = ParagraphTextPreview;
        SourceFilePath = sourceFilePath;
        PageNumber = pageNumber;
        AuthorDisplayName = authorDisplayName;
        SourceDisplayName = sourceDisplayName;
        SourceType = sourceType;
        ContentType = contentType;
        Language = language;
    }

    public int SermonId { get; }

    public int ParagraphId { get; }

    public string SermonTitle { get; }

    public string SermonCode { get; }

    public int Year { get; }

    /// <summary>The place of the paragraph in the stored sermon. Shown to nobody: see <see cref="NumberText"/>.</summary>
    public int ParagraphNumber { get; }

    /// <summary>1.0.14: the number printed in the PDF.</summary>
    public string NumberText => ParagraphNumberText.Of(ParagraphId, ParagraphNumber);

    public string ParagraphTextPreview { get; }

    /// <summary>
    /// 1.0.14: the text on the card. The start of the paragraph; when the words searched are
    /// further on, the piece of the paragraph around them, so the operator always sees them.
    /// </summary>
    public string CardText { get; private set; }

    /// <summary>The words found, in <see cref="CardText"/> ("start+length ..."); empty when the paragraph is not a match.</summary>
    public string CardMatchRanges { get; private set; } = string.Empty;

    /// <summary>The words found, in <see cref="FullParagraphText"/>.</summary>
    public string MatchRanges { get; private set; } = string.Empty;

    /// <summary>Marks the words of <paramref name="query"/> in this paragraph; null takes the marks away.</summary>
    public void MarkMatch(string? query)
    {
        var (cardText, cardRanges, fullRanges) = (ParagraphTextPreview, string.Empty, string.Empty);
        var found = string.IsNullOrWhiteSpace(query) ? [] : HighlightedTextBlock.FindPhraseMatches(FullParagraphText, query);
        if (found.Count > 0)
        {
            fullRanges = Ranges(found);
            var (start, length) = found[0];
            var shown = ParagraphTextPreview.TrimEnd('.').Length;
            if (start + length <= shown && string.CompareOrdinal(ParagraphTextPreview, 0, FullParagraphText, 0, start + length) == 0)
            {
                cardRanges = Ranges(found.Where(range => range.Start + range.Length <= shown &&
                    string.CompareOrdinal(ParagraphTextPreview, 0, FullParagraphText, 0, range.Start + range.Length) == 0));
            }
            else
            {
                (cardText, var at) = SermonPhraseSearch.Excerpt(FullParagraphText, start, length, context: 60);
                var shift = at - start;
                var end = cardText.EndsWith(" …", StringComparison.Ordinal) ? cardText.Length - 2 : cardText.Length;
                cardRanges = Ranges(found
                    .Select(range => (Start: range.Start + shift, range.Length))
                    .Where(range => range.Start >= 0 && range.Start + range.Length <= end));
            }
        }

        if (cardText != CardText || cardRanges != CardMatchRanges || fullRanges != MatchRanges)
        {
            (CardText, CardMatchRanges, MatchRanges) = (cardText, cardRanges, fullRanges);
            OnPropertyChanged(nameof(CardText));
            OnPropertyChanged(nameof(CardMatchRanges));
            OnPropertyChanged(nameof(MatchRanges));
        }
    }

    private static string Ranges(IEnumerable<(int Start, int Length)> ranges) =>
        string.Join(' ', ranges.Select(range => FormattableString.Invariant($"{range.Start}+{range.Length}")));

    public string FullParagraphText { get; }

    public string SourceFilePath { get; }

    public int? PageNumber { get; }

    /// <summary>"Paragraph 12" in the menu language (it was always English before 1.0.12).</summary>
    public string ParagraphLabel => Loc.F("Sermon_ParagraphLabel", NumberText);

    /// <summary>"Page 3" in the menu language; empty when the page is not known.</summary>
    public string PageLabel => PageNumber is { } page ? Loc.F("Card_Page", page) : string.Empty;

    public string AuthorDisplayName { get; }

    public string SourceDisplayName { get; }

    public string SourceType { get; }

    /// <summary>Type of this document: Sermon, CircularLetter, Meeting or Book.</summary>
    public string ContentType { get; }

    /// <summary>Content language of the document, not the language of the UI.</summary>
    public string Language { get; }

    public string ContentSourceDisplay =>
        string.IsNullOrWhiteSpace(SourceDisplayName) ? MessageFlow.App.Localization.Loc.T("Source_LocalLibrary") : SourceDisplayName;

    /// <summary>
    /// The document's own type when it has one, falling back to the library's declared type for
    /// records imported before types were recorded per document.
    /// </summary>
    public string EffectiveContentType =>
        string.IsNullOrWhiteSpace(ContentType) ? SourceType : ContentType;

    public string ContentTypeDisplay => CardLabels.ContentType(EffectiveContentType);

    public bool IsCircularLetter =>
        string.Equals(EffectiveContentType, "CircularLetter", StringComparison.OrdinalIgnoreCase) ||
        SermonTitle.StartsWith("Circular Letter", StringComparison.OrdinalIgnoreCase) ||
        SermonCode.StartsWith("CL-", StringComparison.OrdinalIgnoreCase);

    public string DateDisplay
    {
        get
        {
            if (IsCircularLetter)
            {
                const string prefix = "Circular Letter - ";
                if (SermonTitle.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return SermonTitle[prefix.Length..].Trim();
                }
            }

            return Year > 0 ? Year.ToString() : string.Empty;
        }
    }

    public string MetadataLine
    {
        get
        {
            if (IsCircularLetter)
            {
                var circularParts = new List<string> { CardLabels.ContentType("CircularLetter") };
                if (!string.IsNullOrWhiteSpace(DateDisplay))
                {
                    circularParts.Add(DateDisplay);
                }

                if (!string.IsNullOrWhiteSpace(AuthorDisplayName))
                {
                    circularParts.Add(AuthorDisplayName);
                }

                return string.Join(" | ", circularParts);
            }

            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(SermonCode))
            {
                parts.Add(SermonCode);
            }

            if (Year > 0)
            {
                parts.Add(Year.ToString());
            }

            if (!string.IsNullOrWhiteSpace(AuthorDisplayName))
            {
                parts.Add(Loc.F("Card_Author", CardLabels.Person(AuthorDisplayName)));
            }

            if (!string.IsNullOrWhiteSpace(SourceDisplayName))
            {
                parts.Add(Loc.F("Card_Source", CardLabels.Person(SourceDisplayName)));
            }

            return string.Join(" | ", parts);
        }
    }

    public bool IsFavorite
    {
        get => isFavorite;
        set => SetProperty(ref isFavorite, value);
    }
}
