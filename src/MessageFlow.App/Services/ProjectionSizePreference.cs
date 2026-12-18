using System.IO;
using MessageFlow.Data;

namespace MessageFlow.App.Services;

/// <summary>The operator's S / M / L / XL choice, kept between sessions (projection-size.txt).</summary>
public static class ProjectionSizePreference
{
    /// <summary>Settings file; tools that must not touch the real settings point it elsewhere.</summary>
    public static string SettingsPath { get; set; } =
        Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "projection-size.txt");

    public static string Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var key = File.ReadAllText(SettingsPath).Trim();
                if (ProjectionSizeRule.Presets.Any(preset => string.Equals(preset.Key, key, StringComparison.OrdinalIgnoreCase)))
                {
                    return key.ToUpperInvariant();
                }
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection text size could not be read; Medium is used.", ex);
        }

        return "M";
    }

    public static void Save(string key)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, key);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Projection text size could not be saved.", ex);
        }
    }
}
