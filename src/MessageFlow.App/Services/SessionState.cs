using System.IO;
using System.Text.Json;
using MessageFlow.Data;

namespace MessageFlow.App.Services;

/// <summary>
/// 1.0.13 F6: where the operator is (tab and item in the preview), written while MessageFlow runs and
/// removed when it closes normally. Found at the next start, it means MessageFlow did not close
/// normally (crash, power cut), and the operator is put back there. Nothing is projected by itself.
/// </summary>
public sealed record SessionState(string Tab, ProjectedTodayEntry? Open)
{
    public static string DefaultPath => Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "session.json");

    public string ToJson() => JsonSerializer.Serialize(this);

    public static SessionState? Load(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            return File.Exists(path) ? JsonSerializer.Deserialize<SessionState>(File.ReadAllText(path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static void Write(string json, string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Only the recovery after a crash is lost.
        }
    }

    public static void Clear(string? path = null)
    {
        try
        {
            File.Delete(path ?? DefaultPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The next start reopens the last item: harmless.
        }
    }
}
