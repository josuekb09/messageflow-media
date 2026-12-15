using System.IO;
using MessageFlow.App.Services;

namespace MessageFlow.Tests;

/// <summary>1.0.13 phase 5: one language selector in Settings, administration behind a PIN.</summary>
[Collection("Admin PIN file")]
public sealed class SimplifyTests : IDisposable
{
    private readonly string originalPath = AdminPin.SettingsPath;
    private readonly string folder = Path.Combine(Path.GetTempPath(), "MessageFlowTests", "pin-" + Guid.NewGuid().ToString("N"));

    public SimplifyTests()
    {
        AdminPin.SettingsPath = Path.Combine(folder, "admin-pin.txt");
    }

    public void Dispose()
    {
        AdminPin.SettingsPath = originalPath;
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void No_pin_at_first_launch_then_only_the_chosen_pin_opens()
    {
        Assert.False(AdminPin.IsSet);
        Assert.False(AdminPin.Verify("1234"));

        Assert.True(AdminPin.Set("2580"));
        Assert.True(AdminPin.IsSet);
        Assert.True(AdminPin.Verify("2580"));
        Assert.False(AdminPin.Verify("2581"));
        Assert.False(AdminPin.Verify(""));
        Assert.False(AdminPin.Verify(null));

        // The file keeps a salted hash, never the PIN.
        Assert.DoesNotContain("2580", File.ReadAllText(AdminPin.SettingsPath), StringComparison.Ordinal);
    }

    [Fact]
    public void The_pin_can_be_changed_and_the_old_one_no_longer_opens()
    {
        Assert.True(AdminPin.Set("1111"));
        Assert.True(AdminPin.Set("90210"));
        Assert.False(AdminPin.Verify("1111"));
        Assert.True(AdminPin.Verify("90210"));
    }

    [Theory]
    [InlineData("123", false)]
    [InlineData("1234", true)]
    [InlineData("12345678", true)]
    [InlineData("123456789", false)]
    [InlineData("12a4", false)]
    [InlineData("١٢٣٤", false)] // non-ASCII digits
    [InlineData(null, false)]
    public void A_pin_is_four_to_eight_digits(string? pin, bool valid)
    {
        Assert.Equal(valid, AdminPin.IsValidFormat(pin));
        if (!valid && pin is not null)
        {
            Assert.False(AdminPin.Set(pin));
        }
    }

    [Fact]
    public void The_pin_gate_answers_without_a_window_in_tests()
    {
        var asked = new List<bool>();
        MessageFlow.App.AdminPinWindow.Answer = choosing => { asked.Add(choosing); return false; };
        try
        {
            Sta.Run(() =>
            {
                Assert.False(MessageFlow.App.AdminPinWindow.Unlock(null!));
                AdminPin.Set("4321");
                Assert.False(MessageFlow.App.AdminPinWindow.Unlock(null!));
            });
        }
        finally
        {
            MessageFlow.App.AdminPinWindow.Answer = null;
        }

        // First time: choose a PIN; afterwards: enter it.
        Assert.Equal([true, false], asked);
    }

    [Fact]
    public void A_damaged_pin_file_counts_as_no_pin()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(AdminPin.SettingsPath, "not a pin");
        Assert.False(AdminPin.IsSet);
        Assert.False(AdminPin.Verify("not a pin"));
    }

    [Fact]
    public void The_operator_window_has_no_language_selector_and_settings_has_exactly_one()
    {
        var root = NoHardCodedStringsTests.Root();
        var main = File.ReadAllText(Path.Combine(root, @"src\MessageFlow.App\MainWindow.xaml"));
        Assert.DoesNotContain("UiLanguageBox", main, StringComparison.Ordinal);
        Assert.DoesNotContain("ContentLanguageBox", main, StringComparison.Ordinal);
        Assert.DoesNotContain("SelectedUiLanguage", main, StringComparison.Ordinal);
        Assert.DoesNotContain("SelectedContentLanguage", main, StringComparison.Ordinal);
        Assert.DoesNotContain("Admin_Click", main, StringComparison.Ordinal);

        var settings = File.ReadAllText(Path.Combine(root, @"src\MessageFlow.App\SettingsWindow.xaml"));
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(settings, "AvailableUiLanguages"));
        Assert.Contains("SelectedLanguage", settings, StringComparison.Ordinal);

        // Library import and its kin are only in the administration window.
        foreach (var command in new[] { "ImportSourceCommand", "ImportBibleCommand", "ManageSourcesCommand", "AddNewSourceCommand", "RestoreDatabaseCommand", "CleanupTestDataCommand" })
        {
            Assert.DoesNotContain(command, main, StringComparison.Ordinal);
            Assert.DoesNotContain(command, settings, StringComparison.Ordinal);
        }
    }
}
