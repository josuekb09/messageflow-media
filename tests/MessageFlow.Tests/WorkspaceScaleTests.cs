using MessageFlow.App;

namespace MessageFlow.Tests;

/// <summary>1.0.14: every button of the main window stays on the screen, however small or enlarged it is.</summary>
public class WorkspaceScaleTests
{
    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    public void The_workspace_fits_every_supported_screen_and_scaling(double width, double height)
    {
        foreach (var dpi in new[] { 1.0, 1.25, 1.5 })
        {
            // Title bar (31) and taskbar (48) taken off, as for a maximized window.
            var (roomWidth, roomHeight) = (width / dpi, (height / dpi) - 79);
            var scale = MainWindow.WorkspaceScale(roomWidth, roomHeight);

            Assert.True(MainWindow.WorkspaceWidth * scale <= roomWidth + 0.01);
            Assert.True(MainWindow.WorkspaceHeight * scale <= roomHeight + 0.01);
            // Never smaller, in real pixels, than two thirds of the normal size.
            Assert.True(scale * dpi >= 0.99, $"{width}x{height} at {dpi:P0}: {scale * dpi:0.00}");
        }

        Assert.Equal(1, MainWindow.WorkspaceScale(1920, 1000));
    }

    [Theory]
    [InlineData(-120, 60, 1770, 1080, 0, 0, 1366, 720)] // 1180x720 restored on 1366x768 at 150 %
    [InlineData(100, 50, 800, 600, 100, 50, 800, 600)] // already inside: not touched
    [InlineData(900, 300, 800, 600, 566, 120, 800, 600)] // hanging out on the right and at the bottom
    public void A_restored_window_stays_whole_on_its_screen(int x, int y, int w, int h, int ex, int ey, int ew, int eh)
    {
        var area = new System.Drawing.Rectangle(0, 0, 1366, 720);

        Assert.Equal(
            new System.Drawing.Rectangle(ex, ey, ew, eh),
            MainWindow.FitInside(new System.Drawing.Rectangle(x, y, w, h), area));
    }
}
