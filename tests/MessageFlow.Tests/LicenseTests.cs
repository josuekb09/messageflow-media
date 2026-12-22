using System.IO;
using System.Text.RegularExpressions;
using MessageFlow.App;
using Xunit;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.14: the license and notices are in the program, in both installers and on the license page
/// of the setup wizard, word for word as in the repository.
/// </summary>
public sealed class LicenseTests
{
    private static string Repo(string relative) =>
        File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), relative));

    [Theory]
    [InlineData("MessageFlow.LICENSE", "LICENSE")]
    [InlineData("MessageFlow.NOTICE.md", "NOTICE.md")]
    [InlineData("MessageFlow.ThirdPartyLicenses.txt", "third-party-licenses/README.txt")]
    public void The_program_carries_each_document_word_for_word(string resource, string file)
    {
        Assert.Equal(Repo(file).Trim().ReplaceLineEndings(), LicenseWindow.Read(resource).ReplaceLineEndings());
    }

    [Fact]
    public void The_license_keeps_its_holder_and_its_free_church_terms()
    {
        var license = Repo("LICENSE");
        Assert.Contains("Copyright (c) 2026 Josué Kabuya. All rights reserved.", license);
        Assert.Contains("free church use", license);
        Assert.Contains("Nothing here limits the rights those licenses give you", license);
        Assert.Contains("NOTICE.md", license);
    }

    [Fact]
    public void Every_shipped_component_is_named_with_its_license_and_source()
    {
        var notice = Repo("NOTICE.md");
        var thirdParty = Repo("third-party-licenses/README.txt");
        foreach (var name in new[] { "LibVLC", "LibVLCSharp", "FFmpeg", "SQLitePCLRaw", "PdfPig", "Microsoft.EntityFrameworkCore" })
        {
            Assert.Contains(name, notice);
            Assert.Contains(name, thirdParty);
        }

        Assert.Contains("GNU LESSER GENERAL PUBLIC LICENSE", Repo("third-party-licenses/LGPL-2.1.txt"));
        Assert.Contains("Version 2.1, February 1999", Repo("third-party-licenses/LGPL-2.1.txt"));
        Assert.Contains("https://www.videolan.org/vlc/download-sources.html", thirdParty);
    }

    [Fact]
    public void The_shown_version_is_the_installer_version()
    {
        var script = Repo("messageflow.iss");
        var installer = Regex.Match(script, "#define MyAppVersion \"([0-9.]+)\"").Groups[1].Value;
        Assert.Equal(installer, LicenseWindow.AppVersion());
    }

    [Fact]
    public void Setup_shows_the_license_and_names_the_holder()
    {
        var path = Path.Combine(NoHardCodedStringsTests.Root(), "messageflow.iss");
        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes is [0xEF, 0xBB, 0xBF, ..], "messageflow.iss must be UTF-8 with BOM so that Josué is spelled right.");
        var script = File.ReadAllText(path);
        Assert.Contains("LicenseFile={#LicenseFile}", script);
        Assert.Contains("AppCopyright=Copyright (c) 2026 Josué Kabuya.", script);
        Assert.DoesNotContain("project author", script);

        // The older release-folder script says the same.
        var older = File.ReadAllText(Path.Combine(NoHardCodedStringsTests.Root(), "tools", "Installer", "MessageFlowMedia.iss"));
        Assert.Contains(@"LicenseFile={#ReleaseDir}\LICENSE.txt", older);
        Assert.Contains("Josué Kabuya", older);
        Assert.DoesNotContain("project author", older);
    }

    [Fact]
    public void Both_installers_copy_the_license_files_and_refuse_to_build_without_them()
    {
        // TEST and FINAL come from the same script; only /DBeta differs.
        var build = Repo("tools/Installer/build-installer.ps1");
        foreach (var required in new[] { "LICENSE.txt", "NOTICE.md", "licenses\\LGPL-2.1.txt", "licenses\\README.txt", "licenses\\Apache-2.0.txt", "licenses\\PdfPig-LICENSE.txt", "licenses\\MIT-dotnet.txt", "licenses\\dotnet-THIRD-PARTY-NOTICES.txt", "ffmpeg\\LICENSE.txt", "ffmpeg\\README.txt" })
        {
            Assert.Contains($"\"{required}\"", build);
        }

        Assert.Contains("/DLicenseFile=", build);
        Assert.Contains("The FFmpeg license", build);
        Assert.Contains("Source Code:", build);
    }
}
