namespace MessageFlow.Core.Sermons;

using MessageFlow.Core.ContentSources;

public sealed class Sermon
{
    /// <summary>
    /// <see cref="ContentType"/> of a document whose stored text could not be checked against its
    /// source (for example a PDF printed in a font no reader can decode). It is kept in the database
    /// for review but never listed, searched or projected until someone has checked it.
    /// </summary>
    public const string NeedsReviewContentType = "NeedsReview";

    public int Id { get; set; }

    public int AuthorId { get; set; }

    public int? ContentSourceId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string SermonCode { get; set; } = string.Empty;

    public int Year { get; set; }

    public DateTime? Date { get; set; }

    public string? Location { get; set; }

    public string Language { get; set; } = "en";

    /// <summary>
    /// Document type for this specific record (Sermon, CircularLetter, Meeting, Book, ...).
    /// A single content source may hold several types, so the type belongs to the document
    /// rather than to <see cref="ContentSource.SourceType"/>. Null means "not yet classified";
    /// callers fall back to the owning source's <see cref="ContentSource.SourceType"/>.
    /// </summary>
    public string? ContentType { get; set; }

    public string SourceFilePath { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Author? Author { get; set; }

    public ContentSource? ContentSource { get; set; }

    public ICollection<SermonParagraph> Paragraphs { get; set; } = new List<SermonParagraph>();
}
