using System.Text.Json.Serialization;
using System.Windows;

namespace MessageFlow.App.FreePages;

public enum FreePageKind
{
    Text = 0,
    Image = 1,
    Video = 2
}

public enum FreePageImageMode
{
    /// <summary>The whole image is visible, with bars where the shapes differ.</summary>
    Fit = 0,

    /// <summary>The image covers the whole screen; edges may be cropped.</summary>
    Fill = 1
}

/// <summary>
/// A free page (announcement, welcome slide, picture, video). Saved as JSON in the MessageFlow
/// user-content folder; its media file is a copy kept beside it, never in the library database.
/// The text is kept exactly as typed or pasted.
/// </summary>
public sealed record FreePage
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; init; } = string.Empty;

    public FreePageKind Kind { get; init; } = FreePageKind.Text;

    public string Text { get; init; } = string.Empty;

    /// <summary>
    /// Optional reference (for example "John 1:5"), shown above the text in a smaller size with
    /// space below it, as the Bible projection shows a verse's reference. Empty = none.
    /// </summary>
    public string Reference { get; init; } = string.Empty;

    [JsonIgnore]
    public bool HasReference => !string.IsNullOrWhiteSpace(Reference);

    /// <summary>Share of the largest size that fits, 0.5 to 1 (1 = Auto, the largest).</summary>
    public double SizeFactor { get; init; } = 1.0;

    public bool IsBold { get; init; } = true;

    public TextAlignment Alignment { get; init; } = TextAlignment.Center;

    /// <summary>Media file name inside the free-pages media folder.</summary>
    public string? MediaFileName { get; init; }

    public FreePageImageMode ImageMode { get; init; } = FreePageImageMode.Fit;

    public bool VideoLoop { get; init; }

    public double VideoVolume { get; init; } = 0.8;

    /// <summary>Theme to draw the page on (step 3); null = the default black screen.</summary>
    public string? ThemeId { get; init; }

    public DateTimeOffset SavedAt { get; init; } = DateTimeOffset.Now;

    [JsonIgnore]
    public bool HasMedia => !string.IsNullOrWhiteSpace(MediaFileName);

    /// <summary>One line for the saved-pages list: the start of the text, or the media file.</summary>
    [JsonIgnore]
    public string Summary
    {
        get
        {
            if (Kind != FreePageKind.Text)
            {
                return System.IO.Path.GetFileName(MediaFileName ?? string.Empty);
            }

            var firstLine = Text.Replace("\r", string.Empty).Split('\n')
                .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? string.Empty;
            return firstLine.Trim();
        }
    }

    /// <summary>
    /// A page can go to the projector when it has something to show. A video goes only once the
    /// preview has opened it (or it is already on the projector): a file Windows cannot play is
    /// then caught in the editor and never leaves the congregation in front of an empty screen.
    /// </summary>
    public static bool CanProject(FreePageKind kind, string? text, string? mediaFileName, bool mediaFailed, bool videoOpened, bool alreadyLive) =>
        kind switch
        {
            FreePageKind.Text => !string.IsNullOrWhiteSpace(text),
            FreePageKind.Video => mediaFileName is not null && !mediaFailed && (videoOpened || alreadyLive),
            _ => mediaFileName is not null && !mediaFailed
        };

    /// <summary>
    /// 1.0.14: the media file a page of this kind may show. A picture kept from an image page is not
    /// played as a video once the page becomes a video page (the operator saw "could not be
    /// played"), nor a video shown as a picture; the editor keeps the file for a switch back.
    /// </summary>
    public static string? MediaFor(FreePageKind kind, string? mediaFileName) =>
        string.IsNullOrWhiteSpace(mediaFileName) ? null : kind switch
        {
            FreePageKind.Image when FreePageStore.IsImageFile(mediaFileName) => mediaFileName,
            FreePageKind.Video when FreePageStore.IsVideoFile(mediaFileName) => mediaFileName,
            _ => null
        };

    /// <summary>
    /// True when the projector plays the video of the page being edited: same page and same file.
    /// A new video pasted into the page on the projector stays in the preview (and the controls
    /// drive the preview) until the operator projects it.
    /// </summary>
    public static bool PlaysSameVideo(FreePage? live, Guid draftId, string? draftMediaFileName) =>
        live is { Kind: FreePageKind.Video } && live.Id == draftId
        && string.Equals(live.MediaFileName, draftMediaFileName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Same page content (the save time is ignored).</summary>
    public bool SameContent(FreePage? other) =>
        other is not null && this with { SavedAt = default } == other with { SavedAt = default };
}
