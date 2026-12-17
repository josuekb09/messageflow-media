using System.IO;
using System.Text.Json;
using MessageFlow.Data;

namespace MessageFlow.App.Services;

/// <summary>
/// 1.0.13 F3: the "Already projected" panel as the operator left it. Open is null until the operator
/// opens or closes it (then the size of the window decides); Height is null until it is dragged.
/// </summary>
public sealed record RightPanelPreference(bool? Open = null, double? Height = null)
{
    internal static string DefaultPath => Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "right-panel.json");

    public static RightPanelPreference Load(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            return File.Exists(path) ? JsonSerializer.Deserialize<RightPanelPreference>(File.ReadAllText(path)) ?? new() : new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only the next start forgets it.
        }
    }
}
