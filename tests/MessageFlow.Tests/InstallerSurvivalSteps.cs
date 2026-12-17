using System.IO;
using MessageFlow.Core.ChurchSongs;
using MessageFlow.Data.ChurchSongs;

namespace MessageFlow.Tests;

/// <summary>
/// Steps of tools\Installer\test-update-keeps-songs.ps1, which installs an update over an older version:
/// MF_SURVIVAL=write puts a song in the real church-song folder, MF_SURVIVAL=check finds it unchanged,
/// MF_SURVIVAL=clean takes it away. In a normal test run they do nothing.
/// </summary>
public sealed class InstallerSurvivalSteps
{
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
        switch (step)
        {
            case "write":
                if (found is null)
                {
                    store.Save(Song());
                }

                break;
            case "check":
                Assert.True(found is not null, $"the song is not in {store.DatabasePath}");
                Assert.True(found.SameContent(Song()), "the song changed");
                Assert.True(File.Exists(store.DatabasePath));
                break;
            case "clean":
                if (found is not null)
                {
                    store.Delete(found.Id);
                }

                break;
            default:
                Assert.Fail($"unknown step {step}");
                break;
        }
    }
}
