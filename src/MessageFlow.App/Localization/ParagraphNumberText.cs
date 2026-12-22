using MessageFlow.Data;

namespace MessageFlow.App.Localization;

/// <summary>1.0.14: the paragraph number as the operator reads it in the PDF.</summary>
public static class ParagraphNumberText
{
    /// <summary>"17", "264-265" (two printed paragraphs in one), "17 (continued)" or "(no printed number)".</summary>
    public static string Of(int paragraphId, int storedNumber)
    {
        if (PrintedParagraphNumbers.For(paragraphId) is not { } printed)
        {
            return storedNumber.ToString();
        }

        if (printed.Numbers.Count == 0)
        {
            return Loc.T("Number_NotPrinted");
        }

        var number = string.Join("-", printed.Numbers);
        return printed.IsContinuation ? Loc.F("Number_Continued", number) : number;
    }
}
