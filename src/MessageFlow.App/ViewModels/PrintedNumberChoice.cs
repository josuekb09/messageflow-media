using MessageFlow.App.Localization;

namespace MessageFlow.App.ViewModels;

/// <summary>1.0.14: one of the places where the PDF prints the same paragraph number; the operator chooses.</summary>
public sealed record PrintedNumberChoice(ParagraphResultViewModel Paragraph, int Position, int Count)
{
    /// <summary>"1/2 - Page 4"</summary>
    public string Place =>
        $"{Position}/{Count}" + (Paragraph.PageLabel.Length > 0 ? $" - {Paragraph.PageLabel}" : string.Empty);

    /// <summary>The first words of the paragraph, to recognise the right place.</summary>
    public string Start
    {
        get
        {
            var text = Paragraph.FullParagraphText.Trim();
            var cut = text.Length > 90 ? text.LastIndexOf(' ', 90) : -1;
            return text.Length <= 90 ? text : text[..(cut > 40 ? cut : 90)] + " …";
        }
    }

    public string AccessibleName => $"{Paragraph.ParagraphLabel}, {Place}: {Start}";
}
