using System.Data.Common;
using System.Globalization;

namespace MessageFlow.Search;

/// <summary>
/// Reads the metadata of every document once (title, code, date, place, language, author) for
/// <see cref="SermonFinder"/>. About 3,000 small rows: a few hundred kilobytes, read in well
/// under a second, and kept until the library changes. Only SELECTs are issued.
/// </summary>
public static class SermonCatalog
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static IReadOnlyList<SermonCatalogEntry>? cached;
    private static string? cachedKey;

    /// <summary>Forgets the cached catalog (after an import or a library repair).</summary>
    public static void Invalidate()
    {
        cached = null;
        cachedKey = null;
    }

    public static async Task<IReadOnlyList<SermonCatalogEntry>> GetAsync(
        DbConnection connection,
        CancellationToken cancellationToken = default)
    {
        var key = connection.DataSource;
        if (cached is not null && cachedKey == key)
        {
            return cached;
        }

        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (cached is not null && cachedKey == key)
            {
                return cached;
            }

            var loaded = await LoadAsync(connection, cancellationToken);
            cached = loaded;
            cachedKey = key;
            return loaded;
        }
        finally
        {
            Gate.Release();
        }
    }

    public static async Task<IReadOnlyList<SermonCatalogEntry>> LoadAsync(
        DbConnection connection,
        CancellationToken cancellationToken = default)
    {
        var opened = false;
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
            opened = true;
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                SELECT s.Id, s.Title, s.SermonCode, s.Year, s.Date, s.Location, s.Language,
                       COALESCE(a.DisplayName, ''), s.ContentSourceId
                FROM Sermons s
                LEFT JOIN Authors a ON a.Id = s.AuthorId
                WHERE COALESCE(s.ContentType, '') <> 'NeedsReview'
                """;
            var entries = new List<SermonCatalogEntry>(4096);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                DateTime? date = null;
                if (!reader.IsDBNull(4) &&
                    DateTime.TryParse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                {
                    date = parsed;
                }

                var authorName = reader.GetString(7);
                var author = authorName.Contains("Branham", StringComparison.OrdinalIgnoreCase) ? "branham"
                    : authorName.Contains("Frank", StringComparison.OrdinalIgnoreCase) ? "frank"
                    : string.Empty;

                entries.Add(new SermonCatalogEntry(
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetInt32(3),
                    date,
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.GetString(6),
                    author,
                    reader.IsDBNull(8) ? null : reader.GetInt32(8)));
            }

            return entries;
        }
        finally
        {
            if (opened)
            {
                await connection.CloseAsync();
            }
        }
    }
}
