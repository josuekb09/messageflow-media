using System.Text.RegularExpressions;
using MessageFlow.App.Localization;
using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.App.ViewModels;

/// <summary>
/// Words on the result cards, in the menu language: the type badge ("Sermon", "Meeting"…) and the
/// two library authors. The names are stored in English in the library; only their display is
/// translated (the stored metadata and the text are never changed).
/// </summary>
public static partial class CardLabels
{
    public static string ContentType(string? contentType) => contentType switch
    {
        null or "" => string.Empty,
        "Sermon" or "SermonPdfCollection" => Loc.T("ContentType_Sermon"),
        "CircularLetter" => Loc.T("ContentType_CircularLetter"),
        "Meeting" => Loc.T("ContentType_Meeting"),
        "Book" => Loc.T("ContentType_Book"),
        _ => ContentSourceTypeOption.GetLabel(contentType)
    };

    /// <summary>"Verse 2", "Chorus", "Bridge"; 0 = without a number.</summary>
    public static string SongSlide(ChurchSlideKind kind, int number) => kind switch
    {
        ChurchSlideKind.Chorus => Loc.T("Song_Chorus"),
        ChurchSlideKind.Bridge => number < 2 ? Loc.T("Song_Bridge") : Loc.F("Song_BridgeNumber", number),
        _ => number < 1 ? Loc.T("Song_Verse") : Loc.F("Song_VerseNumber", number)
    };

    /// <summary>The library names its song parts in the language of their source; the menu language is shown.</summary>
    public static string SongSection(string? label)
    {
        var match = LibrarySongSectionRegex().Match(label ?? string.Empty);
        if (!match.Success)
        {
            return label ?? string.Empty;
        }

        var number = match.Groups["number"].Success ? int.Parse(match.Groups["number"].Value) : 0;
        var name = match.Groups["name"].Value switch
        {
            "Slide" => Loc.F("Song_SlideNumber", number),
            "Couplet" or "Verse" => SongSlide(ChurchSlideKind.Verse, number),
            _ => SongSlide(ChurchSlideKind.Chorus, 0)
        };
        return match.Groups["slide"].Success ? $"{name} - {Loc.F("Song_SlideNumber", int.Parse(match.Groups["slide"].Value))}" : name;
    }

    [GeneratedRegex(@"^(?:(?<name>Slide) (?<number>\d+)|(?<name>Couplet|Verse|Chorus|Refrain|Kiitikio)(?: (?<number>\d+))?(?: - Slide (?<slide>\d+))?)$")]
    private static partial Regex LibrarySongSectionRegex();

    public static string Person(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.Equals(trimmed, "Brother Branham", StringComparison.OrdinalIgnoreCase))
        {
            return Loc.T("Author_Branham");
        }

        return string.Equals(trimmed, "Brother Frank", StringComparison.OrdinalIgnoreCase)
            ? Loc.T("Author_Frank")
            : trimmed;
    }
}
