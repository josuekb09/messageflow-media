using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MessageFlow.Core.ChurchSongs;

/// <summary>A background made on the other PC: its settings, and its picture when it has one.</summary>
public sealed record ChurchSongTheme(string Id, JsonElement Settings, string? PictureName, byte[]? Picture);

/// <summary>A .mfsong file: one or more church songs, to take to another PC (USB key, WhatsApp…).</summary>
public sealed record ChurchSongFile
{
    public const string Extension = ".mfsong";
    public const string FormatName = "MessageFlow church songs";
    public const int CurrentVersion = 1;

    internal static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public string Format { get; init; } = FormatName;

    public int Version { get; init; } = CurrentVersion;

    public IReadOnlyList<ChurchSong> Songs { get; init; } = [];

    public IReadOnlyList<ChurchSongTheme> Themes { get; init; } = [];

    public void Write(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Options));

    /// <summary>Null when the file is not a .mfsong file this version can read.</summary>
    public static ChurchSongFile? Read(string path)
    {
        try
        {
            var file = JsonSerializer.Deserialize<ChurchSongFile>(File.ReadAllText(path), Options);
            return file is { Format: FormatName, Version: <= CurrentVersion, Songs.Count: > 0 } &&
                   file.Songs.All(song => song is { Title: not null, Slides: not null } && song.Slides.All(slide => slide is { Text: not null, Style: not null }))
                ? file
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string SlidesToJson(IReadOnlyList<ChurchSlide> slides) => JsonSerializer.Serialize(slides, Options);

    public static IReadOnlyList<ChurchSlide> SlidesFromJson(string json) => JsonSerializer.Deserialize<List<ChurchSlide>>(json, Options) ?? [];
}
