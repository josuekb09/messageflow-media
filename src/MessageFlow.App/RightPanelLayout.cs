namespace MessageFlow.App;

/// <summary>
/// 1.0.13 final audit: on a small or enlarged screen (1920x1080 at 150 %), the right panel was
/// taller than the window in an open sermon and Next, Previous, Favourite and the background
/// choice were cut off with no way to reach them. The buttons now come first: the "already
/// projected" list takes what is left, and the buttons scroll only when even that is not enough.
/// </summary>
public static class RightPanelLayout
{
    public const double CompactBelow = 640;
    public const double ListMaxHeight = 150;

    /// <summary>Title, line and margins around the "already projected" list.</summary>
    public const double ListFrame = 46;

    /// <summary>Less than one whole line of the list is not worth showing.</summary>
    public const double ListMinHeight = 30;

    /// <summary>Margins of the preview between the two.</summary>
    private const double PreviewMargins = 16;

    private const double PreviewRoomy = 90;

    /// <param name="List">Height allowed for the list; 0 hides the whole "already projected" block.</param>
    /// <param name="Actions">Height allowed for the buttons; they scroll when they need more.</param>
    public readonly record struct Sizes(bool Compact, double List, double Actions);

    public static Sizes Compute(double panel, double top, double actions)
    {
        var compact = panel < CompactBelow;
        var left = panel - top - actions - PreviewMargins - ListFrame;
        // On a small screen the list and the preview share what is left; the text is also in the middle panel.
        var list = Math.Min(ListMaxHeight, compact ? left * 0.6 : left - PreviewRoomy);
        return new Sizes(compact, list >= ListMinHeight ? list : 0, Math.Max(120, panel - top - PreviewMargins));
    }
}
