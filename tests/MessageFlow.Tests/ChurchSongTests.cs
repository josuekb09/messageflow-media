using System.IO;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Data.ChurchSongs;
using MessageFlow.Search;

namespace MessageFlow.Tests;

/// <summary>1.0.13 F5: the songs the church writes itself.</summary>
public sealed class ChurchSongTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"mf-songs-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ChurchSong Song(string title, params ChurchSlide[] slides) => new() { Title = title, Language = "fr", Slides = slides };

    private static ChurchSlide Verse(string text) => new(ChurchSlideKind.Verse, text);

    private static ChurchSlide Chorus(string text) => new(ChurchSlideKind.Chorus, text);

    [Fact]
    public void Pasted_lyrics_are_cut_at_blank_lines_and_no_word_changes()
    {
        var slides = LyricsSplitter.Split("Couplet 1\r\nÔ Dieu, « Toi »  seul !\r\nJ'attends… \r\n\r\n[Refrain]\r\n\r\nAlléluia\r\n\r\n \r\nVerse of the day\r\n\r\nPont :\r\nMungu ni mwema");
        Assert.Equal([ChurchSlideKind.Verse, ChurchSlideKind.Chorus, ChurchSlideKind.Verse, ChurchSlideKind.Bridge], slides.Select(slide => slide.Kind));
        Assert.Equal(["Ô Dieu, « Toi »  seul !\nJ'attends…", "Alléluia", "Verse of the day", "Mungu ni mwema"], slides.Select(slide => slide.Text));
        Assert.Empty(LyricsSplitter.Split("  \n\n"));
    }

    [Fact]
    public void A_block_that_comes_back_is_the_chorus()
    {
        var slides = LyricsSplitter.Split("one\n\nrefrain words\n\ntwo\n\nRefrain words");
        Assert.Equal([ChurchSlideKind.Verse, ChurchSlideKind.Chorus, ChurchSlideKind.Verse, ChurchSlideKind.Chorus], slides.Select(slide => slide.Kind));
    }

    [Fact]
    public void The_chorus_comes_back_after_each_verse_once()
    {
        var song = Song("x", Verse("1"), Chorus("C1"), Chorus("C2"), Verse("2"), Verse("3"), new ChurchSlide(ChurchSlideKind.Bridge, "B"));
        Assert.Equal("1 C1 C2 2 3 B", string.Join(' ', song.InOrder().Select(item => item.Slide.Text)));
        var repeated = (song with { RepeatChorus = true }).InOrder();
        Assert.Equal("1 C1 C2 2 C1 C2 3 C1 C2 B", string.Join(' ', repeated.Select(item => item.Slide.Text)));
        Assert.Equal([1, 0, 0, 2, 0, 0, 3, 0, 0, 1], repeated.Select(item => item.Number));
        Assert.Equal(3, (Song("x", Verse("1"), Verse("2"), Verse("3")) with { RepeatChorus = true }).InOrder().Count);
    }

    [Fact]
    public void A_saved_song_comes_back_exactly_and_can_be_changed_and_deleted()
    {
        var store = new ChurchSongStore(folder);
        Assert.Empty(store.All());
        Assert.False(File.Exists(store.DatabasePath)); // looking does not create anything
        var styled = Verse("Ligne 1\nLigne « 2 »") with { Style = new ChurchSlideStyle { Size = 1.25, Bold = false, Italic = true, Align = "left", TextColor = "#FFD966", ThemeId = "navy" } };
        var saved = store.Save(Song("Béni soit l'Éternel", styled, Chorus("Refrain")) with { MusicalKey = "Sol", Author = "Frère K.", RepeatChorus = true });
        var read = Assert.Single(new ChurchSongStore(folder).All());
        Assert.True(read.SameContent(saved));
        Assert.Equal(saved.Id, read.Id);
        Assert.Equal(styled.Style, read.Slides[0].Style);

        store.Save(read with { Title = "Autre titre" });
        Assert.Equal("Autre titre", Assert.Single(store.All()).Title);
        store.Delete(read.Id);
        Assert.Empty(store.All());
        Assert.Throws<InvalidOperationException>(() => store.Save(read));
        Assert.True(store.Save(Song("Nouveau", Verse("a"))).Id > read.Id); // a number is never used twice
    }

    [Fact]
    public void One_backup_a_week_and_the_last_eight_are_kept()
    {
        var store = new ChurchSongStore(folder);
        Assert.Null(store.BackupIfDue(DateTime.Now));
        store.Save(Song("Chant", Verse("a")));
        var day = new DateTime(2026, 1, 4, 9, 0, 0);
        Assert.NotNull(store.BackupIfDue(day));
        Assert.Null(store.BackupIfDue(day.AddDays(6)));
        for (var week = 1; week <= 10; week++)
        {
            Assert.NotNull(store.BackupIfDue(day.AddDays(7 * week)));
        }

        var kept = store.Backups();
        Assert.Equal(8, kept.Count);
        Assert.Contains("2026-03-15", kept[0]);
        // A backup is a whole database: put back, it gives the songs again.
        File.Copy(kept[0], store.DatabasePath, overwrite: true);
        Assert.Equal("Chant", Assert.Single(store.All()).Title);
    }

    [Fact]
    public void Export_and_import_on_another_pc_without_replacing_anything()
    {
        var here = new ChurchSongStore(folder);
        var song = here.Save(Song("Chant", Verse("Ô « mots »\nligne 2")));
        var path = Path.Combine(folder, "chants.mfsong");
        new ChurchSongFile { Songs = here.All() }.Write(path);
        Assert.Contains("Ô « mots »", File.ReadAllText(path)); // readable text
        var there = new ChurchSongStore(Path.Combine(folder, "other"));
        there.Save(Song("Local", Verse("z")));
        Assert.Equal((1, 0), there.Import(ChurchSongFile.Read(path)!.Songs));
        Assert.Equal((0, 1), there.Import(ChurchSongFile.Read(path)!.Songs));
        Assert.Equal(["Chant", "Local"], there.All().Select(saved => saved.Title));

        // Changed on the other PC: both versions are kept.
        there.Save(there.All()[0] with { Author = "X" });
        Assert.Equal((1, 0), there.Import(ChurchSongFile.Read(path)!.Songs));
        Assert.Equal(3, there.All().Count);
        Assert.Equal(3, there.All().Select(saved => saved.Guid).Distinct().Count());

        File.WriteAllText(path, "{\"Format\":\"something else\"}");
        Assert.Null(ChurchSongFile.Read(path));
        File.WriteAllText(path, "not json");
        Assert.Null(ChurchSongFile.Read(path));
        Assert.Equal(song.Title, here.All()[0].Title);
    }

    [Fact]
    public void Church_songs_are_found_like_the_other_songs()
    {
        var index = new ChurchSongIndex([
            Song("Béni soit l'Éternel", Verse("Je chanterai"), Chorus("Gloire à l’Agneau")) with { Id = 1 },
            Song("Gloire", Verse("x")) with { Id = 2 },
            Song("Mungu ni mwema", Verse("gloire")) with { Id = 3, Language = "sw" }]);
        Assert.Equal([1], index.Search("beni SOIT").Select(hit => hit.Song.Id));
        var agneau = Assert.Single(index.Search("gloire a l'agneau"));
        Assert.Equal((1, 1), (agneau.Song.Id, agneau.Order)); // opens on the chorus
        Assert.Equal([2, 1], index.Search("gloire", "fr").Select(hit => hit.Song.Id));
        Assert.Equal(3, index.Search("").Count);
        Assert.Empty(index.Search("absent"));
        Assert.Equal(0, ChurchSongIndex.RankOfTitle("25. TITRE", "25"));
    }
}
