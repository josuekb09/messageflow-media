using System.IO;
using System.Text.Json;
using MessageFlow.App.FreePages;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.App.ChurchSongs;

/// <summary>Takes the backgrounds made on one PC along with the songs that use them.</summary>
public static class ChurchSongThemes
{
    public static ChurchSongFile Pack(IReadOnlyList<ChurchSong> songs, ProjectionThemeService service)
    {
        var used = songs.SelectMany(song => song.Slides).Select(slide => slide.Style.ThemeId).ToHashSet();
        return new ChurchSongFile
        {
            Songs = songs,
            Themes = service.Custom.Where(theme => used.Contains(theme.Id)).Select(theme =>
            {
                var picture = service.ImagePath(theme) is { } path && File.Exists(path) ? File.ReadAllBytes(path) : null;
                return new ChurchSongTheme(theme.Id, JsonSerializer.SerializeToElement(theme), picture is null ? null : theme.ImageFileName, picture);
            }).ToList()
        };
    }

    /// <summary>Adds the backgrounds this PC does not have; one already here is never changed.</summary>
    public static void Unpack(ChurchSongFile file, ProjectionThemeService service)
    {
        foreach (var packed in file.Themes)
        {
            if (service.Find(packed.Id) is not null || packed.Settings.Deserialize<ProjectionTheme>() is not { } theme || theme.Id != packed.Id)
            {
                continue;
            }

            if (packed is { Picture: { } picture, PictureName: { } given } && FreePageStore.IsImageFile(given))
            {
                // Only the name, never a folder from the file.
                var name = Path.GetFileName(given);
                var target = Path.Combine(service.ImageDirectory, name);
                Directory.CreateDirectory(service.ImageDirectory);
                if (!File.Exists(target))
                {
                    File.WriteAllBytes(target, picture);
                }

                theme = theme with { ImageFileName = name };
            }
            else
            {
                theme = theme with { ImageFileName = null };
            }

            service.SaveCustom(theme with { IsBuiltIn = false });
        }
    }
}
