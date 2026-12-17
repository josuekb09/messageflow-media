using System.IO;
using System.Windows.Media.Imaging;

namespace MessageFlow.Tests;

/// <summary>1.0.13: one logo everywhere (title bar, taskbar, exe, header, splash, installer).</summary>
public sealed class LogoTests
{
    private static string Full(string path) => Path.Combine(NoHardCodedStringsTests.Root(), path);

    [Fact]
    public void The_icon_holds_every_size_windows_asks_for()
    {
        using var file = File.OpenRead(Full(@"assets\logo\MessageFlow.ico"));
        var sizes = new IconBitmapDecoder(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.Select(frame => frame.PixelWidth).Order();
        Assert.Equal([16, 20, 24, 32, 40, 48, 64, 128, 256], sizes);
    }

    [Fact]
    public void Every_place_uses_the_one_logo()
    {
        const string shape = "M34,86 V42 L60,70 L86,42 V86";
        Assert.Contains(shape.Replace(',', ' '), File.ReadAllText(Full(@"assets\logo\messageflow.svg")), StringComparison.Ordinal);
        Assert.Contains(shape, File.ReadAllText(Full(@"src\MessageFlow.App\App.xaml")), StringComparison.Ordinal);
        Assert.Contains(@"assets\logo\MessageFlow.ico", File.ReadAllText(Full(@"src\MessageFlow.App\MessageFlow.App.csproj")), StringComparison.Ordinal);
        Assert.Contains(@"assets\logo\MessageFlow.ico", File.ReadAllText(Full("messageflow.iss")), StringComparison.Ordinal);
        foreach (var window in new[] { "MainWindow.xaml", "SplashWindow.xaml" })
        {
            var xaml = File.ReadAllText(Full(Path.Combine("src", "MessageFlow.App", window)));
            Assert.Contains("{StaticResource MessageFlowLogo}", xaml, StringComparison.Ordinal);
            Assert.Contains("/Assets/MessageFlow.ico", xaml, StringComparison.Ordinal);
            Assert.DoesNotContain("Assets/Brand", xaml, StringComparison.Ordinal);
        }
    }
}
