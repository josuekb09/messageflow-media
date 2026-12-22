namespace MessageFlow.App;

/// <summary>
/// 1.0.13 final audit: on a small or enlarged screen (1920x1080 at 150 %), the right panel was
/// taller than the window in an open sermon and Next, Previous, Favourite and the background
/// choice were cut off with no way to reach them. The buttons come first. F3: "Already projected"
/// is one thin line, closed on a small screen; the operator opens it and drags its height.
/// </summary>
public static class RightPanelLayout
{
    public const double CompactBelow = 640;

    /// <summary>
    /// 1.0.14: below this height, a search in the sermon together with the page buttons left no room
    /// for the paragraph itself. Everything around the text is then drawn closer, no button removed.
    /// </summary>
    public const double TightBelow = 560;

    /// <summary>1366x768 at 125 % and 1280x720 at 150 %: the smallest screens in use.</summary>
    public const double SmallestBelow = 440;

    public const double ListMaxHeight = 150;

    /// <summary>Header, line, drag handle and margins of "Already projected".</summary>
    public const double ListFrame = 48;

    /// <summary>An opened list always shows at least two lines; the buttons then scroll if they must.</summary>
    public const double ListMinHeight = 62;

    /// <summary>Margins of the preview between the two.</summary>
    private const double PreviewMargins = 16;

    private const double PreviewRoomy = 90;
    private const double PreviewSmallest = 40;

    /// <summary>Two lines of buttons, when the operator opens the list in a very small window.</summary>
    private const double ActionsSmallest = 70;

    /// <param name="List">Height allowed for the list; 0 = closed, only its header shows.</param>
    /// <param name="Actions">Height allowed for the buttons; they scroll when they need more.</param>
    public readonly record struct Sizes(bool Compact, double List, double Actions);

    /// <param name="open">What the operator chose; null: open only where there is room.</param>
    /// <param name="height">The height the operator dragged the list to.</param>
    public static Sizes Compute(double panel, double top, double actions, bool? open = null, double? height = null)
    {
        var compact = panel < CompactBelow;
        var left = panel - top - actions - PreviewMargins - ListFrame;
        var list = 0.0;
        if (open ?? !compact)
        {
            // On a small screen the list and the preview share what is left; the text is also in the middle panel.
            var usual = Math.Min(ListMaxHeight, compact ? left * 0.6 : left - PreviewRoomy);
            list = Math.Clamp(height ?? usual, ListMinHeight, Math.Max(ListMinHeight, left - PreviewSmallest));
        }

        return new Sizes(compact, list, Math.Max(ActionsSmallest, panel - top - PreviewMargins - ListFrame - list));
    }
}
