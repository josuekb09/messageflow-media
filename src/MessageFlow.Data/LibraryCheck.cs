using System.Buffers.Binary;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Data;

/// <summary>
/// 1.0.13 F6: a check of the library fast enough for every start (a few milliseconds, whatever the
/// size): the file is a database, it is whole (a copy that stopped half way is the usual damage),
/// and the books can be read. Reading all 1.7 GB would take minutes on a USB disk.
/// </summary>
public static class LibraryCheck
{
    private static readonly string[] NeededTables = ["Sermons", "SermonParagraphs", "BibleBooks", "BibleVerses"];

    /// <summary>What is wrong, for the log, or null when the library can be used.</summary>
    public static string? FindDamage(string databasePath)
    {
        try
        {
            Span<byte> header = stackalloc byte[100];
            using (var file = new FileStream(databasePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length ||
                    !header[..16].SequenceEqual("SQLite format 3\0"u8))
                {
                    return "the file is not a database";
                }

                long pageSize = BinaryPrimitives.ReadUInt16BigEndian(header[16..]);
                if (pageSize == 1)
                {
                    pageSize = 65536;
                }

                var pages = BinaryPrimitives.ReadUInt32BigEndian(header[28..]);
                var changeCounter = BinaryPrimitives.ReadUInt32BigEndian(header[24..]);
                var countIsValidFor = BinaryPrimitives.ReadUInt32BigEndian(header[92..]);
                if (changeCounter == countIsValidFor && file.Length < pages * pageSize)
                {
                    return $"the file is cut short: {file.Length:N0} bytes instead of {pages * pageSize:N0}";
                }
            }

            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
                DefaultTimeout = 5
            }.ToString());
            connection.Open();
            foreach (var table in NeededTables)
            {
                using var command = connection.CreateCommand();
                command.CommandText = $"SELECT * FROM \"{table}\" LIMIT 1";
                using var reader = command.ExecuteReader();
                reader.Read();
            }

            return null;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
        {
            // Busy: another program is writing; the ordinary start waits for it.
            return null;
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }
}
