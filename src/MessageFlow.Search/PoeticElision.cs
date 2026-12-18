using System.Text.RegularExpressions;

namespace MessageFlow.Search;

/// <summary>
/// Song lyrics drop letters for the metre: "suff'ring", "o'er", "ev'ry", "heav'n". For the search
/// only (index and query alike) such a word is read as the full word. Possessives ("God's"),
/// contractions ("they're", "don't") and French or Swahili apostrophes ("l'amour", "pa'li") are
/// left as they are. Stored and projected text never goes through here.
/// </summary>
public static partial class PoeticElision
{
    // The dropped letters, where they are not the usual "e" (stem before the apostrophe, next letter).
    private static readonly Dictionary<(string Stem, char Next), string> DroppedLetters = new()
    {
        [("VICT", 'R')] = "O",
        [("MEM", 'R')] = "O",
        [("HIST", 'R')] = "O",
        [("IV", 'R')] = "O",
        [("FAV", 'R')] = "O",
        [("TEMP", 'R')] = "O",
        [("CALV", 'R')] = "A",
        [("SEP", 'R')] = "A",
        [("NAT", 'R')] = "U",
        [("CONQ", 'R')] = "UE",
        [("CONQU", 'R')] = "E",
        [("PRIS", 'N')] = "O",
        [("PARD", 'N')] = "O",
        [("BECK", 'N')] = "O",
        [("REAS", 'N')] = "O",
        [("PERS", 'N')] = "O",
        [("SORR", 'W')] = "O",
        [("FAM", 'L')] = "I",
        [("LIT", 'L')] = "T",
        [("BRO", 'T')] = "UGH",
        [("THO", 'T')] = "UGH",
        // Swahili "shuk'rani" is "shukrani".
        [("SHUK", 'R')] = string.Empty
    };

    private static readonly HashSet<string> Pronouns = ["THEY", "THAT", "WHAT", "IT", "HOW"];

    private static readonly HashSet<string> AuxiliariesBeforeSt = ["WOULD", "COULD", "SHOULD", "DID", "HAD", "CAN", "BID"];

    public static string Expand(string value) => ElidedWord().Replace(value, match =>
    {
        var stem = match.Groups[1].Value;
        var rest = match.Groups[2].Value;
        var dropped = Dropped(stem.ToUpperInvariant(), rest.ToUpperInvariant());
        return dropped is null ? match.Value : stem + dropped + rest;
    });

    /// <summary>The letters the apostrophe stands for, or null when it is not a poetic elision.</summary>
    private static string? Dropped(string stem, string rest)
    {
        if (DroppedLetters.TryGetValue((stem, rest[0]), out var known))
        {
            return known;
        }

        switch (stem)
        {
            case "O" when rest[0] == 'E': // o'er, o'ershadowed
                return "V";
            case "O" when rest[0] == 'V':
                return string.Empty;
            case "TH": // th'eternal
                return "E ";
            case "WHER" or "WHAT" or "WHEN" when rest == "ER":
                return "EV";
        }

        // e'er, ne'er, where'er, e'en
        if (stem[^1] == 'E' && (rest is "E" or "EN" || rest.StartsWith("ER", StringComparison.Ordinal)))
        {
            return "V";
        }

        // English drops the vowel after a consonant; "l'", "qu'", "pa'" and the like end here.
        if (stem.Length < 2 || !char.IsAsciiLetter(stem[^1]) || "AEIOU".Contains(stem[^1]))
        {
            return null;
        }

        return rest switch
        {
            "RE" or "LL" or "NT" => null, // they're, they'll, did'nt
            "D" => Pronouns.Contains(stem) ? null : "E", // ransom'd
            "ST" => AuxiliariesBeforeSt.Contains(stem) ? string.Empty : "E", // lov'st, would'st
            _ => rest[0] is 'R' or 'N' or 'L' ? "E" : null // suff'ring, heav'n, trav'ling
        };
    }

    [GeneratedRegex(@"(?<![\p{L}\p{M}])([\p{L}\p{M}]+)['’‘ʼ`´′]([\p{L}\p{M}]+)")]
    private static partial Regex ElidedWord();
}
