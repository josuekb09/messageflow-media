using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MessageFlow.App;
using MessageFlow.App.Localization;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.Localization;

/// <summary>
/// 1.0.14, "--right-panel FOLDER": the operator's right panel with a search in the open sermon AND a
/// paragraph on several pages, its tallest state, in the real main window (never shown on screen).
/// For each screen and language: how many lines of the selected paragraph can be read, whether every
/// button is whole, and a PNG. The paragraph is made-up text, not a sermon.
/// </summary>
internal static class RightPanelCheck
{
    /// <summary>Lines of the paragraph that must always stay visible (three on the smallest screens).</summary>
    private static double LinesWanted(double panel) => panel < RightPanelLayout.SmallestBelow ? 3 : 4;

    private static readonly (int Width, int Height, double Dpi)[] Screens =
        [(1920, 1080, 1), (1920, 1080, 1.25), (1920, 1080, 1.5), (1366, 768, 1), (1366, 768, 1.25), (1280, 720, 1), (1280, 720, 1.5)];

    private static void Raise(MainViewModel viewModel)
    {
        var raise = typeof(MainViewModel).GetMethod("OnPropertyChanged", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, [typeof(string)])!;
        foreach (var name in new[] { nameof(MainViewModel.HasProjectionPages), nameof(MainViewModel.ProjectionPageIndicatorText), nameof(MainViewModel.PreviousButtonText), nameof(MainViewModel.NextButtonText), nameof(MainViewModel.FavoriteButtonText), nameof(MainViewModel.ProjectedTodayHeaderText) })
        {
            raise.Invoke(viewModel, [name]);
        }
    }

    public static int Run(MainViewModel viewModel, string folder)
    {
        void Set(string field, object? value) =>
            typeof(MainViewModel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(viewModel, value);

        // One window: two on the same view model answer each other's background buttons for ever.
        MainWindow? window = null;
        var failures = 0;
        Directory.CreateDirectory(folder);
        foreach (var language in AppLanguages.All)
        {
            Localizer.Instance.SetLanguage(language);
            var sentence = "These are words made up for a test, and the word light stands here so that it is found. ";
            var paragraphs = Enumerable.Range(1, 3).Select(number => new ParagraphResultViewModel(
                1, number, "A title of the usual length", "47-1221", 1947, number, string.Empty, string.Concat(Enumerable.Repeat(sentence, 14)), string.Empty, 1)).ToList();
            Set("isSermonReadingMode", true);
            Set("focusedSermonId", (int?)1);
            Set("focusedSermon", new SermonResultViewModel(1, "A title of the usual length", "47-1221", 1947, 3));
            Set("focusedSermonParagraphs", paragraphs);
            Set("sermonWithinSearchText", "light");
            viewModel.ParagraphResults.ReplaceAll(paragraphs);
            viewModel.SelectedParagraph = paragraphs[1];
            typeof(MainViewModel).GetMethod("ApplySermonWithinSearchNowAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(viewModel, []);

            foreach (var pages in new[] { 1, 3 })
            {
                Set("isProjectionOpen", true);
                Set("projectionPageCount", 1); // selecting may have reset it
                typeof(MainViewModel).GetProperty(nameof(MainViewModel.ActiveProjectionContent))!.SetValue(viewModel,
                    typeof(MainViewModel).GetMethod("CreateSermonSnapshot", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [viewModel.SelectedParagraph!]));
                Set("projectionPageCount", pages);
                if (viewModel.HasProjectionPages != pages > 1)
                {
                    throw new InvalidOperationException("The page buttons are not in the state to check.");
                }

                window ??= new MainWindow(viewModel) { IsEnabled = true };
                viewModel.SelectedParagraph = viewModel.SelectedParagraph; // same selection, new page count
                Raise(viewModel);
                var host = (FrameworkElement)window.FindName("WorkspaceHost");
                foreach (var (width, height, dpi) in Screens)
                {
                    // Title bar (31) and taskbar (48) taken off, as for a maximized window.
                    var room = new Size(width / dpi, height / dpi - 79);
                    for (var pass = 0; pass < 4; pass++)
                    {
                        host.Measure(room);
                        host.Arrange(new Rect(room));
                        host.UpdateLayout();
                        host.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                    }

                    var panel = (Grid)window.FindName("RightPanelGrid");
                    var preview = (ScrollViewer)window.FindName("RightPanelPreview");
                    var actions = (ScrollViewer)window.FindName("RightPanelActionsScroll");
                    var lines = preview.ViewportHeight / ((TextBlock)window.FindName("RightPanelText")).LineHeight;
                    var bottom = actions.TransformToAncestor(panel).Transform(new Point(0, actions.ActualHeight)).Y;
                    var whole = actions.ScrollableHeight < 0.5 && bottom <= panel.ActualHeight + 0.5;
                    var ok = whole && lines >= LinesWanted(panel.ActualHeight);
                    failures += ok ? 0 : 1;
                    var name = $"{language.Code} {width}x{height} {dpi * 100:0}% {(pages > 1 ? "with pages" : "no pages")}";
                    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name,-36} text {lines:0.0} lines, buttons {(whole ? "whole" : "CUT")}, panel {panel.ActualHeight:0}, top {((FrameworkElement)window.FindName("RightPanelTop")).ActualHeight:0}, actions {((FrameworkElement)window.FindName("RightPanelActions")).ActualHeight:0}");

                    var image = new RenderTargetBitmap((int)width, (int)(room.Height * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
                    image.Render(host);
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(image));
                    using var file = File.Create(Path.Combine(folder, name.Replace(' ', '-').Replace("%", "pc") + ".png"));
                    png.Save(file);
                }
            }
        }

        Console.WriteLine($"RESULT: {(failures == 0 ? "PASS" : $"FAIL ({failures})")}");
        return failures == 0 ? 0 : 1;
    }
}
