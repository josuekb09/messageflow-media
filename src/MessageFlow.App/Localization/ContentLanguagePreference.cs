using System.IO;
using MessageFlow.Core.Localization;
using MessageFlow.Data;

namespace MessageFlow.App.Localization;

/// <summary>
/// The language of the library shown (sermons, Bible, songs), saved apart from the language of
/// the menus (<see cref="UiLanguagePreference"/>) so the two are never mixed by accident. Before
/// 1.0.12 one choice did both; an existing install therefore starts with its content in the
/// language its menus already used.
/// </summary>
public static class ContentLanguagePreference
{
    private static string SettingsPath =>
        Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "content-language.txt");

    public static AppLanguage Load()
    {
        try
        {
            return File.Exists(SettingsPath)
                ? AppLanguages.FromCode(File.ReadAllText(SettingsPath).Trim())
                : UiLanguagePreference.Load();
        }
        catch
        {
            return UiLanguagePreference.Load();
        }
    }

    public static void Save(AppLanguage language)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, language.Code);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Content language preference could not be saved.", ex);
        }
    }
}
