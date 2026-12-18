using System.Text.RegularExpressions;

namespace MessageFlow.Core.ChurchSongs;

public enum ChurchSlideKind
{
    Verse,
    Chorus,
    Bridge
}

/// <summary>How one slide looks. The defaults are exactly how the songs of the library look.</summary>
public sealed record ChurchSlideStyle
{
    public static ChurchSlideStyle Default { get; } = new();

    /// <summary>1 = automatic, as for the other songs; the text always still fits on the screen.</summary>
    public double Size { get; init; } = 1;

    public bool Bold { get; init; } = true;

    public bool Italic { get; init; }

    /// <summary>"left", "center" or "right".</summary>
    public string Align { get; init; } = "center";

    /// <summary>#RRGGBB; null = the colour of the background's theme.</summary>
    public string? TextColor { get; init; }

    /// <summary>Background theme; null = the background of the other songs.</summary>
    public string? ThemeId { get; init; }
}

public sealed record ChurchSlide(ChurchSlideKind Kind, string Text)
{
    public ChurchSlideStyle Style { get; init; } = ChurchSlideStyle.Default;
}

/// <summary>A song the church wrote itself. It stays on this PC, outside the library database.</summary>
public sealed record ChurchSong
{
    /// <summary>0 until it is saved.</summary>
    public int Id { get; init; }

    public Guid Guid { get; init; } = Guid.NewGuid();

    public string Title { get; init; } = string.Empty;

    /// <summary>en, fr or sw.</summary>
    public string Language { get; init; } = "en";

    public string MusicalKey { get; init; } = string.Empty;

    public string Author { get; init; } = string.Empty;

    public bool RepeatChorus { get; init; }

    public IReadOnlyList<ChurchSlide> Slides { get; init; } = [];

    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>The slides in the order they are projected; Number counts the verses (and the bridges) from 1.</summary>
    public IReadOnlyList<(ChurchSlide Slide, int Number)> InOrder()
    {
        var chorus = RepeatChorus
            ? Slides.SkipWhile(slide => slide.Kind != ChurchSlideKind.Chorus).TakeWhile(slide => slide.Kind == ChurchSlideKind.Chorus).ToList()
            : [];
        var order = new List<(ChurchSlide, int)>();
        int verses = 0, bridges = 0;
        for (var i = 0; i < Slides.Count; i++)
        {
            var slide = Slides[i];
            order.Add((slide, slide.Kind switch
            {
                ChurchSlideKind.Verse => ++verses,
                ChurchSlideKind.Bridge => ++bridges,
                _ => 0
            }));
            if (slide.Kind == ChurchSlideKind.Verse && (i + 1 == Slides.Count || Slides[i + 1].Kind != ChurchSlideKind.Chorus))
            {
                order.AddRange(chorus.Select(repeated => (repeated, 0)));
            }
        }

        return order;
    }

    /// <summary>Same words, same look: used to skip a song already here when a file is imported.</summary>
    public bool SameContent(ChurchSong other) =>
        Title == other.Title && Language == other.Language && MusicalKey == other.MusicalKey && Author == other.Author &&
        RepeatChorus == other.RepeatChorus && Slides.SequenceEqual(other.Slides);
}

/// <summary>Cuts pasted lyrics into slides at the blank lines. The words are never changed.</summary>
public static partial class LyricsSplitter
{
    public static IReadOnlyList<ChurchSlide> Split(string? lyrics)
    {
        var blocks = new List<(ChurchSlideKind? Kind, List<string> Lines)>();
        ChurchSlideKind? announced = null;
        List<string>? current = null;
        foreach (var line in (lyrics ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                current = null;
            }
            else if (current is null && HeadingOf(line) is { } kind)
            {
                // "Chorus", "Couplet 2:", "[Kiitikio]": says what follows, and is not sung.
                announced = kind;
            }
            else if (current is null)
            {
                blocks.Add((announced, current = [line.TrimEnd()]));
                announced = null;
            }
            else
            {
                current.Add(line.TrimEnd());
            }
        }

        // Without headings, a block that comes back word for word is the chorus.
        var texts = blocks.Select(block => string.Join("\n", block.Lines)).ToList();
        var noHeadings = blocks.All(block => block.Kind is null);
        return blocks.Select((block, i) => new ChurchSlide(
            block.Kind ?? (noHeadings && texts.Count(text => string.Equals(text, texts[i], StringComparison.OrdinalIgnoreCase)) > 1 ? ChurchSlideKind.Chorus : ChurchSlideKind.Verse),
            texts[i])).ToList();
    }

    private static ChurchSlideKind? HeadingOf(string line)
    {
        var match = Heading().Match(line);
        return !match.Success ? null
            : match.Groups["chorus"].Success ? ChurchSlideKind.Chorus
            : match.Groups["bridge"].Success ? ChurchSlideKind.Bridge
            : ChurchSlideKind.Verse;
    }

    [GeneratedRegex(@"^\s*[\[(]?\s*(?:(?<verse>verse|couplet|strophe|ubeti|beti)|(?<chorus>chorus|refrain|ch(?:oe|œ)ur|kiitikio|pambio)|(?<bridge>bridge|pont|daraja))\s*\d*\s*[\])]?\s*[:.\-]?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Heading();
}
