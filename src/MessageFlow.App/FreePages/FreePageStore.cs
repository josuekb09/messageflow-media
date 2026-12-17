using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media.Imaging;
using MessageFlow.Data;

namespace MessageFlow.App.FreePages;

/// <summary>
/// Saved free pages and their media, in <c>user-content\free-pages</c>. Media are copied in so a
/// page still works next Sunday even if the original file was moved or deleted.
/// </summary>
public sealed class FreePageStore
{
    public static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic"];

    public static readonly string[] VideoExtensions = [".mp4", ".m4v", ".mov", ".wmv", ".avi", ".mkv", ".webm", ".mpg", ".mpeg", ".3gp", ".asf"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public FreePageStore(string rootDirectory)
    {
        RootDirectory = rootDirectory;
    }

    public static FreePageStore Default { get; } =
        new(Path.Combine(MessageFlowDatabase.UserContentDirectory, "free-pages"));

    public string RootDirectory { get; }

    public string MediaDirectory => Path.Combine(RootDirectory, "media");

    private string PagesFile => Path.Combine(RootDirectory, "pages.json");

    public static bool IsImageFile(string path) =>
        ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static bool IsVideoFile(string path) =>
        VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public string? MediaPath(FreePage page) =>
        page.HasMedia ? Path.Combine(MediaDirectory, page.MediaFileName!) : null;

    /// <summary>F4: the easy copy (H.264 1080p) of a heavy video, beside its original.</summary>
    public static string EasyCopyPath(string original) => Path.ChangeExtension(original, ".easy.mp4");

    /// <summary>The video file to play: the easy copy when there is one, else the original.</summary>
    public string? VideoPath(FreePage page) =>
        MediaPath(page) is { } original ? (File.Exists(EasyCopyPath(original)) ? EasyCopyPath(original) : original) : null;

    public IReadOnlyList<FreePage> Load()
    {
        try
        {
            if (!File.Exists(PagesFile))
            {
                return [];
            }

            var pages = JsonSerializer.Deserialize<List<FreePage>>(File.ReadAllText(PagesFile), JsonOptions) ?? [];
            return pages.OrderByDescending(page => page.SavedAt).ToList();
        }
        catch (Exception ex)
        {
            App.LogStartupError("Saved free pages could not be read.", ex);
            return [];
        }
    }

    public void SaveAll(IEnumerable<FreePage> pages)
    {
        Directory.CreateDirectory(RootDirectory);
        var temporary = PagesFile + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(pages.ToList(), JsonOptions));
        File.Move(temporary, PagesFile, overwrite: true);
    }

    /// <summary>Copies a picture or video into the media folder and returns its new file name.</summary>
    public string ImportMediaFile(string sourcePath)
    {
        Directory.CreateDirectory(MediaDirectory);
        var name = $"{Guid.NewGuid():N}{Path.GetExtension(sourcePath).ToLowerInvariant()}";
        File.Copy(sourcePath, Path.Combine(MediaDirectory, name));
        return name;
    }

    /// <summary>Saves a picture from the clipboard as PNG in the media folder.</summary>
    public string ImportBitmap(BitmapSource bitmap)
    {
        Directory.CreateDirectory(MediaDirectory);
        var name = $"{Guid.NewGuid():N}.png";
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(Path.Combine(MediaDirectory, name));
        encoder.Save(stream);
        return name;
    }

    /// <summary>Removes media files no saved page and no open draft uses any more.</summary>
    public void DeleteUnusedMedia(IEnumerable<string?> stillUsed)
    {
        try
        {
            if (!Directory.Exists(MediaDirectory))
            {
                return;
            }

            var keep = stillUsed.Where(name => !string.IsNullOrWhiteSpace(name))
                .SelectMany(name => new[] { name!, EasyCopyPath(name!) })
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(MediaDirectory))
            {
                if (!keep.Contains(Path.GetFileName(file)))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch (IOException)
                    {
                        // In use by the projector right now: removed next time.
                    }
                }
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Unused free-page media could not be cleaned.", ex);
        }
    }
}
