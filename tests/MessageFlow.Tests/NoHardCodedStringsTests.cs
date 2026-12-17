using System.IO;
using System.Text.RegularExpressions;
using MessageFlow.Core.Localization;

namespace MessageFlow.Tests;

/// <summary>
/// Language harmony (1.0.12): a French or Kiswahili operator must never meet an English sentence
/// in the operator window. These checks fail on any user-visible text written in the code or the
/// operator XAML instead of the string tables, on any key missing from a language, and on any
/// French or Kiswahili text that is still the English one.
/// </summary>
public sealed class NoHardCodedStringsTests
{
    /// <summary>C# files of the operator path: every text they show goes through Loc.</summary>
    private static readonly string[] OperatorCode =
    [
        @"src\MessageFlow.App\ViewModels\MainViewModel.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.FreePage.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.SmartBible.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.Localization.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.SermonFinder.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.LiveBackground.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.ProjectedToday.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.Video.cs",
        @"src\MessageFlow.App\MainWindow.xaml.cs",
        @"src\MessageFlow.App\MainWindow.FreePage.cs",
        @"src\MessageFlow.App\ProjectWindow.xaml.cs",
        @"src\MessageFlow.App\App.xaml.cs",
        @"src\MessageFlow.App\SettingsWindow.xaml.cs",
        @"src\MessageFlow.App\AdminPinWindow.xaml.cs",
        @"src\MessageFlow.App\ViewModels\MainViewModel.Stability.cs",
    ];

    private static readonly string[] OperatorXaml =
    [
        @"src\MessageFlow.App\MainWindow.xaml",
        @"src\MessageFlow.App\ProjectWindow.xaml",
        @"src\MessageFlow.App\ThemeEditorWindow.xaml",
        @"src\MessageFlow.App\ChurchSongEditorWindow.xaml",
        @"src\MessageFlow.App\AdminToolsWindow.xaml",
        @"src\MessageFlow.App\SettingsWindow.xaml",
        @"src\MessageFlow.App\AdminPinWindow.xaml",
        @"src\MessageFlow.App\ManageSourcesWindow.xaml",
        @"src\MessageFlow.App\AddContentSourceWindow.xaml",
        @"src\MessageFlow.App\LibraryImportWindow.xaml",
        @"src\MessageFlow.App\ImportPreviewWindow.xaml",
        @"src\MessageFlow.App\ProductionVerificationWindow.xaml",
        @"src\MessageFlow.App\KeyboardHelpWindow.xaml",
    ];

    /// <summary>
    /// Texts that are rightly the same: names, codes, symbols, and words that are spelt the same
    /// in French ("sermon", "document", "Centre", "Volume", "Auto") or Kiswahili ("Video").
    /// </summary>
    private static readonly HashSet<string> SameInEveryLanguage = new(StringComparer.Ordinal)
    {
        "Description", "Source", "Sources", "Type", "Documents",
        "MessageFlow", "OK", "KJV", "LSG", "SWHULB", "A-", "A+", "Menus", "Bible", "Ctrl+F", "Esc",
        "Sermons", "Sermons > {0}", "sermon", "document", "Centre", "Volume", "Logo (L)", "Auto", "Video",
        "Page {0}", "Administration", "Administration…",
        // Names printed on the keys of the keyboard (1.0.13 F6 keyboard help).
        "Enter", "Enter  ·  Shift+Enter  ·  Esc", "Enter  ·  Shift+Enter  ·  ↓ ↑", "↑  ←  Page Up", "↓ → ↑ ←  Backspace  Esc",
    };

    private static readonly Regex StatusAssignment = new(
        @"\b(StatusText|FreePageMessage|SermonWithinSearchStatus)\s*=\s*\$?""",
        RegexOptions.Compiled);

    private static readonly Regex MessageBoxCall = new(@"MessageBox\.Show\(", RegexOptions.Compiled);

    private static readonly Regex Literal = new(@"\$?@?""(?:[^""\\]|\\.)*""", RegexOptions.Compiled);

    private static readonly Regex XamlLiteral = new(
        @"\b(Content|Text|ToolTip|Header|Title)=""(?<value>[^""{][^""]*)""",
        RegexOptions.Compiled);

    private static readonly Regex XamlKey = new(@"\{loc:Tr\s+(?<key>[A-Za-z0-9_]+)\}", RegexOptions.Compiled);

    private static readonly Regex CodeKey = new(
        @"Loc\.(?:T|F|Count)\(\s*(?:[^,()""]+,\s*)?""(?<key>[A-Za-z0-9_]+)""|""(?<key>(?:Msg|Box|Cap|Word)_[A-Za-z0-9_]+)""",
        RegexOptions.Compiled);

    internal static string Root()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "MessageFlow.sln")))
            {
                return directory.FullName;
            }
        }

        // Builds can live outside the repository (E:\Cache\mf); the library path points back to it.
        var library = TestLibrary.Find();
        var fromLibrary = library is null ? null : Directory.GetParent(Path.GetDirectoryName(library)!)?.FullName;
        if (fromLibrary is not null && File.Exists(Path.Combine(fromLibrary, "MessageFlow.sln")))
        {
            return fromLibrary;
        }

        var configured = Environment.GetEnvironmentVariable("MF_REPO_ROOT");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(Path.Combine(configured, "MessageFlow.sln")))
        {
            return configured;
        }

        throw new InvalidOperationException("MessageFlow.sln was not found; set MF_REPO_ROOT or MF_LIBRARY_DB.");
    }

    private static int LineOf(string text, int index) => text.AsSpan(0, index).Count('\n') + 1;

    private static bool HasWords(string literal) => Regex.IsMatch(literal, "[A-Za-z]{2}");

    [Fact]
    public void Operator_code_never_assigns_an_english_sentence_to_the_status_line()
    {
        var root = Root();
        var hits = new List<string>();
        foreach (var file in OperatorCode)
        {
            var text = File.ReadAllText(Path.Combine(root, file));
            foreach (Match match in StatusAssignment.Matches(text))
            {
                hits.Add($"{file}:{LineOf(text, match.Index)}");
            }
        }

        Assert.True(hits.Count == 0, "Hard-coded status text:\n" + string.Join('\n', hits));
    }

    [Fact]
    public void Operator_code_never_shows_a_dialog_with_english_text()
    {
        var root = Root();
        var hits = new List<string>();
        foreach (var file in OperatorCode)
        {
            var text = File.ReadAllText(Path.Combine(root, file));
            foreach (Match call in MessageBoxCall.Matches(text))
            {
                var end = text.IndexOf(");", call.Index, StringComparison.Ordinal);
                var arguments = text[call.Index..(end < 0 ? text.Length : end)];
                foreach (Match literal in Literal.Matches(arguments))
                {
                    var value = literal.Value.TrimStart('$', '@').Trim('"');
                    // A key of the string tables (Loc.T(flag ? "Word_Yes" : "Word_No")) is not text.
                    var isTableKey = Regex.IsMatch(value, "^[A-Za-z]+_[A-Za-z0-9_]+$") && UiStringsEnglish.Values.ContainsKey(value);
                    if (HasWords(value) && !SameInEveryLanguage.Contains(value) && !isTableKey && !IsKeyArgument(arguments, literal.Index))
                    {
                        hits.Add($"{file}:{LineOf(text, call.Index + literal.Index)} {literal.Value}");
                    }
                }
            }
        }

        Assert.True(hits.Count == 0, "Hard-coded dialog text:\n" + string.Join('\n', hits));

        static bool IsKeyArgument(string arguments, int index)
        {
            var before = arguments[..index].TrimEnd();
            return before.EndsWith("Loc.T(", StringComparison.Ordinal) || before.EndsWith("Loc.F(", StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Operator_windows_have_no_english_text_written_in_the_xaml()
    {
        var root = Root();
        var hits = new List<string>();
        foreach (var file in OperatorXaml)
        {
            var text = File.ReadAllText(Path.Combine(root, file));
            foreach (Match match in XamlLiteral.Matches(text))
            {
                var value = match.Groups["value"].Value;
                if (HasWords(value) && !SameInEveryLanguage.Contains(value))
                {
                    hits.Add($"{file}:{LineOf(text, match.Index)} {match.Value}");
                }
            }
        }

        Assert.True(hits.Count == 0, "Hard-coded XAML text:\n" + string.Join('\n', hits));
    }

    [Fact]
    public void Every_key_the_operator_can_see_exists_and_is_translated_in_french_and_kiswahili()
    {
        var root = Root();
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in OperatorXaml)
        {
            foreach (Match match in XamlKey.Matches(File.ReadAllText(Path.Combine(root, file))))
            {
                keys.Add(match.Groups["key"].Value);
            }
        }

        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, @"src\MessageFlow.App"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (Match match in CodeKey.Matches(File.ReadAllText(file)))
            {
                keys.Add(match.Groups["key"].Value);
            }
        }

        var problems = new List<string>();
        foreach (var key in keys)
        {
            if (!UiStringsEnglish.Values.TryGetValue(key, out var english))
            {
                problems.Add($"{key}: missing in English");
                continue;
            }

            foreach (var (language, table) in new[] { ("French", UiStringsFrench.Values), ("Kiswahili", UiStringsSwahili.Values) })
            {
                if (!table.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
                {
                    problems.Add($"{key}: missing in {language}");
                }
                else if (value == english && HasWords(english) && !SameInEveryLanguage.Contains(english))
                {
                    problems.Add($"{key}: {language} is still the English text \"{english}\"");
                }
            }
        }

        Assert.True(keys.Count > 300, $"only {keys.Count} keys found; the scan is broken");
        Assert.True(problems.Count == 0, $"{problems.Count} untranslated keys:\n" + string.Join('\n', problems));
    }

    /// <summary>
    /// 1.0.12 night check: the paragraph and song cards said "Paragraph 12", "Page 3",
    /// "Author: …", "Source: …" and "Section 2" in English whatever the menu language, because
    /// the words were in a StringFormat or an interpolated string instead of the tables.
    /// </summary>
    [Fact]
    public void Cards_never_write_english_words_around_numbers_or_names()
    {
        var formatWithWords = new Regex(@"StringFormat=['""]?(?<format>[^,}'""]*[A-Za-z]{2}[^,}'""]*)", RegexOptions.Compiled);
        var problems = new List<string>();
        foreach (var file in OperatorXaml)
        {
            var text = File.ReadAllText(Path.Combine(Root(), file));
            problems.AddRange(formatWithWords.Matches(text).Select(match => $"{file}: StringFormat={match.Groups["format"].Value}"));
        }

        var labelInCode = new Regex(@"\$""(Author|Source|Page|Paragraph|Section)\b", RegexOptions.Compiled);
        foreach (var file in new[] { @"src\MessageFlow.App\ViewModels\ParagraphResultViewModel.cs", @"src\MessageFlow.App\ViewModels\SongSectionViewModel.cs" })
        {
            var text = File.ReadAllText(Path.Combine(Root(), file));
            problems.AddRange(labelInCode.Matches(text).Select(match => $"{file}: {match.Value}"));
        }

        Assert.True(problems.Count == 0, string.Join('\n', problems));
        foreach (var key in new[] { "Card_Author", "Card_Source", "Card_Page", "Card_Section", "Sermon_ParagraphLabel" })
        {
            Assert.Contains("{0}", UiStringsFrench.Values[key]);
            Assert.Contains("{0}", UiStringsSwahili.Values[key]);
        }

        Assert.Equal("Auteur : {0}", UiStringsFrench.Values["Card_Author"]);
        Assert.Equal("Mwandishi: {0}", UiStringsSwahili.Values["Card_Author"]);
        Assert.Equal("Ukurasa {0}", UiStringsSwahili.Values["Card_Page"]);
    }

    [Fact]
    public void Second_table_has_the_same_keys_and_placeholders_in_every_language()
    {
        static string Placeholders(string value) =>
            string.Join(',', Regex.Matches(value, @"\{\d+").Select(match => match.Value).Distinct().Order());

        Assert.Equal(UiStrings1012b.English.Keys.Order(), UiStrings1012b.French.Keys.Order());
        Assert.Equal(UiStrings1012b.English.Keys.Order(), UiStrings1012b.Swahili.Keys.Order());
        foreach (var (key, value) in UiStrings1012b.English)
        {
            Assert.Equal(Placeholders(value), Placeholders(UiStrings1012b.French[key]));
            Assert.Equal(Placeholders(value), Placeholders(UiStrings1012b.Swahili[key]));
            Assert.Equal(value, UiStringsEnglish.Values[key]);
            Assert.Equal(UiStrings1012b.French[key], UiStringsFrench.Values[key]);
            Assert.Equal(UiStrings1012b.Swahili[key], UiStringsSwahili.Values[key]);
        }
    }
}
