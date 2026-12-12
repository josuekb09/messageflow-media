namespace MessageFlow.App.Infrastructure;

/// <summary>
/// "Previous" must show the screen that was on the projector just before. When a long paragraph
/// is cut into several screens, going back from the first screen of a paragraph must open the
/// previous paragraph on its LAST screen (1.0.12 night check: 30 x next then 30 x previous came
/// back three paragraphs too far, because previous always opened a paragraph on its first screen).
/// The request is kept only for a short time, so a later click on another paragraph still opens
/// it on its first screen.
/// </summary>
public sealed class PreviousScreenRequest
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(3);
    private DateTime? requestedAtUtc;

    /// <summary>Called just before the keyboard moves to the previous paragraph, verse or song part.</summary>
    public void Mark(DateTime nowUtc) => requestedAtUtc = nowUtc;

    /// <summary>True once, if a previous move was asked for a moment ago; the request is then forgotten.</summary>
    public bool Consume(DateTime nowUtc)
    {
        var asked = requestedAtUtc is { } at && nowUtc - at <= Lifetime && nowUtc >= at;
        requestedAtUtc = null;
        return asked;
    }

    /// <summary>The screen to show when new content arrives on the projector.</summary>
    public static int StartPage(bool fromPrevious, int pageCount) =>
        fromPrevious && pageCount > 0 ? pageCount - 1 : 0;
}
