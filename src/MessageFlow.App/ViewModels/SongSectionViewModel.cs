using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.App.ViewModels;

public sealed class SongSectionViewModel
{
    public SongSectionViewModel(
        int sectionId,
        int songId,
        int sectionOrder,
        string sectionType,
        string sectionLabel,
        string text)
    {
        SectionId = sectionId;
        SongId = songId;
        SectionOrder = sectionOrder;
        SectionType = sectionType;
        SectionLabel = CardLabels.SongSection(sectionLabel);
        Text = text;
    }

    public int SectionId { get; }

    public int SongId { get; }

    public int SectionOrder { get; }

    /// <summary>"Section 2" in the menu language.</summary>
    public string SectionOrderLabel => MessageFlow.App.Localization.Loc.F("Card_Section", SectionOrder);

    public string SectionType { get; }

    public string SectionLabel { get; }

    public string Text { get; }

    public string PreviewText => Text;

    /// <summary>Look of a church-song slide; null for a library song.</summary>
    public ChurchSlideStyle? Style { get; init; }
}
