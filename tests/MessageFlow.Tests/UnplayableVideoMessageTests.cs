using MessageFlow.Core.Localization;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.12: when Windows cannot play a video (HEVC without the codec, MKV, WebM...), the operator is
/// told which format always works and what to do, in English, French and Kiswahili.
/// </summary>
public sealed class UnplayableVideoMessageTests
{
    public static TheoryData<string> Messages() => new()
    {
        UiStrings1012.English["FreePage_VideoFailed"],
        UiStrings1012.French["FreePage_VideoFailed"],
        UiStrings1012.Swahili["FreePage_VideoFailed"],
    };

    [Theory]
    [MemberData(nameof(Messages))]
    public void The_message_names_the_formats_and_the_fix(string message)
    {
        Assert.Contains("MP4 (H.264)", message);
        Assert.Contains("HEVC", message);
        Assert.Contains("Microsoft Store", message);
        Assert.Contains("MKV", message);
        Assert.Contains("WebM", message);
    }
}
