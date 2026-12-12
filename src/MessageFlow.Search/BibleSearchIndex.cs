using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Search;

/// <summary>One word of a translation's vocabulary: search stem, the most common written form, frequency.</summary>
public sealed record BibleVocabularyEntry(string Stem, string Surface, int DocumentCount);

/// <summary>A verse found by the full-text index, before its text is read from the library.</summary>
public sealed record BibleIndexHit(int VerseId, int BookOrder, int Chapter, int Verse, string Stems, double Bm25);

/// <summary>
/// The Bible word index: a separate SQLite file (FTS5, one table per translation) built from the
/// library database opened read-only. The library database is never written. The file is rebuilt
/// when the Bible text it was built from changes (verse counts, ids or text lengths differ).
/// </summary>
public sealed class BibleSearchIndex
{
    public const int FormatVersion = 1;

    private static readonly ConcurrentDictionary<string, BibleSearchIndex> Instances = new(StringComparer.OrdinalIgnoreCase);

    private readonly string indexPath;
    private readonly string libraryConnectionString;
    private readonly SemaphoreSlim buildLock = new(1, 1);
    private readonly ConcurrentDictionary<int, IReadOnlyDictionary<string, BibleVocabularyEntry>> vocabularies = new();
    private volatile bool isReady;

    private BibleSearchIndex(string indexPath, string libraryConnectionString)
    {
        this.indexPath = indexPath;
        this.libraryConnectionString = libraryConnectionString;
    }

    /// <summary>Default location: the MessageFlow user-content folder, never the library folder.</summary>
    public static string DefaultIndexPath =>
        Path.Combine(MessageFlow.Data.MessageFlowDatabase.UserContentDirectory, "index", $"bible-search-v{FormatVersion}.db");

    public static BibleSearchIndex For(string indexPath, string libraryDatabasePath)
    {
        var connection = new SqliteConnectionStringBuilder
        {
            DataSource = libraryDatabasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString();
        return Instances.GetOrAdd(indexPath, path => new BibleSearchIndex(path, connection));
    }

    public string IndexPath => indexPath;

    public bool IsReady => isReady;

    /// <summary>How long the last build took, for the log; zero when the existing file was reused.</summary>
    public TimeSpan LastBuildDuration { get; private set; }

    /// <summary>Opens the index, building or rebuilding it first when it is missing or out of date.</summary>
    public async Task EnsureReadyAsync(CancellationToken cancellationToken = default)
    {
        if (isReady)
        {
            return;
        }

        await buildLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (isReady)
            {
                return;
            }

            await Task.Run(() => EnsureReadyCore(cancellationToken), cancellationToken).ConfigureAwait(false);
            isReady = true;
        }
        finally
        {
            buildLock.Release();
        }
    }

    private void EnsureReadyCore(CancellationToken cancellationToken)
    {
        var signature = ReadLibrarySignature();
        if (File.Exists(indexPath) && string.Equals(ReadIndexSignature(), signature, StringComparison.Ordinal))
        {
            LastBuildDuration = TimeSpan.Zero;
            return;
        }

        var started = System.Diagnostics.Stopwatch.StartNew();
        Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
        var temporaryPath = indexPath + ".building";
        DeleteQuietly(temporaryPath);
        Build(temporaryPath, signature, cancellationToken);
        SqliteConnection.ClearAllPools();
        DeleteQuietly(indexPath);
        File.Move(temporaryPath, indexPath);
        vocabularies.Clear();
        LastBuildDuration = started.Elapsed;
    }

    private string ReadLibrarySignature()
    {
        using var connection = new SqliteConnection(libraryConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT TranslationId, COUNT(*), MAX(Id), TOTAL(LENGTH(Text)) FROM BibleVerses GROUP BY TranslationId ORDER BY TranslationId";
        var builder = new StringBuilder($"v{FormatVersion}");
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            builder.Append(CultureInfo.InvariantCulture, $"|{reader.GetInt32(0)}:{reader.GetInt64(1)}:{reader.GetInt64(2)}:{reader.GetDouble(3):R}");
        }

        return builder.ToString();
    }

    private string? ReadIndexSignature()
    {
        try
        {
            using var connection = OpenIndex();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT v FROM meta WHERE k = 'signature'";
            return command.ExecuteScalar() as string;
        }
        catch (SqliteException)
        {
            return null;
        }
    }

    private void Build(string path, string signature, CancellationToken cancellationToken)
    {
        using var library = new SqliteConnection(libraryConnectionString);
        library.Open();
        using var index = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString());
        index.Open();
        Execute(index, "PRAGMA journal_mode = OFF; PRAGMA synchronous = OFF;");
        Execute(index, """
            CREATE TABLE meta (k TEXT PRIMARY KEY, v TEXT NOT NULL);
            CREATE TABLE verses (
                id INTEGER PRIMARY KEY,
                tr INTEGER NOT NULL,
                book_order INTEGER NOT NULL,
                chapter INTEGER NOT NULL,
                verse INTEGER NOT NULL,
                stems TEXT NOT NULL);
            CREATE TABLE vocab (
                tr INTEGER NOT NULL,
                stem TEXT NOT NULL,
                surface TEXT NOT NULL,
                df INTEGER NOT NULL,
                PRIMARY KEY (tr, stem)) WITHOUT ROWID;
            """);

        var translations = new List<int>();
        using (var command = library.CreateCommand())
        {
            command.CommandText = "SELECT DISTINCT TranslationId FROM BibleVerses ORDER BY TranslationId";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                translations.Add(reader.GetInt32(0));
            }
        }

        foreach (var translationId in translations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BuildTranslation(library, index, translationId, cancellationToken);
        }

        Execute(index, "CREATE INDEX ix_verses_scope ON verses (tr, book_order, chapter);");
        using (var command = index.CreateCommand())
        {
            command.CommandText = "INSERT INTO meta (k, v) VALUES ('signature', $s), ('built', $b)";
            command.Parameters.AddWithValue("$s", signature);
            command.Parameters.AddWithValue("$b", DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture));
            command.ExecuteNonQuery();
        }
    }

    private static void BuildTranslation(SqliteConnection library, SqliteConnection index, int translationId, CancellationToken cancellationToken)
    {
        var table = FtsTable(translationId);
        Execute(index, $"CREATE VIRTUAL TABLE {table} USING fts5(stems, content='', tokenize='unicode61 remove_diacritics 0');");

        // stem -> (document count, written form -> count)
        var documentCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var surfaces = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);

        using var transaction = index.BeginTransaction();
        using var insertVerse = index.CreateCommand();
        insertVerse.Transaction = transaction;
        insertVerse.CommandText = "INSERT INTO verses (id, tr, book_order, chapter, verse, stems) VALUES ($id, $tr, $bo, $ch, $v, $st)";
        var pId = insertVerse.Parameters.Add("$id", SqliteType.Integer);
        var pTr = insertVerse.Parameters.Add("$tr", SqliteType.Integer);
        var pBo = insertVerse.Parameters.Add("$bo", SqliteType.Integer);
        var pCh = insertVerse.Parameters.Add("$ch", SqliteType.Integer);
        var pV = insertVerse.Parameters.Add("$v", SqliteType.Integer);
        var pSt = insertVerse.Parameters.Add("$st", SqliteType.Text);

        using var insertFts = index.CreateCommand();
        insertFts.Transaction = transaction;
        insertFts.CommandText = $"INSERT INTO {table} (rowid, stems) VALUES ($id, $st)";
        var fId = insertFts.Parameters.Add("$id", SqliteType.Integer);
        var fSt = insertFts.Parameters.Add("$st", SqliteType.Text);

        using (var read = library.CreateCommand())
        {
            read.CommandText = """
                SELECT v.Id, b.BookOrder, v.Chapter, v.Verse, v.Text
                FROM BibleVerses v JOIN BibleBooks b ON b.Id = v.BookId
                WHERE v.TranslationId = $tr
                ORDER BY b.BookOrder, v.Chapter, v.Verse
                """;
            read.Parameters.AddWithValue("$tr", translationId);
            using var reader = read.ExecuteReader();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var stems = new StringBuilder();
            var count = 0;
            while (reader.Read())
            {
                if (++count % 2000 == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var text = reader.GetString(4);
                var tokens = BibleTextNormalizer.Tokenize(text);
                stems.Clear();
                seen.Clear();
                foreach (var token in tokens)
                {
                    if (stems.Length > 0)
                    {
                        stems.Append(' ');
                    }

                    stems.Append(token.Stem);
                    if (seen.Add(token.Stem))
                    {
                        documentCounts[token.Stem] = documentCounts.GetValueOrDefault(token.Stem) + 1;
                    }

                    if (!surfaces.TryGetValue(token.Stem, out var forms))
                    {
                        forms = new Dictionary<string, int>(StringComparer.Ordinal);
                        surfaces[token.Stem] = forms;
                    }

                    var written = text.Substring(token.Start, token.Length).ToLowerInvariant();
                    forms[written] = forms.GetValueOrDefault(written) + 1;
                }

                pId.Value = reader.GetInt32(0);
                pTr.Value = translationId;
                pBo.Value = reader.GetInt32(1);
                pCh.Value = reader.GetInt32(2);
                pV.Value = reader.GetInt32(3);
                pSt.Value = stems.ToString();
                insertVerse.ExecuteNonQuery();
                fId.Value = pId.Value;
                fSt.Value = pSt.Value;
                insertFts.ExecuteNonQuery();
            }
        }

        using (var insertVocab = index.CreateCommand())
        {
            insertVocab.Transaction = transaction;
            insertVocab.CommandText = "INSERT INTO vocab (tr, stem, surface, df) VALUES ($tr, $stem, $surface, $df)";
            var vTr = insertVocab.Parameters.Add("$tr", SqliteType.Integer);
            var vStem = insertVocab.Parameters.Add("$stem", SqliteType.Text);
            var vSurface = insertVocab.Parameters.Add("$surface", SqliteType.Text);
            var vDf = insertVocab.Parameters.Add("$df", SqliteType.Integer);
            foreach (var (stem, df) in documentCounts)
            {
                vTr.Value = translationId;
                vStem.Value = stem;
                vSurface.Value = surfaces[stem].MaxBy(pair => pair.Value).Key;
                vDf.Value = df;
                insertVocab.ExecuteNonQuery();
            }
        }

        transaction.Commit();
        Execute(index, $"INSERT INTO {table} ({table}) VALUES ('optimize');");
    }

    /// <summary>The vocabulary of one translation (loaded once, about 15,000 words).</summary>
    public IReadOnlyDictionary<string, BibleVocabularyEntry> Vocabulary(int translationId)
    {
        return vocabularies.GetOrAdd(translationId, id =>
        {
            var words = new Dictionary<string, BibleVocabularyEntry>(StringComparer.Ordinal);
            using var connection = OpenIndex();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT stem, surface, df FROM vocab WHERE tr = $tr";
            command.Parameters.AddWithValue("$tr", id);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var stem = reader.GetString(0);
                words[stem] = new BibleVocabularyEntry(stem, reader.GetString(1), reader.GetInt32(2));
            }

            return words;
        });
    }

    /// <summary>Runs an FTS5 match restricted to a scope, best BM25 first.</summary>
    public IReadOnlyList<BibleIndexHit> Match(int translationId, string ftsQuery, BibleSearchScope scope, int limit)
    {
        var table = FtsTable(translationId);
        using var connection = OpenIndex();
        if (!TableExists(connection, table))
        {
            return [];
        }

        using var command = connection.CreateCommand();
        var (min, max) = scope.BookOrderRange;
        // Rank first, then read the stems of the kept rows only.
        var sql = new StringBuilder($"""
            SELECT v.id, v.book_order, v.chapter, v.verse, v.stems, h.score FROM (
            SELECT {table}.rowid AS id, bm25({table}) AS score
            FROM {table} JOIN verses v ON v.id = {table}.rowid
            WHERE {table} MATCH $q AND v.book_order BETWEEN $min AND $max
            """);
        var orders = scope.BookOrders;
        if (orders is not null)
        {
            sql.Append(" AND v.book_order IN (")
                .Append(orders.Count == 0 ? "-1" : string.Join(',', orders.Select(order => order.ToString(CultureInfo.InvariantCulture))))
                .Append(')');
        }

        if (scope.Kind == BibleSearchScopeKind.Chapter && scope.Chapter is not null)
        {
            sql.Append(" AND v.chapter = $ch");
            command.Parameters.AddWithValue("$ch", scope.Chapter.Value);
        }

        sql.Append(" ORDER BY score LIMIT $limit) h JOIN verses v ON v.id = h.id ORDER BY h.score");
        command.CommandText = sql.ToString();
        command.Parameters.AddWithValue("$q", ftsQuery);
        command.Parameters.AddWithValue("$min", min);
        command.Parameters.AddWithValue("$max", max);
        command.Parameters.AddWithValue("$limit", limit);

        var hits = new List<BibleIndexHit>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            hits.Add(new BibleIndexHit(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetString(4),
                reader.GetDouble(5)));
        }

        return hits;
    }

    /// <summary>Verses of one chapter with their stems, for the in-chapter find bar.</summary>
    public IReadOnlyList<BibleIndexHit> ChapterVerses(int translationId, int bookOrder, int chapter)
    {
        using var connection = OpenIndex();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, book_order, chapter, verse, stems FROM verses WHERE tr = $tr AND book_order = $bo AND chapter = $ch ORDER BY verse";
        command.Parameters.AddWithValue("$tr", translationId);
        command.Parameters.AddWithValue("$bo", bookOrder);
        command.Parameters.AddWithValue("$ch", chapter);
        var hits = new List<BibleIndexHit>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            hits.Add(new BibleIndexHit(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3), reader.GetString(4), 0));
        }

        return hits;
    }

    private SqliteConnection OpenIndex()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = indexPath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = true
        }.ToString());
        connection.Open();
        return connection;
    }

    private static bool TableExists(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1 FROM sqlite_master WHERE name = $n";
        command.Parameters.AddWithValue("$n", table);
        return command.ExecuteScalar() is not null;
    }

    private static string FtsTable(int translationId) => $"fts_{translationId.ToString(CultureInfo.InvariantCulture)}";

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void DeleteQuietly(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
