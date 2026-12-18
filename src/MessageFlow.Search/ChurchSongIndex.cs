using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.Search;

/// <param name="Rank">As in <see cref="SongSearchService"/>: 0 the title itself, 1 its start, 2 inside it, 3 the words.</param>
/// <param name="Order">Slide that matches (0 = the first), in the order they are projected.</param>
public sealed record ChurchSongHit(ChurchSong Song, int Rank, int Order);

/// <summary>1.0.13 F5: church songs found by the same rules as the other songs (accents, capitals, punctuation, elisions).</summary>
public sealed class ChurchSongIndex(IEnumerable<ChurchSong> songs)
{
    private readonly List<(ChurchSong Song, string Title, string[] Slides)> entries = songs
        .Select(song => (song, SongTextNormalizer.Normalize(song.Title), song.InOrder().Select(item => SongTextNormalizer.Normalize(item.Slide.Text)).ToArray()))
        .ToList();

    public IReadOnlyList<ChurchSong> Songs => entries.Select(entry => entry.Song).ToList();

    public ChurchSong? Find(int id) => entries.FirstOrDefault(entry => entry.Song.Id == id).Song;

    public IReadOnlyList<ChurchSongHit> Search(string text, string? language = null)
    {
        var wanted = SongTextNormalizer.Normalize(text);
        var hits = new List<ChurchSongHit>();
        foreach (var (song, title, slides) in entries)
        {
            if (language is not null && !string.Equals(song.Language, language, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var order = wanted.Length == 0 ? 0 : Array.FindIndex(slides, slide => slide.Contains(wanted, StringComparison.Ordinal));
            if (order >= 0 || title.Contains(wanted, StringComparison.Ordinal))
            {
                hits.Add(new ChurchSongHit(song, RankOf(title, wanted), Math.Max(0, order)));
            }
        }

        return hits.OrderBy(hit => hit.Rank).ThenBy(hit => hit.Song.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>The rank the library search gives a title, so the two lists can be put together.</summary>
    public static int RankOfTitle(string title, string text) => RankOf(SongTextNormalizer.Normalize(title), SongTextNormalizer.Normalize(text));

    private static int RankOf(string title, string wanted) =>
        wanted.Length == 0 || title == wanted ? 0
        : wanted.All(char.IsAsciiDigit) && title.StartsWith(wanted + " ", StringComparison.Ordinal) ? 0
        : title.StartsWith(wanted, StringComparison.Ordinal) ? 1
        : title.Contains(wanted, StringComparison.Ordinal) ? 2
        : 3;
}
