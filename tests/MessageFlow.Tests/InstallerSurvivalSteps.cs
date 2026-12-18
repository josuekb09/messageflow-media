using System.IO;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Data.ChurchSongs;
using Microsoft.Data.Sqlite;

namespace MessageFlow.Tests;

/// <summary>
/// Steps of tools\Installer\test-update-keeps-songs.ps1, which installs an update over an older version:
/// MF_SURVIVAL=write puts a church song in the church-song folder and, when MF_SURVIVAL_APP names the
/// installed folder, a favourite paragraph, a favourite verse and a setting file in it;
/// MF_SURVIVAL=check finds them unchanged; MF_SURVIVAL=clean takes the song and the note away.
/// In a normal test run they do nothing.
/// </summary>
public sealed class InstallerSurvivalSteps
{
    private const string Witness = "MF survival witness";
    private static readonly Guid Id = Guid.Parse("5f1b8c1e-0c53-4c0b-9a3e-1013f5f5f5f5");

    private static ChurchSong Song() => new()
    {
        Guid = Id,
        Title = "Chant témoin de la mise à jour",
        Language = "fr",
        MusicalKey = "Sol",
        Author = "MessageFlow",
        RepeatChorus = true,
        Slides =
        [
            new(ChurchSlideKind.Verse, "Ô Seigneur, « garde »\nces paroles") { Style = new ChurchSlideStyle { Italic = true, Size = 0.85, TextColor = "#EEB486" } },
            new(ChurchSlideKind.Chorus, "Bwana asifiwe"),
        ]
    };

    [Fact]
    public void Run_the_step_asked_for()
    {
        var step = Environment.GetEnvironmentVariable("MF_SURVIVAL");
        if (string.IsNullOrEmpty(step))
        {
            return;
        }

        var store = new ChurchSongStore(ChurchSongStore.DefaultDirectory);
        var found = store.All().FirstOrDefault(song => song.Guid == Id);
        var app = Environment.GetEnvironmentVariable("MF_SURVIVAL_APP");
        var note = Path.Combine(store.Directory, "survival-paragraph.txt");
        switch (step)
        {
            case "write":
                if (found is null)
                {
                    store.Save(Song());
                }

                if (app is { Length: > 0 })
                {
                    File.WriteAllText(note, WriteFavourites(Library(app)));
                    Directory.CreateDirectory(Path.Combine(app, "settings"));
                    File.WriteAllText(Path.Combine(app, "settings", "survival-witness.txt"), "kept");
                }

                break;
            case "check":
                Assert.True(found is not null, $"the song is not in {store.DatabasePath}");
                Assert.True(found.SameContent(Song()), "the song changed");
                if (app is { Length: > 0 } && File.Exists(Library(app)))
                {
                    var (paragraph, verse) = ReadFavourites(Library(app));
                    // The same paragraph; a newer library may have corrected its quotation marks.
                    Assert.Equal(Plain(File.ReadAllText(note)), Plain(paragraph));
                    Assert.True(verse, "the favourite verse is gone");
                    Assert.Equal("kept", File.ReadAllText(Path.Combine(app, "settings", "survival-witness.txt")));
                }

                break;
            case "clean":
                if (found is not null)
                {
                    store.Delete(found.Id);
                }

                File.Delete(note);
                break;
            default:
                Assert.Fail($"unknown step {step}");
                break;
        }
    }

    private static string Plain(string text) =>
        text.Replace('“', '"').Replace('”', '"').Replace('‘', '\'').Replace('’', '\'');

    private static string Library(string app) => Path.Combine(app, "database", "messageflow.db");

    /// <summary>A paragraph of the middle of the library and John 3:16, as an operator would mark them.</summary>
    private static string WriteFavourites(string library)
    {
        using var connection = new SqliteConnection($"Data Source={library};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            $"""
            INSERT INTO FavoriteParagraphs (SermonParagraphId, CreatedAt, Notes)
            SELECT Id, '2026-12-13 10:00:00', '{Witness}' FROM SermonParagraphs ORDER BY Id LIMIT 1 OFFSET 100000;
            INSERT INTO BibleFavoriteVerses (BibleVerseId, CreatedAt, Notes)
            SELECT v.Id, '2026-12-13 10:01:00', '{Witness}' FROM BibleVerses v JOIN BibleBooks b ON b.Id = v.BookId
            WHERE b.BookOrder = 43 AND v.Chapter = 3 AND v.Verse = 16 LIMIT 1;
            SELECT p.Text FROM FavoriteParagraphs f JOIN SermonParagraphs p ON p.Id = f.SermonParagraphId WHERE f.Notes = '{Witness}';
            """;
        return (string)command.ExecuteScalar()!;
    }

    private static (string Paragraph, bool Verse) ReadFavourites(string library)
    {
        using var connection = new SqliteConnection($"Data Source={library};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            $"""
            SELECT (SELECT p.Text FROM FavoriteParagraphs f JOIN SermonParagraphs p ON p.Id = f.SermonParagraphId WHERE f.Notes = '{Witness}'),
                   (SELECT count(*) FROM BibleFavoriteVerses WHERE Notes = '{Witness}')
            """;
        using var reader = command.ExecuteReader();
        reader.Read();
        return (reader.IsDBNull(0) ? "(no favourite paragraph)" : reader.GetString(0), reader.GetInt64(1) > 0);
    }
}
