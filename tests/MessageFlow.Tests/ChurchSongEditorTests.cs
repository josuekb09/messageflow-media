using System.IO;
using MessageFlow.App.ChurchSongs;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.Services;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.Tests;

/// <summary>1.0.13 F5: the song editor and the look of its slides.</summary>
public sealed class ChurchSongEditorTests
{
    private const string Lyrics = "Verse 1\nOne\n\nChorus\nGlory\n\nTwo";

    [Fact]
    public void Editor_splits_moves_styles_and_saves() => Sta.Run(() =>
    {
        ChurchSong? saved = null;
        var editor = new ChurchSongEditorViewModel(new ChurchSong { Language = "fr" }, song => saved = song with { Id = 7 });
        Assert.False(editor.HasChanges);
        Assert.Equal(-1, editor.CurrentIndex);
        Assert.False(editor.Save()); // no title
        editor.Title = " Mon chant ";
        Assert.False(editor.Save()); // no words
        Assert.Null(saved);

        Assert.Equal(3, editor.AddLyrics(Lyrics)); // the empty first slide is replaced
        Assert.Equal(["One", "Glory", "Two"], editor.Slides.Select(slide => slide.Text));
        Assert.Equal(0, editor.CurrentIndex);
        Assert.Equal(0, editor.AddLyrics(" \n"));

        editor.Move(2, 0);
        Assert.Equal(["Two", "One", "Glory"], editor.Slides.Select(slide => slide.Text));
        Assert.Equal("Two", editor.SlideText);
        Assert.False(editor.MoveUpCommand.CanExecute(null));
        editor.MoveDownCommand.Execute(null);
        Assert.Equal(["One", "Two", "Glory"], editor.Slides.Select(slide => slide.Text));

        editor.IsItalic = true;
        editor.Size = editor.Sizes[0];
        editor.IsLeft = true;
        Assert.False(editor.IsCentre);
        Assert.True(editor.Slides[1].Style.Italic);
        Assert.Equal(ChurchSlideStyle.Default, editor.Slides[0].Style);
        editor.ApplyToAllCommand.Execute(null);
        Assert.All(editor.Slides, slide => Assert.Equal((true, 1.3, "left"), (slide.Style.Italic, slide.Style.Size, slide.Style.Align)));

        editor.DuplicateCommand.Execute(null);
        editor.DeleteSlideCommand.Execute(null);
        editor.AddCommand.Execute(null); // a slide without words is not saved
        Assert.True(editor.Save());
        Assert.Equal("Mon chant", saved!.Title);
        Assert.Equal(["One", "Two", "Glory"], saved.Slides.Select(slide => slide.Text));
        Assert.False(editor.HasChanges);
        editor.Author = "x";
        Assert.True(editor.HasChanges);
    });

    [Fact]
    public void Choosing_another_slide_does_not_change_its_look() => Sta.Run(() =>
    {
        var bold = new ChurchSlideStyle { Bold = false, Align = "right", TextColor = "#EEB486", Size = 0.7 };
        var song = new ChurchSong { Id = 1, Title = "t", Slides = [new(ChurchSlideKind.Verse, "a"), new(ChurchSlideKind.Bridge, "b") { Style = bold }] };
        var editor = new ChurchSongEditorViewModel(song, value => value);
        editor.Selected = editor.Slides[1];
        Assert.Equal((false, true, "#EEB486", "0.7", "Bridge"), (editor.IsBold, editor.IsRight, editor.TextColor?.Key, editor.Size?.Key, editor.Kind?.Key));
        editor.Selected = editor.Slides[0];
        editor.Selected = null; // a list box does this while its items move
        editor.Selected = editor.Slides[1];
        Assert.False(editor.HasChanges);
    });

    [Fact]
    public void A_background_travels_with_the_song() => Sta.Run(() =>
    {
        var folder = Path.Combine(Path.GetTempPath(), $"mf-themes-{Guid.NewGuid():N}");
        try
        {
            var here = new ProjectionThemeService(Path.Combine(folder, "a"), Path.Combine(folder, "a.json"));
            var there = new ProjectionThemeService(Path.Combine(folder, "b"), Path.Combine(folder, "b.json"));
            Directory.CreateDirectory(here.ImageDirectory);
            File.WriteAllBytes(Path.Combine(here.ImageDirectory, "p.png"), [1, 2, 3]);
            here.SaveCustom(new ProjectionTheme { Id = "mine", Name = "Mine", Background = ThemeBackgroundKind.Image, ImageFileName = "p.png" });
            here.SaveCustom(new ProjectionTheme { Id = "unused", Name = "Unused" });
            var song = new ChurchSong { Title = "t", Slides = [new(ChurchSlideKind.Verse, "a") { Style = new ChurchSlideStyle { ThemeId = "mine" } }] };
            var path = Path.Combine(folder, "x.mfsong");
            ChurchSongThemes.Pack([song], here).Write(path);
            var file = ChurchSongFile.Read(path)!;
            ChurchSongThemes.Unpack(file, there);
            var theme = Assert.Single(there.Custom);
            Assert.Equal("Mine", theme.Name);
            Assert.Equal([1, 2, 3], File.ReadAllBytes(there.ImagePath(theme)!));
            Assert.Equal("mine", file.Songs[0].Slides[0].Style.ThemeId);

            // A file made by hand cannot write outside the picture folder, nor replace a theme.
            ChurchSongThemes.Unpack(file with { Themes = [file.Themes[0] with { PictureName = @"..\..\evil.png" }] }, there);
            Assert.Single(there.Custom);
            Assert.False(File.Exists(Path.Combine(folder, "evil.png")));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    });

    [Fact]
    public void Slide_styles_are_measured_and_the_other_songs_do_not_change() => Sta.Run(() =>
    {
        const string Words = "Glory to the Lamb\nfor ever and ever";
        ProjectionLayoutResult Layout(double size = 1, bool bold = true, bool italic = false, string words = Words) =>
            ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "Song", "", words, 1920, 1080,
                sizePresetFactor: size, weight: SongSlideLook.Weight(new ChurchSlideStyle { Bold = bold }), italic: italic);

        var normal = ProjectionAutoFitEngine.CalculateLayout(ProjectionContentType.Song, "Song", "", Words, 1920, 1080);
        Assert.Equal(normal, Layout());
        // A song already fills the screen: a larger slide size cannot go past it, a smaller one goes below.
        Assert.Equal(normal.FontSize, Layout(size: 1.3).FontSize);
        Assert.True(Layout(size: 0.7).FontSize < normal.FontSize);

        // A long line: thin letters are narrower, so they may be larger; nothing is ever cut.
        var lines = string.Join('\n', Enumerable.Repeat("The quick brown words of a very long song line that fills the whole screen", 6));
        Assert.True(Layout(1.3, bold: false, words: lines).FontSize >= Layout(1.3, words: lines).FontSize);
        foreach (var layout in new[] { Layout(1.3, true, true, lines), Layout(1.3, false, true, lines) })
        {
            Assert.Equal(lines.Replace("\n", " "), string.Join(' ', layout.Pages).Replace("\n", " "));
        }
    });

    [Theory]
    [InlineData("Slide 12")]
    [InlineData("Couplet 3")]
    [InlineData("Verse 3")]
    [InlineData("Couplet - Slide 4")]
    [InlineData("Chorus")]
    [InlineData("Refrain")]
    [InlineData("Kiitikio - Slide 2")]
    public void Library_part_names_follow_the_menu_language(string label)
    {
        var shown = CardLabels.SongSection(label);
        Assert.Contains(string.Concat(label.Where(char.IsDigit)), shown);
        Assert.DoesNotContain("{0}", shown);
        Assert.Equal(CardLabels.SongSection("Refrain"), CardLabels.SongSection("Chorus"));
        Assert.Equal("Something else", CardLabels.SongSection("Something else"));
    }

    [Fact]
    public void The_installer_never_touches_the_church_songs()
    {
        foreach (var script in new[] { "messageflow.iss", @"tools\Installer\MessageFlowMedia.iss" })
        {
            var text = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), script));
            Assert.DoesNotContain("church_songs", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(@"{localappdata}\MessageFlow\user", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(@"{localappdata}\MessageFlow""", text, StringComparison.OrdinalIgnoreCase);
        }
    }
}
