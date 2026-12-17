using MessageFlow.Core.Bible;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace MessageFlow.Data;

public sealed record MessageFlowDatabaseRepairResult(
    string DatabasePath,
    bool FavoriteParagraphsExisted,
    bool ProjectionHistoriesExisted,
    bool ContentSourcesExisted,
    bool SermonsContentSourceIdExisted,
    bool BibleFavoriteVersesExisted,
    bool SongsExisted,
    bool SongSectionsExisted,
    bool FavoriteParagraphsCreated,
    bool ProjectionHistoriesCreated,
    bool ContentSourcesCreated,
    bool SermonsContentSourceIdCreated,
    bool BibleFavoriteVersesCreated,
    bool SongsCreated,
    bool SongSectionsCreated);

public static class MessageFlowDatabaseRepair
{
    private const string AddContentSourcesMigrationId = "20260627094500_AddContentSources";
    private const string AddSearchPerformanceMigrationId = "20260627224500_AddSearchPerformanceIndexesAndFts";
    private const string AddBibleModuleMigrationId = "20260629090000_AddBibleModule";
    private const string AddBibleFavoriteVersesMigrationId = "20260630120500_AddBibleFavoriteVerses";
    private const string AddSongsModuleMigrationId = "20260706103000_AddSongsModule";
    private const string AddSermonContentTypeMigrationId = "20260921100000_AddSermonContentType";
    private const string ProductVersion = "10.0.9";
    private static readonly string[] ExpectedFtsColumns =
    [
        "ParagraphId",
        "SermonId",
        "Title",
        "SermonCode",
        "Year",
        "AuthorName",
        "AuthorDisplayName",
        "SourceName",
        "SourceDisplayName",
        "SourceType",
        "ParagraphNumber",
        "SearchText"
    ];
    private static readonly string[] ExpectedFtsTriggerNames =
    [
        "SermonParagraphsFts_author_au",
        "SermonParagraphsFts_source_au",
        "SermonParagraphsFts_sermon_au",
        "SermonParagraphsFts_au",
        "SermonParagraphsFts_ad",
        "SermonParagraphsFts_ai"
    ];

    public static async Task<MessageFlowDatabaseRepairResult> RepairAsync(
        string databasePath,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            MessageFlowDatabase.EnsureDatabaseDirectory(databasePath);
            Batteries_V2.Init();

            log?.Invoke($"Database repair starting. Database path: {databasePath}");

            var connectionString = MessageFlowDatabase.CreateConnectionString(databasePath);

            await using var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync(cancellationToken);

            var favoriteParagraphsExisted = await TableExistsAsync(
                connection,
                "FavoriteParagraphs",
                cancellationToken);

            var projectionHistoriesExisted = await TableExistsAsync(
                connection,
                "ProjectionHistories",
                cancellationToken);

            var contentSourcesExisted = await TableExistsAsync(
                connection,
                "ContentSources",
                cancellationToken);
            var sermonsTableExists = await TableExistsAsync(
                connection,
                "Sermons",
                cancellationToken);
            var sermonParagraphsTableExists = await TableExistsAsync(
                connection,
                "SermonParagraphs",
                cancellationToken);
            var sermonsContentSourceIdExisted = sermonsTableExists &&
                                                await ColumnExistsAsync(
                                                    connection,
                                                    "Sermons",
                                                    "ContentSourceId",
                                                    cancellationToken);
            var sermonsContentTypeExisted = sermonsTableExists &&
                                            await ColumnExistsAsync(
                                                connection,
                                                "Sermons",
                                                "ContentType",
                                                cancellationToken);
            var bibleTranslationsExisted = await TableExistsAsync(
                connection,
                "BibleTranslations",
                cancellationToken);
            var bibleBooksExisted = await TableExistsAsync(
                connection,
                "BibleBooks",
                cancellationToken);
            var bibleVersesExisted = await TableExistsAsync(
                connection,
                "BibleVerses",
                cancellationToken);
            var bibleFavoriteVersesExisted = await TableExistsAsync(
                connection,
                "BibleFavoriteVerses",
                cancellationToken);
            var songsExisted = await TableExistsAsync(
                connection,
                "Songs",
                cancellationToken);
            var songSectionsExisted = await TableExistsAsync(
                connection,
                "SongSections",
                cancellationToken);

            log?.Invoke($"FavoriteParagraphs exists before repair: {favoriteParagraphsExisted}");
            log?.Invoke($"ProjectionHistories exists before repair: {projectionHistoriesExisted}");
            log?.Invoke($"ContentSources exists before repair: {contentSourcesExisted}");
            log?.Invoke($"Sermons.ContentSourceId exists before repair: {sermonsContentSourceIdExisted}");
            log?.Invoke($"Sermons.ContentType exists before repair: {sermonsContentTypeExisted}");
            log?.Invoke($"Bible tables exist before repair: translations={bibleTranslationsExisted}, books={bibleBooksExisted}, verses={bibleVersesExisted}");
            log?.Invoke($"BibleFavoriteVerses exists before repair: {bibleFavoriteVersesExisted}");
            log?.Invoke($"Song tables exist before repair: songs={songsExisted}, sections={songSectionsExisted}");

            if (!favoriteParagraphsExisted)
            {
                await ExecuteAsync(
                    connection,
                    """
                    CREATE TABLE "FavoriteParagraphs" (
                        "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                        "SermonParagraphId" INTEGER NOT NULL,
                        "CreatedAt" TEXT NOT NULL,
                        "Notes" TEXT NULL,
                        FOREIGN KEY ("SermonParagraphId") REFERENCES "SermonParagraphs" ("Id") ON DELETE CASCADE
                    );
                    """,
                    cancellationToken);
            }

            if (!projectionHistoriesExisted)
            {
                await ExecuteAsync(
                    connection,
                    """
                    CREATE TABLE "ProjectionHistories" (
                        "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                        "SermonParagraphId" INTEGER NOT NULL,
                        "ProjectedAt" TEXT NOT NULL,
                        "SearchQuery" TEXT NULL,
                        FOREIGN KEY ("SermonParagraphId") REFERENCES "SermonParagraphs" ("Id") ON DELETE CASCADE
                    );
                    """,
                    cancellationToken);
            }

            if (!contentSourcesExisted)
            {
                await ExecuteAsync(
                    connection,
                    """
                    CREATE TABLE "ContentSources" (
                        "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                        "Name" TEXT NOT NULL,
                        "DisplayName" TEXT NOT NULL,
                        "SourceType" TEXT NOT NULL,
                        "Description" TEXT NOT NULL,
                        "LocalFolderPath" TEXT NULL,
                        "CreatedAt" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
                    );
                    """,
                    cancellationToken);
            }

            await ExecuteAsync(
                connection,
                """
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_ContentSources_Name"
                ON "ContentSources" ("Name");
                """,
                cancellationToken);

            // Seed the built-in source only when missing. Never overwrite
            // LocalFolderPath — that value is machine-specific and must stay
            // as configured by the user (or as already stored in the database).
            await ExecuteAsync(
                connection,
                """
                INSERT INTO "ContentSources" (
                    "Id",
                    "Name",
                    "DisplayName",
                    "SourceType",
                    "Description",
                    "LocalFolderPath",
                    "CreatedAt"
                )
                VALUES (
                    1,
                    'brother_branham',
                    'Brother Branham',
                    'SermonPdfCollection',
                    'Local Brother William Marrion Branham sermon PDF library.',
                    NULL,
                    CURRENT_TIMESTAMP
                )
                ON CONFLICT("Name") DO UPDATE SET
                    "DisplayName" = excluded."DisplayName",
                    "SourceType" = excluded."SourceType",
                    "Description" = excluded."Description"
                WHERE "ContentSources"."DisplayName" IS NOT excluded."DisplayName"
                   OR "ContentSources"."SourceType" IS NOT excluded."SourceType"
                   OR "ContentSources"."Description" IS NOT excluded."Description";
                """,
                cancellationToken);

            await ExecuteAsync(
                connection,
                """
                INSERT INTO "ContentSources" (
                    "Name",
                    "DisplayName",
                    "SourceType",
                    "Description",
                    "LocalFolderPath",
                    "CreatedAt"
                )
                VALUES (
                    'brother_frank',
                    -- Must match the name the app's publication metadata check expects. When the
                    -- two disagreed, every launch renamed the source back and forth and rebuilt
                    -- the whole search index, locking the database for minutes after startup.
                    'Brother Frank Publications',
                    'CircularLetter',
                    'Local Brother Ewald Frank circular letters and literature library.',
                    NULL,
                    CURRENT_TIMESTAMP
                )
                ON CONFLICT("Name") DO UPDATE SET
                    "DisplayName" = excluded."DisplayName",
                    "SourceType" = excluded."SourceType",
                    "Description" = excluded."Description"
                WHERE "ContentSources"."DisplayName" IS NOT excluded."DisplayName"
                   OR "ContentSources"."SourceType" IS NOT excluded."SourceType"
                   OR "ContentSources"."Description" IS NOT excluded."Description";
                """,
                cancellationToken);

            await ExecuteAsync(
                connection,
                """
                INSERT INTO "Authors" (
                    "FullName",
                    "DisplayName",
                    "Description"
                )
                VALUES (
                    'Ewald Frank',
                    'Brother Frank',
                    'Brother Ewald Frank circular letters and literature.'
                )
                ON CONFLICT("FullName") DO UPDATE SET
                    "DisplayName" = excluded."DisplayName",
                    "Description" = excluded."Description"
                WHERE "Authors"."DisplayName" IS NOT excluded."DisplayName"
                   OR "Authors"."Description" IS NOT excluded."Description";
                """,
                cancellationToken);

            if (sermonsTableExists && !sermonsContentSourceIdExisted)
            {
                await ExecuteAsync(
                    connection,
                    """
                    ALTER TABLE "Sermons"
                    ADD COLUMN "ContentSourceId" INTEGER NULL;
                    """,
                    cancellationToken);
            }

            if (sermonsTableExists)
            {
                await ExecuteAsync(
                    connection,
                    """
                    UPDATE "Sermons"
                    SET "ContentSourceId" = (
                        SELECT "Id"
                        FROM "ContentSources"
                        WHERE "Name" = 'brother_branham'
                        LIMIT 1
                    )
                    WHERE "ContentSourceId" IS NULL;
                    """,
                    cancellationToken);

                await ExecuteAsync(
                    connection,
                    """
                    CREATE INDEX IF NOT EXISTS "IX_Sermons_ContentSourceId"
                    ON "Sermons" ("ContentSourceId");
                    """,
                    cancellationToken);
            }

            if (sermonsTableExists && !sermonsContentTypeExisted)
            {
                await ExecuteAsync(
                    connection,
                    """
                    ALTER TABLE "Sermons"
                    ADD COLUMN "ContentType" TEXT NULL;
                    """,
                    cancellationToken);
            }

            if (sermonsTableExists)
            {
                await BackfillSermonContentTypeAsync(connection, log, cancellationToken);

                await ExecuteAsync(
                    connection,
                    """
                    CREATE INDEX IF NOT EXISTS "IX_Sermons_ContentType"
                    ON "Sermons" ("ContentType");
                    """,
                    cancellationToken);
            }

            await MarkMigrationAppliedIfHistoryExistsAsync(
                connection,
                AddContentSourcesMigrationId,
                cancellationToken);

            await MarkMigrationAppliedIfHistoryExistsAsync(
                connection,
                AddSermonContentTypeMigrationId,
                cancellationToken);

            await ExecuteAsync(
                connection,
                """
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_FavoriteParagraphs_SermonParagraphId"
                ON "FavoriteParagraphs" ("SermonParagraphId");
                """,
                cancellationToken);

            await ExecuteAsync(
                connection,
                """
                CREATE INDEX IF NOT EXISTS "IX_ProjectionHistories_SermonParagraphId"
                ON "ProjectionHistories" ("SermonParagraphId");
                """,
                cancellationToken);

            await ExecuteAsync(
                connection,
                """
                CREATE INDEX IF NOT EXISTS "IX_ProjectionHistories_ProjectedAt"
                ON "ProjectionHistories" ("ProjectedAt");
                """,
                cancellationToken);

            if (sermonsTableExists)
            {
                await EnsureSearchPerformanceIndexesAsync(
                    connection,
                    sermonsContentSourceIdExisted ||
                    await ColumnExistsAsync(connection, "Sermons", "ContentSourceId", cancellationToken),
                    sermonParagraphsTableExists,
                    log,
                    cancellationToken);
            }

            if (sermonsTableExists && sermonParagraphsTableExists)
            {
                await TryEnsureSermonParagraphsFtsAsync(connection, log, cancellationToken);
            }

            await MarkMigrationAppliedIfHistoryExistsAsync(
                connection,
                AddSearchPerformanceMigrationId,
                cancellationToken);

            await EnsureBibleTablesAsync(connection, log, cancellationToken);

            await MarkMigrationAppliedIfHistoryExistsAsync(
                connection,
                AddBibleModuleMigrationId,
                cancellationToken);

            await EnsureBibleFavoriteVersesTableAsync(connection, log, cancellationToken);

            await MarkMigrationAppliedIfHistoryExistsAsync(
                connection,
                AddBibleFavoriteVersesMigrationId,
                cancellationToken);

            await EnsureSongTablesAsync(connection, log, cancellationToken);

            await MarkMigrationAppliedIfHistoryExistsAsync(
                connection,
                AddSongsModuleMigrationId,
                cancellationToken);

            var result = new MessageFlowDatabaseRepairResult(
                databasePath,
                favoriteParagraphsExisted,
                projectionHistoriesExisted,
                contentSourcesExisted,
                sermonsContentSourceIdExisted,
                bibleFavoriteVersesExisted,
                songsExisted,
                songSectionsExisted,
                !favoriteParagraphsExisted,
                !projectionHistoriesExisted,
                !contentSourcesExisted,
                sermonsTableExists && !sermonsContentSourceIdExisted,
                !bibleFavoriteVersesExisted,
                !songsExisted,
                !songSectionsExisted);

            log?.Invoke($"FavoriteParagraphs created by repair: {result.FavoriteParagraphsCreated}");
            log?.Invoke($"ProjectionHistories created by repair: {result.ProjectionHistoriesCreated}");
            log?.Invoke($"ContentSources created by repair: {result.ContentSourcesCreated}");
            log?.Invoke($"Sermons.ContentSourceId created by repair: {result.SermonsContentSourceIdCreated}");
            log?.Invoke($"Bible tables created by repair: translations={!bibleTranslationsExisted}, books={!bibleBooksExisted}, verses={!bibleVersesExisted}");
            log?.Invoke($"BibleFavoriteVerses created by repair: {result.BibleFavoriteVersesCreated}");
            log?.Invoke($"Song tables created by repair: songs={result.SongsCreated}, sections={result.SongSectionsCreated}");
            log?.Invoke("Database repair completed.");

            return result;
        }
        catch (Exception ex)
        {
            log?.Invoke($"Database repair failed: {ex}");
            throw;
        }
    }

    public static async Task RebuildSearchIndexAsync(
        string databasePath,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        MessageFlowDatabase.EnsureDatabaseDirectory(databasePath);
        Batteries_V2.Init();

        var connectionString = MessageFlowDatabase.CreateConnectionString(databasePath);

        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var sermonsTableExists = await TableExistsAsync(connection, "Sermons", cancellationToken);
        var sermonParagraphsTableExists = await TableExistsAsync(connection, "SermonParagraphs", cancellationToken);
        if (!sermonsTableExists || !sermonParagraphsTableExists)
        {
            log?.Invoke("Search index rebuild skipped because sermon tables do not exist yet.");
            return;
        }

        await EnsureSearchPerformanceIndexesAsync(
            connection,
            await ColumnExistsAsync(connection, "Sermons", "ContentSourceId", cancellationToken),
            sermonParagraphsTableExists,
            log,
            cancellationToken);

        await TryEnsureSermonParagraphsFtsAsync(
            connection,
            log,
            cancellationToken,
            forceRebuild: true);
    }

    private static async Task<bool> TableExistsAsync(
        SqliteConnection connection,
        string tableName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT COUNT(1)
            FROM sqlite_master
            WHERE type = 'table'
              AND name = $tableName;
            """;
        command.Parameters.AddWithValue("$tableName", tableName);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result) > 0;
    }

    private static async Task<bool> ColumnExistsAsync(
        SqliteConnection connection,
        string tableName,
        string columnName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"""PRAGMA table_info("{tableName}");""";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Classifies every document that has no <c>ContentType</c> yet.
    /// <para>
    /// The type is derived only from metadata the database already holds - the owning source's
    /// <c>SourceType</c> and the publication code assigned at import - so nothing is invented.
    /// Branham collections are sermons; Brother Frank codes carry their own type prefix
    /// (<c>CL-</c> circular letters, <c>EF-yyyy-MM-dd-LOCATION</c> meetings, other <c>EF-</c>
    /// publications are books). Anything unrecognised inherits the source's declared type.
    /// </para>
    /// <para>
    /// Guarded by <c>ContentType IS NULL</c>, so this touches roughly two thousand rows the first
    /// time and becomes a no-op on every later start. Operator corrections are never overwritten.
    /// </para>
    /// </summary>
    private static async Task BackfillSermonContentTypeAsync(
        SqliteConnection connection,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        var updated = await ExecuteAsync(
            connection,
            """
            UPDATE "Sermons"
            SET "ContentType" = CASE
                WHEN (
                    SELECT "SourceType"
                    FROM "ContentSources"
                    WHERE "ContentSources"."Id" = "Sermons"."ContentSourceId"
                ) = 'SermonPdfCollection' THEN 'Sermon'
                WHEN "SermonCode" LIKE 'CL-%' THEN 'CircularLetter'
                -- GLOB, not LIKE: '_' is a single-character wildcard in LIKE, so a pattern of
                -- underscores also matched titled codes such as EF-TIME-IS-AT-HAND. Only a
                -- genuine EF-yyyy-MM-dd-LOCATION code identifies a dated meeting.
                WHEN "SermonCode" GLOB 'EF-[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]-*' THEN 'Meeting'
                WHEN "SermonCode" LIKE 'EF-%' THEN 'Book'
                ELSE (
                    SELECT "SourceType"
                    FROM "ContentSources"
                    WHERE "ContentSources"."Id" = "Sermons"."ContentSourceId"
                )
            END
            WHERE "ContentType" IS NULL;
            """,
            cancellationToken);

        if (updated > 0)
        {
            log?.Invoke($"Classified {updated} document(s) with a ContentType.");
        }
    }

    private static async Task MarkMigrationAppliedIfHistoryExistsAsync(
        SqliteConnection connection,
        string migrationId,
        CancellationToken cancellationToken)
    {
        if (!await TableExistsAsync(connection, "__EFMigrationsHistory", cancellationToken))
        {
            return;
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT OR IGNORE INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
            VALUES ($migrationId, $productVersion);
            """;
        command.Parameters.AddWithValue("$migrationId", migrationId);
        command.Parameters.AddWithValue("$productVersion", ProductVersion);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task EnsureBibleTablesAsync(
        SqliteConnection connection,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        log?.Invoke("Ensuring Bible tables and indexes.");

        await ExecuteAsync(
            connection,
            """
            CREATE TABLE IF NOT EXISTS "BibleTranslations" (
                "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "Name" TEXT NOT NULL,
                "Abbreviation" TEXT NOT NULL,
                "Language" TEXT NOT NULL,
                "Description" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
            );
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TABLE IF NOT EXISTS "BibleBooks" (
                "Id" INTEGER NOT NULL PRIMARY KEY,
                "Name" TEXT NOT NULL,
                "ShortName" TEXT NOT NULL,
                "BookOrder" INTEGER NOT NULL
            );
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TABLE IF NOT EXISTS "BibleVerses" (
                "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "TranslationId" INTEGER NOT NULL,
                "BookId" INTEGER NOT NULL,
                "Chapter" INTEGER NOT NULL,
                "Verse" INTEGER NOT NULL,
                "Text" TEXT NOT NULL,
                "SearchText" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                FOREIGN KEY ("TranslationId") REFERENCES "BibleTranslations" ("Id") ON DELETE CASCADE,
                FOREIGN KEY ("BookId") REFERENCES "BibleBooks" ("Id") ON DELETE RESTRICT
            );
            """,
            cancellationToken);

        await ExecuteAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_BibleTranslations_Abbreviation" ON "BibleTranslations" ("Abbreviation");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_BibleBooks_Name" ON "BibleBooks" ("Name");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_BibleBooks_ShortName" ON "BibleBooks" ("ShortName");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_BibleBooks_BookOrder" ON "BibleBooks" ("BookOrder");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_BibleVerses_TranslationId_BookId_Chapter_Verse" ON "BibleVerses" ("TranslationId", "BookId", "Chapter", "Verse");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_BibleVerses_SearchText" ON "BibleVerses" ("SearchText");""", cancellationToken);

        foreach (var book in BibleBookSeed.All)
        {
            await ExecuteAsync(
                connection,
                """
                INSERT INTO "BibleBooks" ("Id", "Name", "ShortName", "BookOrder")
                VALUES ($id, $name, $shortName, $bookOrder)
                ON CONFLICT("Id") DO UPDATE SET
                    "Name" = excluded."Name",
                    "ShortName" = excluded."ShortName",
                    "BookOrder" = excluded."BookOrder"
                WHERE "BibleBooks"."Name" IS NOT excluded."Name"
                   OR "BibleBooks"."ShortName" IS NOT excluded."ShortName"
                   OR "BibleBooks"."BookOrder" IS NOT excluded."BookOrder";
                """,
                cancellationToken,
                new SqliteParameter("$id", book.Id),
                new SqliteParameter("$name", book.Name),
                new SqliteParameter("$shortName", book.ShortName),
                new SqliteParameter("$bookOrder", book.BookOrder));
        }
    }

    private static async Task EnsureBibleFavoriteVersesTableAsync(
        SqliteConnection connection,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        log?.Invoke("Ensuring Bible favorite verse table and indexes.");

        await ExecuteAsync(
            connection,
            """
            CREATE TABLE IF NOT EXISTS "BibleFavoriteVerses" (
                "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "BibleVerseId" INTEGER NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "Notes" TEXT NULL,
                FOREIGN KEY ("BibleVerseId") REFERENCES "BibleVerses" ("Id") ON DELETE CASCADE
            );
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_BibleFavoriteVerses_BibleVerseId"
            ON "BibleFavoriteVerses" ("BibleVerseId");
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE INDEX IF NOT EXISTS "IX_BibleFavoriteVerses_CreatedAt"
            ON "BibleFavoriteVerses" ("CreatedAt");
            """,
            cancellationToken);
    }

    private static async Task EnsureSongTablesAsync(
        SqliteConnection connection,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        log?.Invoke("Ensuring song tables and indexes.");

        await ExecuteAsync(
            connection,
            """
            CREATE TABLE IF NOT EXISTS "Songs" (
                "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "Title" TEXT NOT NULL,
                "NormalizedTitle" TEXT NOT NULL,
                "SourceFilePath" TEXT NOT NULL,
                "SourceFolder" TEXT NOT NULL,
                "FileName" TEXT NOT NULL,
                "ImportedAtUtc" TEXT NOT NULL,
                "ContentHash" TEXT NOT NULL,
                "WarningSummary" TEXT NOT NULL,
                "Language" TEXT NOT NULL DEFAULT 'en',
                "IsActive" INTEGER NOT NULL DEFAULT 1,
                "MusicalKey" TEXT NOT NULL DEFAULT ''
            );
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TABLE IF NOT EXISTS "SongSections" (
                "Id" INTEGER NOT NULL PRIMARY KEY AUTOINCREMENT,
                "SongId" INTEGER NOT NULL,
                "SectionOrder" INTEGER NOT NULL,
                "SectionType" TEXT NOT NULL,
                "SectionLabel" TEXT NOT NULL,
                "Text" TEXT NOT NULL,
                "NormalizedText" TEXT NOT NULL,
                FOREIGN KEY ("SongId") REFERENCES "Songs" ("Id") ON DELETE CASCADE
            );
            """,
            cancellationToken);

        // Content language, added after the Songs module shipped. Existing rows are
        // English, which the DEFAULT backfills, so no song content is rewritten.
        if (!await ColumnExistsAsync(connection, "Songs", "Language", cancellationToken))
        {
            log?.Invoke("Adding Songs.Language column (default 'en').");
            await ExecuteAsync(
                connection,
                """
                ALTER TABLE "Songs"
                ADD COLUMN "Language" TEXT NOT NULL DEFAULT 'en';
                """,
                cancellationToken);
        }

        // 1.0.13: songbook key (operator only). Existing songs have none: the DEFAULT leaves them empty.
        if (!await ColumnExistsAsync(connection, "Songs", "MusicalKey", cancellationToken))
        {
            log?.Invoke("Adding Songs.MusicalKey column (default empty).");
            await ExecuteAsync(
                connection,
                """
                ALTER TABLE "Songs"
                ADD COLUMN "MusicalKey" TEXT NOT NULL DEFAULT '';
                """,
                cancellationToken);
        }

        await ExecuteAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_Songs_SourceFilePath" ON "Songs" ("SourceFilePath");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Songs_NormalizedTitle" ON "Songs" ("NormalizedTitle");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Songs_ContentHash" ON "Songs" ("ContentHash");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Songs_IsActive" ON "Songs" ("IsActive");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Songs_Language" ON "Songs" ("Language");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_SongSections_SongId_SectionOrder" ON "SongSections" ("SongId", "SectionOrder");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_SongSections_SectionType" ON "SongSections" ("SectionType");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_SongSections_NormalizedText" ON "SongSections" ("NormalizedText");""", cancellationToken);
    }

    private static async Task EnsureSearchPerformanceIndexesAsync(
        SqliteConnection connection,
        bool hasContentSourceId,
        bool hasSermonParagraphs,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        log?.Invoke("Ensuring search performance indexes.");

        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Sermons_Title" ON "Sermons" ("Title");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Sermons_SermonCode" ON "Sermons" ("SermonCode");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Sermons_Year" ON "Sermons" ("Year");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Sermons_AuthorId" ON "Sermons" ("AuthorId");""", cancellationToken);
        await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Sermons_SermonCode_Year" ON "Sermons" ("SermonCode", "Year");""", cancellationToken);

        if (hasContentSourceId)
        {
            await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_Sermons_ContentSourceId" ON "Sermons" ("ContentSourceId");""", cancellationToken);
        }

        if (hasSermonParagraphs)
        {
            await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_SermonParagraphs_SermonId" ON "SermonParagraphs" ("SermonId");""", cancellationToken);
            await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_SermonParagraphs_ParagraphNumber" ON "SermonParagraphs" ("ParagraphNumber");""", cancellationToken);
            await ExecuteAsync(connection, """CREATE INDEX IF NOT EXISTS "IX_SermonParagraphs_SearchText" ON "SermonParagraphs" ("SearchText");""", cancellationToken);
            await ExecuteAsync(connection, """CREATE UNIQUE INDEX IF NOT EXISTS "IX_SermonParagraphs_SermonId_ParagraphNumber" ON "SermonParagraphs" ("SermonId", "ParagraphNumber");""", cancellationToken);
        }
    }

    private static async Task TryEnsureSermonParagraphsFtsAsync(
        SqliteConnection connection,
        Action<string>? log,
        CancellationToken cancellationToken,
        bool forceRebuild = false)
    {
        try
        {
            if (await TableExistsAsync(connection, "SermonParagraphsFts", cancellationToken) &&
                !await SermonParagraphsFtsSchemaIsCurrentAsync(connection, cancellationToken))
            {
                log?.Invoke("Recreating SermonParagraphsFts with author and source metadata columns.");
                await DropSermonParagraphsFtsInfrastructureAsync(connection, cancellationToken);
                forceRebuild = true;
            }

            await ExecuteAsync(
                connection,
                """
                CREATE VIRTUAL TABLE IF NOT EXISTS "SermonParagraphsFts"
                USING fts5(
                    ParagraphId UNINDEXED,
                    SermonId UNINDEXED,
                    Title,
                    SermonCode,
                    Year,
                    AuthorName,
                    AuthorDisplayName,
                    SourceName,
                    SourceDisplayName,
                    SourceType,
                    ParagraphNumber,
                    SearchText,
                    tokenize='unicode61'
                );
                """,
                cancellationToken);

            await EnsureSermonParagraphsFtsTriggersAsync(connection, cancellationToken);

            if (!forceRebuild)
            {
                var hasFtsRows = await TableHasRowsAsync(connection, "SermonParagraphsFts", cancellationToken);
                if (hasFtsRows)
                {
                    log?.Invoke("SermonParagraphsFts is ready.");
                    return;
                }
            }

            var paragraphCount = await ExecuteScalarLongAsync(
                connection,
                """SELECT COUNT(1) FROM "SermonParagraphs";""",
                cancellationToken);
            var ftsCount = await ExecuteScalarLongAsync(
                connection,
                """SELECT COUNT(1) FROM "SermonParagraphsFts";""",
                cancellationToken);

            if (forceRebuild || paragraphCount != ftsCount)
            {
                log?.Invoke($"Rebuilding SermonParagraphsFts. Paragraphs: {paragraphCount}. FTS rows: {ftsCount}.");
                await RebuildSermonParagraphsFtsAsync(connection, cancellationToken);
                log?.Invoke("SermonParagraphsFts rebuild completed.");
                return;
            }

            log?.Invoke($"SermonParagraphsFts is ready. Rows: {ftsCount}.");
        }
        catch (SqliteException ex)
        {
            log?.Invoke($"SQLite FTS5 is unavailable. Search will use indexed LIKE fallback. Details: {ex.Message}");
        }
    }

    private static async Task<bool> SermonParagraphsFtsSchemaIsCurrentAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText = """PRAGMA table_info("SermonParagraphsFts");""";

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add(reader.GetString(1));
        }

        return ExpectedFtsColumns.All(columns.Contains);
    }

    private static async Task DropSermonParagraphsFtsInfrastructureAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await DropSermonParagraphsFtsTriggersAsync(connection, cancellationToken);
        await ExecuteAsync(connection, """DROP TABLE IF EXISTS "SermonParagraphsFts";""", cancellationToken);
    }

    private static async Task DropSermonParagraphsFtsTriggersAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        await ExecuteAsync(connection, """DROP TRIGGER IF EXISTS "SermonParagraphsFts_author_au";""", cancellationToken);
        await ExecuteAsync(connection, """DROP TRIGGER IF EXISTS "SermonParagraphsFts_source_au";""", cancellationToken);
        await ExecuteAsync(connection, """DROP TRIGGER IF EXISTS "SermonParagraphsFts_sermon_au";""", cancellationToken);
        await ExecuteAsync(connection, """DROP TRIGGER IF EXISTS "SermonParagraphsFts_au";""", cancellationToken);
        await ExecuteAsync(connection, """DROP TRIGGER IF EXISTS "SermonParagraphsFts_ad";""", cancellationToken);
        await ExecuteAsync(connection, """DROP TRIGGER IF EXISTS "SermonParagraphsFts_ai";""", cancellationToken);
    }

    private static async Task EnsureSermonParagraphsFtsTriggersAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        if (await SermonParagraphsFtsTriggersExistAsync(connection, cancellationToken))
        {
            return;
        }

        await DropSermonParagraphsFtsTriggersAsync(connection, cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TRIGGER IF NOT EXISTS "SermonParagraphsFts_ai"
            AFTER INSERT ON "SermonParagraphs"
            BEGIN
                INSERT INTO "SermonParagraphsFts" (
                    rowid,
                    ParagraphId,
                    SermonId,
                    Title,
                    SermonCode,
                    Year,
                    AuthorName,
                    AuthorDisplayName,
                    SourceName,
                    SourceDisplayName,
                    SourceType,
                    ParagraphNumber,
                    SearchText
                )
                SELECT
                    new."Id",
                    new."Id",
                    new."SermonId",
                    s."Title",
                    s."SermonCode",
                    s."Year",
                    COALESCE(a."FullName", ''),
                    COALESCE(a."DisplayName", ''),
                    COALESCE(cs."Name", ''),
                    COALESCE(cs."DisplayName", ''),
                    COALESCE(cs."SourceType", ''),
                    new."ParagraphNumber",
                    new."SearchText"
                FROM "Sermons" s
                LEFT JOIN "Authors" a ON a."Id" = s."AuthorId"
                LEFT JOIN "ContentSources" cs ON cs."Id" = s."ContentSourceId"
                WHERE s."Id" = new."SermonId";
            END;
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TRIGGER IF NOT EXISTS "SermonParagraphsFts_ad"
            AFTER DELETE ON "SermonParagraphs"
            BEGIN
                DELETE FROM "SermonParagraphsFts"
                WHERE rowid = old."Id";
            END;
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TRIGGER IF NOT EXISTS "SermonParagraphsFts_au"
            AFTER UPDATE ON "SermonParagraphs"
            BEGIN
                DELETE FROM "SermonParagraphsFts"
                WHERE rowid = old."Id";

                INSERT INTO "SermonParagraphsFts" (
                    rowid,
                    ParagraphId,
                    SermonId,
                    Title,
                    SermonCode,
                    Year,
                    AuthorName,
                    AuthorDisplayName,
                    SourceName,
                    SourceDisplayName,
                    SourceType,
                    ParagraphNumber,
                    SearchText
                )
                SELECT
                    new."Id",
                    new."Id",
                    new."SermonId",
                    s."Title",
                    s."SermonCode",
                    s."Year",
                    COALESCE(a."FullName", ''),
                    COALESCE(a."DisplayName", ''),
                    COALESCE(cs."Name", ''),
                    COALESCE(cs."DisplayName", ''),
                    COALESCE(cs."SourceType", ''),
                    new."ParagraphNumber",
                    new."SearchText"
                FROM "Sermons" s
                LEFT JOIN "Authors" a ON a."Id" = s."AuthorId"
                LEFT JOIN "ContentSources" cs ON cs."Id" = s."ContentSourceId"
                WHERE s."Id" = new."SermonId";
            END;
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TRIGGER IF NOT EXISTS "SermonParagraphsFts_sermon_au"
            AFTER UPDATE OF "Title", "SermonCode", "Year", "AuthorId", "ContentSourceId" ON "Sermons"
            BEGIN
                DELETE FROM "SermonParagraphsFts"
                WHERE "SermonId" = new."Id";

                INSERT INTO "SermonParagraphsFts" (
                    rowid,
                    ParagraphId,
                    SermonId,
                    Title,
                    SermonCode,
                    Year,
                    AuthorName,
                    AuthorDisplayName,
                    SourceName,
                    SourceDisplayName,
                    SourceType,
                    ParagraphNumber,
                    SearchText
                )
                SELECT
                    p."Id",
                    p."Id",
                    p."SermonId",
                    new."Title",
                    new."SermonCode",
                    new."Year",
                    COALESCE(a."FullName", ''),
                    COALESCE(a."DisplayName", ''),
                    COALESCE(cs."Name", ''),
                    COALESCE(cs."DisplayName", ''),
                    COALESCE(cs."SourceType", ''),
                    p."ParagraphNumber",
                    p."SearchText"
                FROM "SermonParagraphs" p
                LEFT JOIN "Authors" a ON a."Id" = new."AuthorId"
                LEFT JOIN "ContentSources" cs ON cs."Id" = new."ContentSourceId"
                WHERE p."SermonId" = new."Id";
            END;
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TRIGGER IF NOT EXISTS "SermonParagraphsFts_author_au"
            AFTER UPDATE OF "FullName", "DisplayName" ON "Authors"
            BEGIN
                DELETE FROM "SermonParagraphsFts"
                WHERE "SermonId" IN (
                    SELECT "Id"
                    FROM "Sermons"
                    WHERE "AuthorId" = new."Id"
                );

                INSERT INTO "SermonParagraphsFts" (
                    rowid,
                    ParagraphId,
                    SermonId,
                    Title,
                    SermonCode,
                    Year,
                    AuthorName,
                    AuthorDisplayName,
                    SourceName,
                    SourceDisplayName,
                    SourceType,
                    ParagraphNumber,
                    SearchText
                )
                SELECT
                    p."Id",
                    p."Id",
                    p."SermonId",
                    s."Title",
                    s."SermonCode",
                    s."Year",
                    COALESCE(new."FullName", ''),
                    COALESCE(new."DisplayName", ''),
                    COALESCE(cs."Name", ''),
                    COALESCE(cs."DisplayName", ''),
                    COALESCE(cs."SourceType", ''),
                    p."ParagraphNumber",
                    p."SearchText"
                FROM "SermonParagraphs" p
                JOIN "Sermons" s ON s."Id" = p."SermonId"
                LEFT JOIN "ContentSources" cs ON cs."Id" = s."ContentSourceId"
                WHERE s."AuthorId" = new."Id";
            END;
            """,
            cancellationToken);

        await ExecuteAsync(
            connection,
            """
            CREATE TRIGGER IF NOT EXISTS "SermonParagraphsFts_source_au"
            AFTER UPDATE OF "Name", "DisplayName", "SourceType" ON "ContentSources"
            BEGIN
                DELETE FROM "SermonParagraphsFts"
                WHERE "SermonId" IN (
                    SELECT "Id"
                    FROM "Sermons"
                    WHERE "ContentSourceId" = new."Id"
                );

                INSERT INTO "SermonParagraphsFts" (
                    rowid,
                    ParagraphId,
                    SermonId,
                    Title,
                    SermonCode,
                    Year,
                    AuthorName,
                    AuthorDisplayName,
                    SourceName,
                    SourceDisplayName,
                    SourceType,
                    ParagraphNumber,
                    SearchText
                )
                SELECT
                    p."Id",
                    p."Id",
                    p."SermonId",
                    s."Title",
                    s."SermonCode",
                    s."Year",
                    COALESCE(a."FullName", ''),
                    COALESCE(a."DisplayName", ''),
                    COALESCE(new."Name", ''),
                    COALESCE(new."DisplayName", ''),
                    COALESCE(new."SourceType", ''),
                    p."ParagraphNumber",
                    p."SearchText"
                FROM "SermonParagraphs" p
                JOIN "Sermons" s ON s."Id" = p."SermonId"
                LEFT JOIN "Authors" a ON a."Id" = s."AuthorId"
                WHERE s."ContentSourceId" = new."Id";
            END;
            """,
            cancellationToken);
    }

    private static async Task<bool> SermonParagraphsFtsTriggersExistAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        var triggerNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT name
            FROM sqlite_master
            WHERE type = 'trigger'
              AND name IN (
                  'SermonParagraphsFts_author_au',
                  'SermonParagraphsFts_source_au',
                  'SermonParagraphsFts_sermon_au',
                  'SermonParagraphsFts_au',
                  'SermonParagraphsFts_ad',
                  'SermonParagraphsFts_ai'
              );
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            triggerNames.Add(reader.GetString(0));
        }

        return ExpectedFtsTriggerNames.All(triggerNames.Contains);
    }

    private static async Task RebuildSermonParagraphsFtsAsync(
        SqliteConnection connection,
        CancellationToken cancellationToken)
    {
        // One transaction, so an interrupted rebuild rolls back to the previous index instead of
        // committing the DELETE on its own and leaving search empty or half-built.
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteAsync(connection, """DELETE FROM "SermonParagraphsFts";""", cancellationToken);
        await ExecuteAsync(
            connection,
            """
            INSERT INTO "SermonParagraphsFts" (
                rowid,
                ParagraphId,
                SermonId,
                Title,
                SermonCode,
                Year,
                AuthorName,
                AuthorDisplayName,
                SourceName,
                SourceDisplayName,
                SourceType,
                ParagraphNumber,
                SearchText
            )
            SELECT
                p."Id",
                p."Id",
                p."SermonId",
                s."Title",
                s."SermonCode",
                s."Year",
                COALESCE(a."FullName", ''),
                COALESCE(a."DisplayName", ''),
                COALESCE(cs."Name", ''),
                COALESCE(cs."DisplayName", ''),
                COALESCE(cs."SourceType", ''),
                p."ParagraphNumber",
                p."SearchText"
            FROM "SermonParagraphs" p
            JOIN "Sermons" s ON s."Id" = p."SermonId"
            LEFT JOIN "Authors" a ON a."Id" = s."AuthorId"
            LEFT JOIN "ContentSources" cs ON cs."Id" = s."ContentSourceId";
            """,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<bool> TableHasRowsAsync(
        SqliteConnection connection,
        string tableName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"""SELECT 1 FROM "{tableName}" LIMIT 1;""";
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null && result != DBNull.Value;
    }

    private static async Task<long> ExecuteScalarLongAsync(
        SqliteConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt64(result);
    }

    /// <summary>
    /// Runs a statement and reports how many rows it affected. Most callers ignore the count;
    /// backfills use it to log how much work the repair actually did.
    /// </summary>
    private static async Task<int> ExecuteAsync(
        SqliteConnection connection,
        string sql,
        CancellationToken cancellationToken,
        params SqliteParameter[] parameters)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(parameter);
        }

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
