using MessageFlow.App.Localization;

namespace MessageFlow.App.ViewModels;

/// <summary>
/// Words on the result cards, in the menu language: the type badge ("Sermon", "Meeting"…) and the
/// two library authors. The names are stored in English in the library; only their display is
/// translated (the stored metadata and the text are never changed).
/// </summary>
public static class CardLabels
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
