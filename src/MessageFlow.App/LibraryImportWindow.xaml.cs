using MessageFlow.App.Localization;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using MessageFlow.App.ViewModels;
using MessageFlow.Data;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace MessageFlow.App;

public partial class LibraryImportWindow : Window
{
    private readonly IServiceScopeFactory scopeFactory;
    private readonly MainViewModel mainViewModel;

    public LibraryImportWindow(IServiceScopeFactory scopeFactory, MainViewModel mainViewModel)
    {
        this.scopeFactory = scopeFactory;
        this.mainViewModel = mainViewModel;
        InitializeComponent();
        DataContext = this;
        WindowPlacement.ConfigureDialog(this, 960, 680, 800, 560, canResize: true);
    }

    public ObservableCollection<LibraryImportCandidate> Candidates { get; } = [];

    private string SelectedContentType =>
        ContentTypeBox.SelectedIndex == 1 ? LocalLibraryImportService.SongType : LocalLibraryImportService.SermonType;

    private async void BrowseFiles_Click(object sender, RoutedEventArgs e)
    {
        var isSermon = SelectedContentType == LocalLibraryImportService.SermonType;
        var dialog = new OpenFileDialog
        {
            Title = Loc.T(isSermon ? "LibraryImport_ChoosePdfs" : "LibraryImport_ChooseSongs"),
            Multiselect = true,
            CheckFileExists = true,
            Filter = isSermon
                ? $"{Loc.T("LibraryImport_FilterPdf")} (*.pdf)|*.pdf"
                : $"{Loc.T("LibraryImport_FilterSongs")} (*.ppt;*.pptx;*.txt;*.pdf)|*.ppt;*.pptx;*.txt;*.pdf|{Loc.T("LibraryImport_FilterAll")} (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) == true)
        {
            await ScanFilesAsync(dialog.FileNames);
        }
    }

    private async void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = Loc.T("LibraryImport_FolderDialog"),
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        var extensions = SelectedContentType == LocalLibraryImportService.SermonType
            ? new HashSet<string>([".pdf"], StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>([".ppt", ".pptx", ".txt", ".pdf"], StringComparer.OrdinalIgnoreCase);
        var files = Directory.EnumerateFiles(dialog.SelectedPath, "*", SearchOption.TopDirectoryOnly)
            .Where(path => extensions.Contains(Path.GetExtension(path)))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        await ScanFilesAsync(files);
    }

    private async Task ScanFilesAsync(IEnumerable<string> files)
    {
        var paths = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Candidates.Clear();
        ImportButton.IsEnabled = false;
        StatusTextBlock.Text = Loc.F("LibraryImport_Scanning", paths.Count);

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var service = new LocalLibraryImportService(dbContext);
            foreach (var path in paths)
            {
                Candidates.Add(await service.ScanAsync(path, SelectedContentType));
            }

            var ready = Candidates.Count(candidate => candidate.CanImport);
            var selected = Candidates.Count(candidate => candidate.IsSelected);
            StatusTextBlock.Text = Loc.F("LibraryImport_ScanDone", ready, selected);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Loc.T("LibraryImport_Title"), MessageBoxButton.OK, MessageBoxImage.Error);
            StatusTextBlock.Text = Loc.F("LibraryImport_ScanFailed", ex.Message);
        }
        finally
        {
            ImportButton.IsEnabled = true;
        }
    }

    private async void ImportSelected_Click(object sender, RoutedEventArgs e)
    {
        CandidatesGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        CandidatesGrid.CommitEdit(DataGridEditingUnit.Row, true);
        var selected = Candidates.Where(candidate => candidate.IsSelected && candidate.CanImport).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, Loc.T("LibraryImport_SelectOne"), Loc.T("LibraryImport_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (selected.Any(candidate => string.IsNullOrWhiteSpace(candidate.Title)))
        {
            MessageBox.Show(this, Loc.T("LibraryImport_NeedsTitle"), Loc.T("LibraryImport_Title"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        ImportButton.IsEnabled = false;
        StatusTextBlock.Text = Loc.F("LibraryImport_Importing", selected.Count);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<MessageFlowDbContext>();
            var service = new LocalLibraryImportService(dbContext);
            var imported = await service.ImportAsync(selected);
            await mainViewModel.RefreshLibrariesAfterImportAsync();
            StatusTextBlock.Text = Loc.F("LibraryImport_Done", imported);
            MessageBox.Show(this, Loc.F("LibraryImport_Done", imported), Loc.T("LibraryImport_Title"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Loc.F("LibraryImport_Failed", ex.Message), Loc.T("LibraryImport_Title"), MessageBoxButton.OK, MessageBoxImage.Error);
            StatusTextBlock.Text = Loc.F("LibraryImport_Failed", ex.Message);
        }
        finally
        {
            ImportButton.IsEnabled = true;
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
