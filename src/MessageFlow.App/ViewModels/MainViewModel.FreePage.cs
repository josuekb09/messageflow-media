using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using MessageFlow.App.FreePages;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.Data;
using Microsoft.Win32;

namespace MessageFlow.App.ViewModels;

/// <summary>What the projector shows on top of the content: nothing, a black screen or the church logo.</summary>
public enum ProjectorOverlay
{
    None = 0,
    Black = 1,
    Logo = 2
}

/// <summary>One choice of the free-page text size list.</summary>
public sealed record FreePageSizeOption(double Factor, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// 1.0.12 "Page libre": a free page (text, picture or video) prepared on the operator screen and
/// shown on the projector only after Project; saved pages for next Sunday; black and logo screens.
/// </summary>
public sealed partial class MainViewModel
{
    private readonly FreePageStore freePageStore = FreePageStore.Default;
    private Guid freePageId = Guid.NewGuid();
    private string freePageName = string.Empty;
    private FreePageKind freePageKind = FreePageKind.Text;
    private string freePageText = string.Empty;
    private string freePageReference = string.Empty;
    private FreePageSizeOption? selectedFreePageSize;
    private bool freePageIsBold = true;
    private TextAlignment freePageAlignment = TextAlignment.Center;
    private FreePageImageMode freePageImageMode = FreePageImageMode.Fit;
    private string? freePageMediaFileName;
    private bool freePageVideoLoop;
    private double freePageVideoVolume = 0.8;
    private string? freePageThemeId;
    private string freePageMessage = string.Empty;
    private bool freePageMediaFailed;

    /// <summary>The preview has opened the draft's video: only then may it go to the projector.</summary>
    private bool freePageVideoOpened;
    private FreePage? selectedSavedFreePage;
    private FreePage? liveFreePage;
    private ProjectorOverlay projectorOverlay = ProjectorOverlay.None;
    private string? churchLogoPath;
    private bool isFreePageMode;
    private double freePageVideoPositionSeconds;
    private double freePageVideoDurationSeconds;
    private bool isFreePageVideoPlaying;
    private bool suppressVideoSeek;

    public ObservableCollection<FreePage> SavedFreePages { get; } = [];

    public IReadOnlyList<FreePageSizeOption> FreePageSizeOptions { get; } =
    [
        new(1.0, Loc.T("FreePage_SizeAuto")),
        new(0.85, "85 %"),
        new(0.7, "70 %"),
        new(0.55, "55 %")
    ];

    /// <summary>Raised when the draft changes, so the operator preview redraws.</summary>
    public event Action? FreePageDraftChanged;

    /// <summary>A video control: (live player?, operation, value).</summary>
    public event Action<bool, string, double>? FreePageVideoRequested;

    public bool IsFreePageMode
    {
        get => isFreePageMode;
        private set => SetProperty(ref isFreePageMode, value);
    }

    public void SetFreePageMode(bool enabled)
    {
        IsFreePageMode = enabled;
        if (enabled && SavedFreePages.Count == 0)
        {
            LoadSavedFreePages();
        }

        if (enabled && FreePageThemeChoices.Count == 0)
        {
            LoadFreePageThemeChoices();
        }
    }

    // ---- Draft ----

    public string FreePageName
    {
        get => freePageName;
        set
        {
            if (SetProperty(ref freePageName, value ?? string.Empty))
            {
                SaveFreePageCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public FreePageKind FreePageKind
    {
        get => freePageKind;
        set
        {
            if (SetProperty(ref freePageKind, value))
            {
                OnPropertyChanged(nameof(IsFreePageText));
                OnPropertyChanged(nameof(IsFreePageImage));
                OnPropertyChanged(nameof(IsFreePageVideo));
                OnPropertyChanged(nameof(IsFreePageMediaKind));
                RaiseFreePageDraftChanged();
            }
        }
    }

    public bool IsFreePageText
    {
        get => FreePageKind == FreePageKind.Text;
        set
        {
            if (value)
            {
                FreePageKind = FreePageKind.Text;
            }
        }
    }

    public bool IsFreePageImage
    {
        get => FreePageKind == FreePageKind.Image;
        set
        {
            if (value)
            {
                FreePageKind = FreePageKind.Image;
            }
        }
    }

    public bool IsFreePageVideo
    {
        get => FreePageKind == FreePageKind.Video;
        set
        {
            if (value)
            {
                FreePageKind = FreePageKind.Video;
            }
        }
    }

    public bool IsFreePageMediaKind => FreePageKind != FreePageKind.Text;

    /// <summary>The text exactly as typed or pasted.</summary>
    public string FreePageText
    {
        get => freePageText;
        set
        {
            if (SetProperty(ref freePageText, value ?? string.Empty))
            {
                RaiseFreePageDraftChanged();
            }
        }
    }

    /// <summary>Optional reference shown above the text, smaller (for example "John 1:5").</summary>
    public string FreePageReference
    {
        get => freePageReference;
        set
        {
            if (SetProperty(ref freePageReference, value ?? string.Empty))
            {
                RaiseFreePageDraftChanged();
            }
        }
    }

    public FreePageSizeOption? SelectedFreePageSize
    {
        get => selectedFreePageSize ?? FreePageSizeOptions[0];
        set
        {
            if (SetProperty(ref selectedFreePageSize, value))
            {
                RaiseFreePageDraftChanged();
            }
        }
    }

    public bool FreePageIsBold
    {
        get => freePageIsBold;
        set
        {
            if (SetProperty(ref freePageIsBold, value))
            {
                RaiseFreePageDraftChanged();
            }
        }
    }

    public bool IsFreePageAlignLeft
    {
        get => freePageAlignment == TextAlignment.Left;
        set => SetFreePageAlignment(value, TextAlignment.Left);
    }

    public bool IsFreePageAlignCenter
    {
        get => freePageAlignment == TextAlignment.Center;
        set => SetFreePageAlignment(value, TextAlignment.Center);
    }

    public bool IsFreePageAlignRight
    {
        get => freePageAlignment == TextAlignment.Right;
        set => SetFreePageAlignment(value, TextAlignment.Right);
    }

    public bool IsFreePageImageFit
    {
        get => freePageImageMode == FreePageImageMode.Fit;
        set
        {
            if (value && freePageImageMode != FreePageImageMode.Fit)
            {
                freePageImageMode = FreePageImageMode.Fit;
                OnPropertyChanged(nameof(IsFreePageImageFit));
                OnPropertyChanged(nameof(IsFreePageImageFill));
                RaiseFreePageDraftChanged();
            }
        }
    }

    public bool IsFreePageImageFill
    {
        get => freePageImageMode == FreePageImageMode.Fill;
        set
        {
            if (value && freePageImageMode != FreePageImageMode.Fill)
            {
                freePageImageMode = FreePageImageMode.Fill;
                OnPropertyChanged(nameof(IsFreePageImageFit));
                OnPropertyChanged(nameof(IsFreePageImageFill));
                RaiseFreePageDraftChanged();
            }
        }
    }

    public bool FreePageVideoLoop
    {
        get => freePageVideoLoop;
        set
        {
            if (SetProperty(ref freePageVideoLoop, value))
            {
                FreePageVideoRequested?.Invoke(IsDraftLiveVideo, "loop", value ? 1 : 0);
            }
        }
    }

    public double FreePageVideoVolume
    {
        get => freePageVideoVolume;
        set
        {
            if (SetProperty(ref freePageVideoVolume, Math.Clamp(value, 0, 1)))
            {
                FreePageVideoRequested?.Invoke(IsDraftLiveVideo, "volume", freePageVideoVolume);
            }
        }
    }

    public string FreePageMediaName =>
        freePageMediaFileName is null ? Loc.T("FreePage_NoMedia") : Path.GetFileName(freePageMediaFileName);

    public bool HasFreePageMedia => freePageMediaFileName is not null;

    /// <summary>Message under the editor: a file that cannot be used, a saved page, and so on.</summary>
    public string FreePageMessage
    {
        get => freePageMessage;
        private set
        {
            if (SetProperty(ref freePageMessage, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(HasFreePageMessage));
            }
        }
    }

    public bool HasFreePageMessage => !string.IsNullOrWhiteSpace(FreePageMessage);

    /// <summary>The draft as a page, exactly as Project would send it.</summary>
    public FreePage DraftFreePage => new()
    {
        Id = freePageId,
        Name = string.IsNullOrWhiteSpace(FreePageName) ? Loc.T("FreePage_DefaultName") : FreePageName.Trim(),
        Kind = FreePageKind,
        Text = FreePageText,
        Reference = FreePageReference,
        SizeFactor = SelectedFreePageSize?.Factor ?? 1.0,
        IsBold = FreePageIsBold,
        Alignment = freePageAlignment,
        MediaFileName = FreePageKind == FreePageKind.Text ? null : freePageMediaFileName,
        ImageMode = freePageImageMode,
        VideoLoop = FreePageVideoLoop,
        VideoVolume = FreePageVideoVolume,
        ThemeId = freePageThemeId
    };

    public bool CanProjectFreePage =>
        FreePage.CanProject(FreePageKind, FreePageText, freePageMediaFileName, freePageMediaFailed, freePageVideoOpened, IsDraftLiveVideo);

    /// <summary>The preview shows the draft as soon as it has something to show (a video is opened there first).</summary>
    public bool CanPreviewFreePage =>
        FreePage.CanProject(FreePageKind, FreePageText, freePageMediaFileName, freePageMediaFailed, videoOpened: true, alreadyLive: false);

    /// <summary>The preview opened the video (or reports its length): it can be projected.</summary>
    public void ReportFreePageVideoOpened()
    {
        if (freePageVideoOpened || freePageMediaFailed)
        {
            return;
        }

        freePageVideoOpened = true;
        OnPropertyChanged(nameof(CanProjectFreePage));
        ProjectFreePageCommand.RaiseCanExecuteChanged();
        SaveFreePageCommand.RaiseCanExecuteChanged();
        RaiseVideoReadiness();
        _ = AssessDraftVideoAsync();
    }

    private void SetFreePageAlignment(bool isChecked, TextAlignment alignment)
    {
        if (!isChecked || freePageAlignment == alignment)
        {
            return;
        }

        freePageAlignment = alignment;
        OnPropertyChanged(nameof(IsFreePageAlignLeft));
        OnPropertyChanged(nameof(IsFreePageAlignCenter));
        OnPropertyChanged(nameof(IsFreePageAlignRight));
        RaiseFreePageDraftChanged();
    }

    private void RaiseFreePageDraftChanged()
    {
        OnPropertyChanged(nameof(CanProjectFreePage));
        OnPropertyChanged(nameof(IsDraftLive));
        OnPropertyChanged(nameof(IsPreviewVideoOnProjector));
        ProjectFreePageCommand.RaiseCanExecuteChanged();
        SaveFreePageCommand.RaiseCanExecuteChanged();
        RaiseVideoReadiness();
        FreePageDraftChanged?.Invoke();
    }

    // ---- Saved pages ----

    public FreePage? SelectedSavedFreePage
    {
        get => selectedSavedFreePage;
        set
        {
            if (SetProperty(ref selectedSavedFreePage, value) && value is not null)
            {
                LoadFreePageIntoEditor(value);
            }

            DeleteFreePageCommand.RaiseCanExecuteChanged();
        }
    }

    public void ReopenSelectedFreePage()
    {
        if (selectedSavedFreePage is not null)
        {
            LoadFreePageIntoEditor(selectedSavedFreePage);
        }
    }

    public bool HasSavedFreePages => SavedFreePages.Count > 0;

    private void LoadSavedFreePages()
    {
        SavedFreePages.Clear();
        foreach (var page in freePageStore.Load())
        {
            SavedFreePages.Add(page);
        }

        OnPropertyChanged(nameof(HasSavedFreePages));
        LoadChurchLogo();
    }

    private void LoadFreePageIntoEditor(FreePage page)
    {
        videoImport++;
        freePageId = page.Id;
        FreePageName = page.Name;
        freePageMediaFileName = page.MediaFileName;
        freePageMediaFailed = false;
        freePageVideoOpened = false;
        freePageImageMode = page.ImageMode;
        freePageAlignment = page.Alignment;
        freePageThemeId = page.ThemeId;
        freePageText = page.Text;
        freePageReference = page.Reference;
        freePageIsBold = page.IsBold;
        freePageVideoLoop = page.VideoLoop;
        freePageVideoVolume = page.VideoVolume;
        selectedFreePageSize = FreePageSizeOptions.OrderBy(option => Math.Abs(option.Factor - page.SizeFactor)).First();
        freePageKind = page.Kind;
        FreePageMessage = page.HasMedia && !File.Exists(freePageStore.MediaPath(page))
            ? Loc.T("FreePage_MediaMissing")
            : string.Empty;
        RaiseAllFreePageProperties();
    }

    private void RaiseAllFreePageProperties()
    {
        foreach (var name in new[]
                 {
                     nameof(FreePageName), nameof(FreePageKind), nameof(IsFreePageText), nameof(IsFreePageImage),
                     nameof(IsFreePageVideo), nameof(IsFreePageMediaKind), nameof(FreePageText), nameof(FreePageReference), nameof(SelectedFreePageSize),
                     nameof(FreePageIsBold), nameof(IsFreePageAlignLeft), nameof(IsFreePageAlignCenter), nameof(IsFreePageAlignRight),
                     nameof(IsFreePageImageFit), nameof(IsFreePageImageFill), nameof(FreePageVideoLoop), nameof(FreePageVideoVolume),
                     nameof(FreePageMediaName), nameof(HasFreePageMedia), nameof(FreePageThemeId)
                 })
        {
            OnPropertyChanged(name);
        }

        SyncSelectedFreePageTheme();
        RaiseFreePageDraftChanged();
    }

    public RelayCommand NewFreePageCommand => newFreePageCommand ??= new RelayCommand(NewFreePage);

    public RelayCommand SaveFreePageCommand => saveFreePageCommand ??= new RelayCommand(SaveFreePage, () => CanProjectFreePage);

    public RelayCommand DeleteFreePageCommand => deleteFreePageCommand ??= new RelayCommand(DeleteFreePage, () => SelectedSavedFreePage is not null);

    public RelayCommand ProjectFreePageCommand => projectFreePageCommand ??= new RelayCommand(ProjectFreePage, () => CanProjectFreePage);

    public RelayCommand PasteFreePageImageCommand => pasteFreePageImageCommand ??= new RelayCommand(() => PasteFreePageFromClipboard());

    public RelayCommand ChooseFreePageMediaCommand => chooseFreePageMediaCommand ??= new RelayCommand(ChooseFreePageMedia);

    private RelayCommand? newFreePageCommand;
    private RelayCommand? saveFreePageCommand;
    private RelayCommand? deleteFreePageCommand;
    private RelayCommand? projectFreePageCommand;
    private RelayCommand? pasteFreePageImageCommand;
    private RelayCommand? chooseFreePageMediaCommand;

    private void NewFreePage()
    {
        selectedSavedFreePage = null;
        OnPropertyChanged(nameof(SelectedSavedFreePage));
        LoadFreePageIntoEditor(new FreePage { Kind = FreeKindForNew(), ThemeId = freePageThemeId });
        FreePageMessage = string.Empty;
    }

    private FreePageKind FreeKindForNew() => FreePageKind;

    private void SaveFreePage()
    {
        try
        {
            var page = DraftFreePage with { SavedAt = DateTimeOffset.Now };
            var existing = SavedFreePages.FirstOrDefault(saved => saved.Id == page.Id);
            if (existing is not null)
            {
                SavedFreePages.Remove(existing);
            }

            SavedFreePages.Insert(0, page);
            freePageStore.SaveAll(SavedFreePages);
            FreePageName = page.Name;
            selectedSavedFreePage = page;
            OnPropertyChanged(nameof(SelectedSavedFreePage));
            OnPropertyChanged(nameof(HasSavedFreePages));
            DeleteFreePageCommand.RaiseCanExecuteChanged();
            FreePageMessage = Loc.F("FreePage_Saved", page.Name);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Free page could not be saved.", ex);
            FreePageMessage = Loc.F("FreePage_SaveFailed", ex.Message);
        }
    }

    private void DeleteFreePage()
    {
        var page = SelectedSavedFreePage;
        if (page is null)
        {
            return;
        }

        var answer = MessageBox.Show(
            Loc.F("FreePage_DeleteConfirm", page.Name),
            Loc.T("Nav_FreePage"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            SavedFreePages.Remove(page);
            freePageStore.SaveAll(SavedFreePages);
            freePageStore.DeleteUnusedMedia(SavedFreePages.Select(saved => saved.MediaFileName)
                .Append(freePageMediaFileName)
                .Append(liveFreePage?.MediaFileName));
            selectedSavedFreePage = null;
            OnPropertyChanged(nameof(SelectedSavedFreePage));
            OnPropertyChanged(nameof(HasSavedFreePages));
            DeleteFreePageCommand.RaiseCanExecuteChanged();
            FreePageMessage = Loc.F("FreePage_Deleted", page.Name);
        }
        catch (Exception ex)
        {
            App.LogStartupError("Free page could not be deleted.", ex);
            FreePageMessage = Loc.F("FreePage_SaveFailed", ex.Message);
        }
    }

    // ---- Pictures and videos ----

    /// <summary>Uses dropped files: the first picture or video. Returns false when none can be used.</summary>
    public bool ImportFreePageFiles(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                continue;
            }

            if (FreePageStore.IsImageFile(path))
            {
                return UseFreePageMedia(() => freePageStore.ImportMediaFile(path), FreePageKind.Image);
            }

            if (FreePageStore.IsVideoFile(path))
            {
                if (File.Exists(path) && new FileInfo(path).Length > BackgroundCopyFrom)
                {
                    _ = ImportLargeVideoAsync(path);
                    return true;
                }

                return UseFreePageMedia(() => freePageStore.ImportMediaFile(path), FreePageKind.Video);
            }
        }

        FreePageMessage = Loc.T("FreePage_Unsupported");
        return false;
    }

    /// <summary>Ctrl+V: a picture copied from a browser or a PDF, or copied picture/video files.</summary>
    public bool PasteFreePageFromClipboard()
    {
        try
        {
            if (Clipboard.ContainsFileDropList())
            {
                var files = Clipboard.GetFileDropList().Cast<string>().ToList();
                return ImportFreePageFiles(files);
            }

            var png = TryReadClipboardPng();
            if (png is not null)
            {
                return UseFreePageMedia(() => freePageStore.ImportBitmap(png), FreePageKind.Image);
            }

            if (Clipboard.ContainsImage())
            {
                var bitmap = Clipboard.GetImage();
                if (bitmap is not null)
                {
                    return UseFreePageMedia(() => freePageStore.ImportBitmap(bitmap), FreePageKind.Image);
                }
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Clipboard picture could not be read.", ex);
        }

        FreePageMessage = Loc.T("FreePage_NoClipboardImage");
        return false;
    }

    /// <summary>Browsers put a PNG on the clipboard; it keeps transparency and colours that the plain bitmap loses.</summary>
    private static BitmapSource? TryReadClipboardPng()
    {
        if (!Clipboard.ContainsData("PNG") || Clipboard.GetData("PNG") is not MemoryStream stream)
        {
            return null;
        }

        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames[0];
        frame.Freeze();
        return frame;
    }

    private void ChooseFreePageMedia()
    {
        var images = string.Join(';', FreePageStore.ImageExtensions.Select(ext => "*" + ext));
        var videos = string.Join(';', FreePageStore.VideoExtensions.Select(ext => "*" + ext));
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("FreePage_ChooseFile"),
            Filter = $"{Loc.T("FreePage_FilterMedia")}|{images};{videos}|{Loc.T("FreePage_KindImage")}|{images}|{Loc.T("FreePage_KindVideo")}|{videos}",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() == true)
        {
            ImportFreePageFiles([dialog.FileName]);
        }
    }

    private bool UseFreePageMedia(Func<string> import, FreePageKind kind)
    {
        try
        {
            videoImport++;
            var fileName = import();
            freePageMediaFileName = fileName;
            freePageMediaFailed = false;
            freePageVideoOpened = false;
            FreePageMessage = string.Empty;
            freePageKind = kind;
            OnPropertyChanged(nameof(FreePageKind));
            OnPropertyChanged(nameof(IsFreePageText));
            OnPropertyChanged(nameof(IsFreePageImage));
            OnPropertyChanged(nameof(IsFreePageVideo));
            OnPropertyChanged(nameof(IsFreePageMediaKind));
            OnPropertyChanged(nameof(FreePageMediaName));
            OnPropertyChanged(nameof(HasFreePageMedia));
            if (string.IsNullOrWhiteSpace(FreePageName))
            {
                FreePageName = Loc.T(kind == FreePageKind.Video ? "FreePage_KindVideo" : "FreePage_KindImage");
            }

            RaiseFreePageDraftChanged();
            return true;
        }
        catch (Exception ex)
        {
            App.LogStartupError("Free page media could not be copied.", ex);
            FreePageMessage = Loc.F("FreePage_SaveFailed", ex.Message);
            return false;
        }
    }

    /// <summary>The preview or projector could not play the video: say so, never crash.</summary>
    public void ReportFreePageVideoFailed(string detail, bool live = false)
    {
        freePageMediaFailed = true;
        FreePageMessage = Loc.T("FreePage_VideoFailed");
        App.LogStartupMessage($"Free page video could not be played{(live ? " on the projector" : string.Empty)}: {detail}");
        if (live && liveFreePage is not null)
        {
            // Never leave the congregation in front of an empty screen: the projector goes back
            // to what it showed before the video (a text or picture page, else the library).
            var previous = freePageBeforeVideo;
            freePageBeforeVideo = null;
            if (previous is not null && previous.Kind != FreePageKind.Video)
            {
                LiveFreePage = previous;
            }
            else
            {
                EndFreePageProjectionForLibraryContent();
            }

            StatusText = Loc.T("FreePage_VideoFailedLive");
        }

        OnPropertyChanged(nameof(CanProjectFreePage));
        RaiseVideoReadiness();
        ProjectFreePageCommand.RaiseCanExecuteChanged();
        SaveFreePageCommand.RaiseCanExecuteChanged();
    }

    // ---- Projecting ----

    public FreePage? LiveFreePage
    {
        get => liveFreePage;
        private set
        {
            if (SetProperty(ref liveFreePage, value))
            {
                OnPropertyChanged(nameof(IsFreePageLive));
                OnPropertyChanged(nameof(IsDraftLive));
                OnPropertyChanged(nameof(FreePageLiveText));
                OnPropertyChanged(nameof(IsPreviewVideoOnProjector));
            }
        }
    }

    public bool IsFreePageLive => liveFreePage is not null;

    /// <summary>True when the page in the editor is the one on the projector.</summary>
    public bool IsDraftLive => liveFreePage is not null && liveFreePage.SameContent(DraftFreePage);

    /// <summary>The preview does not decode a second copy of a video that plays on the projector.</summary>
    public bool IsPreviewVideoOnProjector => FreePageKind == FreePageKind.Video && IsDraftLiveVideo;

    private bool IsDraftLiveVideo => FreePage.PlaysSameVideo(liveFreePage, freePageId, freePageMediaFileName);

    public string FreePageLiveText =>
        liveFreePage is null ? Loc.T("FreePage_NotLive") : Loc.F("FreePage_Live", liveFreePage.Name);

    private void ProjectFreePage()
    {
        if (!CanProjectFreePage)
        {
            return;
        }

        var page = DraftFreePage;
        ProjectorOverlayState = ProjectorOverlay.None;
        if (page.Kind == FreePageKind.Video && page.SameContent(liveFreePage))
        {
            // Already on the projector: just play it.
            FreePageVideoRequested?.Invoke(true, "play", 0);
        }
        else if (page.Kind == FreePageKind.Video)
        {
            freePageBeforeVideo = liveFreePage;

            // The projector takes the decoder the preview preloaded and plays it with sound.
            FreePageVideoRequested?.Invoke(false, "close", 0);
            liveVideoAutoPlay = true;
        }

        LiveFreePage = page;
        StatusText = Loc.F("FreePage_Projected", page.Name);
        App.LogStartupMessage($"Free page projected: {page.Kind}, '{page.Name}'.");
        ProjectRequested?.Invoke();
    }

    private bool liveVideoAutoPlay;

    /// <summary>True once after a video page is projected: the projector starts it.</summary>
    public bool TakeLiveVideoAutoPlay()
    {
        var play = liveVideoAutoPlay;
        liveVideoAutoPlay = false;
        return play;
    }

    /// <summary>Any library projection (sermon, verse, song) replaces the free page and any black or logo screen.</summary>
    private void EndFreePageProjectionForLibraryContent()
    {
        if (liveFreePage is not null)
        {
            LiveFreePage = null;
        }

        ProjectorOverlayState = ProjectorOverlay.None;
    }

    // ---- Video controls ----

    public double FreePageVideoPositionSeconds
    {
        get => freePageVideoPositionSeconds;
        set
        {
            if (SetProperty(ref freePageVideoPositionSeconds, value) && !suppressVideoSeek)
            {
                FreePageVideoRequested?.Invoke(IsDraftLiveVideo, "seek", value);
            }

            OnPropertyChanged(nameof(FreePageVideoTimeText));
        }
    }

    public double FreePageVideoDurationSeconds
    {
        get => freePageVideoDurationSeconds;
        private set
        {
            if (SetProperty(ref freePageVideoDurationSeconds, value))
            {
                OnPropertyChanged(nameof(FreePageVideoTimeText));
            }
        }
    }

    public bool IsFreePageVideoPlaying
    {
        get => isFreePageVideoPlaying;
        private set
        {
            if (SetProperty(ref isFreePageVideoPlaying, value))
            {
                OnPropertyChanged(nameof(FreePagePlayPauseText));
            }
        }
    }

    public string FreePagePlayPauseText => Loc.T(IsFreePageVideoPlaying ? "Video_Pause" : "Video_Play");

    public string FreePageVideoTimeText =>
        $"{FormatTime(freePageVideoPositionSeconds)} / {FormatTime(freePageVideoDurationSeconds)}";

    public RelayCommand FreePagePlayPauseCommand => freePagePlayPauseCommand ??= new RelayCommand(
        () => FreePageVideoRequested?.Invoke(IsDraftLiveVideo, IsFreePageVideoPlaying ? "pause" : "play", 0));

    private RelayCommand? freePagePlayPauseCommand;

    /// <summary>The player the controls drive (projector when this video is live, else the silent preview) reports here.</summary>
    public void ReportFreePageVideoState(FreePageVideoState state)
    {
        if (!IsDraftLiveVideo && state.IsOpen && state.Duration > TimeSpan.Zero)
        {
            ReportFreePageVideoOpened();
        }

        suppressVideoSeek = true;
        FreePageVideoDurationSeconds = state.Duration.TotalSeconds;
        FreePageVideoPositionSeconds = state.Position.TotalSeconds;
        IsFreePageVideoPlaying = state.IsPlaying;
        suppressVideoSeek = false;
    }

    /// <summary>True when the controls drive the projector's player.</summary>
    public bool VideoControlsDriveProjector => IsDraftLiveVideo;

    private static string FormatTime(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return time.TotalHours >= 1 ? time.ToString(@"h\:mm\:ss") : time.ToString(@"m\:ss");
    }

    // ---- Black and logo screens (B, L, Esc) ----

    public ProjectorOverlay ProjectorOverlayState
    {
        get => projectorOverlay;
        private set
        {
            if (SetProperty(ref projectorOverlay, value))
            {
                OnPropertyChanged(nameof(IsBlackScreen));
                OnPropertyChanged(nameof(IsLogoScreen));
            }
        }
    }

    public bool IsBlackScreen => projectorOverlay == ProjectorOverlay.Black;

    public bool IsLogoScreen => projectorOverlay == ProjectorOverlay.Logo;

    public string? ChurchLogoPath
    {
        get => churchLogoPath;
        private set
        {
            if (SetProperty(ref churchLogoPath, value))
            {
                OnPropertyChanged(nameof(HasChurchLogo));
                OnPropertyChanged(nameof(ChurchLogoName));
            }
        }
    }

    public bool HasChurchLogo => churchLogoPath is not null && File.Exists(churchLogoPath);

    public string ChurchLogoName => HasChurchLogo ? Path.GetFileName(churchLogoPath!) : Loc.T("Logo_None");

    public RelayCommand BlackScreenCommand => blackScreenCommand ??= new RelayCommand(ToggleBlackScreen);

    public RelayCommand LogoScreenCommand => logoScreenCommand ??= new RelayCommand(ToggleLogoScreen);

    public RelayCommand BackToContentCommand => backToContentCommand ??= new RelayCommand(() => ReturnFromProjectorOverlay());

    public RelayCommand ChooseChurchLogoCommand => chooseChurchLogoCommand ??= new RelayCommand(ChooseChurchLogo);

    public RelayCommand RemoveChurchLogoCommand => removeChurchLogoCommand ??= new RelayCommand(RemoveChurchLogo, () => HasChurchLogo);

    private RelayCommand? blackScreenCommand;
    private RelayCommand? logoScreenCommand;
    private RelayCommand? backToContentCommand;
    private RelayCommand? chooseChurchLogoCommand;
    private RelayCommand? removeChurchLogoCommand;

    /// <summary>B: black screen; B again goes back to what was shown.</summary>
    public void ToggleBlackScreen()
    {
        ProjectorOverlayState = projectorOverlay == ProjectorOverlay.Black ? ProjectorOverlay.None : ProjectorOverlay.Black;
        StatusText = Loc.T(projectorOverlay == ProjectorOverlay.Black ? "Status_BlackScreen" : "Status_BackToContent");
        App.LogStartupMessage($"Projector overlay: {projectorOverlay}.");
        if (projectorOverlay != ProjectorOverlay.None)
        {
            ProjectRequested?.Invoke();
        }
    }

    /// <summary>L: church logo; L again goes back to what was shown.</summary>
    public void ToggleLogoScreen()
    {
        if (churchLogoPath is null)
        {
            LoadChurchLogo();
        }

        ProjectorOverlayState = projectorOverlay == ProjectorOverlay.Logo ? ProjectorOverlay.None : ProjectorOverlay.Logo;
        StatusText = projectorOverlay == ProjectorOverlay.Logo
            ? Loc.T(HasChurchLogo ? "Status_LogoScreen" : "Status_NoLogo")
            : Loc.T("Status_BackToContent");
        App.LogStartupMessage($"Projector overlay: {projectorOverlay} (logo set: {HasChurchLogo}).");
        if (projectorOverlay != ProjectorOverlay.None)
        {
            ProjectRequested?.Invoke();
        }
    }

    /// <summary>Esc: back to the last content. Returns false when no black or logo screen was shown.</summary>
    public bool ReturnFromProjectorOverlay()
    {
        if (projectorOverlay == ProjectorOverlay.None)
        {
            return false;
        }

        ProjectorOverlayState = ProjectorOverlay.None;
        StatusText = Loc.T("Status_BackToContent");
        return true;
    }

    private static string LogoSettingPath => Path.Combine(MessageFlowDatabase.UserSettingsDirectory, "church-logo.txt");

    private static string LogoDirectory => Path.Combine(MessageFlowDatabase.UserContentDirectory, "logo");

    /// <summary>Reads the chosen church logo (a small settings file) once.</summary>
    public void EnsureChurchLogoLoaded()
    {
        if (churchLogoPath is null)
        {
            LoadChurchLogo();
        }
    }

    private void LoadChurchLogo()
    {
        try
        {
            if (File.Exists(LogoSettingPath))
            {
                var name = File.ReadAllText(LogoSettingPath).Trim();
                var path = Path.Combine(LogoDirectory, Path.GetFileName(name));
                ChurchLogoPath = name.Length > 0 && File.Exists(path) ? path : null;
            }
        }
        catch (Exception ex)
        {
            App.LogStartupError("Church logo setting could not be read.", ex);
        }
    }

    private void ChooseChurchLogo()
    {
        var images = string.Join(';', FreePageStore.ImageExtensions.Select(ext => "*" + ext));
        var dialog = new OpenFileDialog
        {
            Title = Loc.T("Logo_Choose"),
            Filter = $"{Loc.T("FreePage_KindImage")}|{images}",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            if (FreePageStage.LoadImage(dialog.FileName) is null)
            {
                StatusText = Loc.T("FreePage_Unsupported");
                return;
            }

            Directory.CreateDirectory(LogoDirectory);
            var name = $"logo-{DateTime.Now:yyyyMMddHHmmss}{Path.GetExtension(dialog.FileName).ToLowerInvariant()}";
            File.Copy(dialog.FileName, Path.Combine(LogoDirectory, name));
            Directory.CreateDirectory(Path.GetDirectoryName(LogoSettingPath)!);
            File.WriteAllText(LogoSettingPath, name);
            ChurchLogoPath = Path.Combine(LogoDirectory, name);
            RemoveChurchLogoCommand.RaiseCanExecuteChanged();
            StatusText = Loc.F("Logo_Chosen", Path.GetFileName(dialog.FileName));
        }
        catch (Exception ex)
        {
            App.LogStartupError("Church logo could not be saved.", ex);
            StatusText = Loc.F("FreePage_SaveFailed", ex.Message);
        }
    }

    private void RemoveChurchLogo()
    {
        try
        {
            if (File.Exists(LogoSettingPath))
            {
                File.Delete(LogoSettingPath);
            }

            ChurchLogoPath = null;
            RemoveChurchLogoCommand.RaiseCanExecuteChanged();
            StatusText = Loc.T("Logo_Removed");
        }
        catch (Exception ex)
        {
            App.LogStartupError("Church logo could not be removed.", ex);
        }
    }

    // ---- Theme of the free page ----

    private ThemeChoice? selectedFreePageTheme;
    private bool themeServiceHooked;

    /// <summary>Plain black first, then every built-in and saved theme.</summary>
    public ObservableCollection<ThemeChoice> FreePageThemeChoices { get; } = [];

    public ThemeChoice? SelectedFreePageTheme
    {
        get => selectedFreePageTheme;
        set
        {
            if (SetProperty(ref selectedFreePageTheme, value) && value is not null)
            {
                FreePageThemeId = value.Id;
            }
        }
    }

    public string? FreePageThemeId
    {
        get => freePageThemeId;
        set
        {
            if (SetProperty(ref freePageThemeId, value))
            {
                SyncSelectedFreePageTheme();
                RaiseFreePageDraftChanged();
            }
        }
    }

    /// <summary>Asks the window to open Backgrounds and themes (with the draft's theme selected).</summary>
    public event Action<string?>? ThemeEditorRequested;

    public RelayCommand ManageThemesCommand => manageThemesCommand ??= new RelayCommand(() => ThemeEditorRequested?.Invoke(FreePageThemeId));

    private RelayCommand? manageThemesCommand;

    public void LoadFreePageThemeChoices()
    {
        if (!themeServiceHooked)
        {
            themeServiceHooked = true;
            ProjectionThemeService.Instance.Changed += LoadFreePageThemeChoices;
        }

        FreePageThemeChoices.Clear();
        FreePageThemeChoices.Add(new ThemeChoice(null, Loc.T("Theme_Default"), null));
        foreach (var theme in ProjectionThemeService.Instance.All)
        {
            FreePageThemeChoices.Add(new ThemeChoice(theme.Id, ProjectionThemeService.DisplayName(theme), theme));
        }

        SyncSelectedFreePageTheme();
    }

    private void SyncSelectedFreePageTheme()
    {
        var match = FreePageThemeChoices.FirstOrDefault(choice => choice.Id == freePageThemeId) ?? FreePageThemeChoices.FirstOrDefault();
        if (!ReferenceEquals(selectedFreePageTheme, match))
        {
            selectedFreePageTheme = match;
            OnPropertyChanged(nameof(SelectedFreePageTheme));
        }
    }
}
