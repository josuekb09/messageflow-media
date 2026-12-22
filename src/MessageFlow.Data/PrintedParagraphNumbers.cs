using System.Collections.Frozen;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Data;

/// <summary>The numbers printed in the source PDF for one stored paragraph.</summary>
/// <param name="Numbers">Empty when the PDF prints no number; two when it holds two printed paragraphs.</param>
/// <param name="IsContinuation">The piece has no number of its own and follows the paragraph of that number.</param>
public sealed record PrintedParagraphNumber(IReadOnlyList<int> Numbers, bool IsContinuation);

/// <summary>
/// 1.0.14: in some sermons the stored order number is not the number printed in the PDF. The printed
/// numbers are kept in a table of their own, so ids, order, texts, favourites and history stay as
/// they are. A paragraph without a line there has the same number in both; a library without the
/// table works as before.
/// </summary>
public static class PrintedParagraphNumbers
{
    public const string TableName = "PrintedParagraphNumbers";

    public const string CreateTableSql =
        $"""
        CREATE TABLE IF NOT EXISTS "{TableName}" (
            "SermonParagraphId" INTEGER NOT NULL REFERENCES "SermonParagraphs" ("Id") ON DELETE CASCADE,
            "Position" INTEGER NOT NULL,
            "PrintedNumber" INTEGER NULL,
            "IsContinuation" INTEGER NOT NULL,
            PRIMARY KEY ("SermonParagraphId", "Position")
        ) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS "IX_{TableName}_PrintedNumber" ON "{TableName}" ("PrintedNumber");
        """;

    private static volatile FrozenDictionary<int, PrintedParagraphNumber> loaded = FrozenDictionary<int, PrintedParagraphNumber>.Empty;

    /// <summary>Reads the table of this library into memory (some thousand short lines). Returns how many paragraphs it names.</summary>
    public static int Load(string databasePath)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        connection.Open();
        loaded = Read(connection).ToFrozenDictionary();
        return loaded.Count;
    }

    public static PrintedParagraphNumber? For(int paragraphId) => loaded.GetValueOrDefault(paragraphId);

    /// <summary>True when the paragraph is the one an operator reading the PDF calls <paramref name="typed"/>.</summary>
    public static bool Answers(int paragraphId, int storedNumber, int typed) =>
        For(paragraphId) is { } printed
            ? !printed.IsContinuation && printed.Numbers.Contains(typed)
            : storedNumber == typed;

    public static bool TableExists(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = $name";
        command.Parameters.AddWithValue("$name", TableName);
        return (long)command.ExecuteScalar()! > 0;
    }

    /// <summary>The condition "paragraph p has this number", by printed number when the library has the table.</summary>
    public static string NumberCondition(string parameter, bool tableExists) =>
        tableExists
            ? $"((p.ParagraphNumber = {parameter} AND NOT EXISTS (SELECT 1 FROM {TableName} x WHERE x.SermonParagraphId = p.Id)) " +
              $"OR p.Id IN (SELECT SermonParagraphId FROM {TableName} WHERE PrintedNumber = {parameter} AND IsContinuation = 0))"
            : $"p.ParagraphNumber = {parameter}";

    private static Dictionary<int, PrintedParagraphNumber> Read(SqliteConnection connection)
    {
        var rows = new Dictionary<int, PrintedParagraphNumber>();
        if (!TableExists(connection))
        {
            return rows;
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT SermonParagraphId, PrintedNumber, IsContinuation FROM {TableName} ORDER BY SermonParagraphId, Position";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            int[] number = reader.IsDBNull(1) ? [] : [reader.GetInt32(1)];
            rows[id] = rows.TryGetValue(id, out var before)
                ? before with { Numbers = [.. before.Numbers, .. number] }
                : new PrintedParagraphNumber(number, reader.GetBoolean(2));
        }

        return rows;
    }
}
