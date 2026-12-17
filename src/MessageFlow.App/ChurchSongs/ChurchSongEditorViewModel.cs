using System.Collections.ObjectModel;
using System.Globalization;
using MessageFlow.App.Infrastructure;
using MessageFlow.App.Localization;
using MessageFlow.App.ProjectionThemes;
using MessageFlow.App.ViewModels;
using MessageFlow.Core.ChurchSongs;

namespace MessageFlow.App.ChurchSongs;

/// <summary>One slide in the list on the left.</summary>
public sealed class EditorSlide(ChurchSlideKind kind, string text, ChurchSlideStyle style) : ObservableObject
{
    private ChurchSlideKind kind = kind;
    private string text = text;
    private string label = string.Empty;

    public ChurchSlideKind Kind
    {
        get => kind;
        set => SetProperty(ref kind, value);
    }

    public string Text
    {
        get => text;
        set => SetProperty(ref text, value);
    }

    public ChurchSlideStyle Style { get; set; } = style;

    /// <summary>"Verse 2", "Chorus".</summary>
    public string Label
    {
        get => label;
        set => SetProperty(ref label, value);
    }

    public bool HasWords => !string.IsNullOrWhiteSpace(Text);

    public ChurchSlide ToSlide() => new(Kind, Text.Replace("\r\n", "\n", StringComparison.Ordinal)) { Style = Style };

    /// <summary>Read by screen readers.</summary>
    public override string ToString() => $"{Label}: {Text}";
}

/// <summary>1.0.13 F5: writing a church song slide by slide. Nothing is saved before "Save".</summary>
public sealed class ChurchSongEditorViewModel : ObservableObject
{
    private readonly Func<ChurchSong, ChurchSong> save;
    private ChurchSong original;
    private string title;
    private NamedChoice language;
    private string musicalKey;
    private string author;
    private bool repeatChorus;
    private EditorSlide? selected;
    private string message = string.Empty;
    private bool showingSlide;

    public ChurchSongEditorViewModel(ChurchSong song, Func<ChurchSong, ChurchSong> save)
    {
        this.save = save;
        original = song;
        title = song.Title;
        musicalKey = song.MusicalKey;
        author = song.Author;
        repeatChorus = song.RepeatChorus;
        language = Languages.FirstOrDefault(choice => choice.Key == song.Language) ?? Languages[0];

        AddCommand = new RelayCommand(() => Insert(new EditorSlide(ChurchSlideKind.Verse, string.Empty, Selected?.Style ?? ChurchSlideStyle.Default)));
        DuplicateCommand = new RelayCommand(() => Insert(new EditorSlide(Selected!.Kind, Selected.Text, Selected.Style)), () => Selected is not null);
        DeleteSlideCommand = new RelayCommand(DeleteSlide, () => Selected is not null);
        MoveUpCommand = new RelayCommand(() => Move(SelectedIndex, SelectedIndex - 1), () => SelectedIndex > 0);
        MoveDownCommand = new RelayCommand(() => Move(SelectedIndex, SelectedIndex + 1), () => SelectedIndex >= 0 && SelectedIndex < Slides.Count - 1);
        ApplyToAllCommand = new RelayCommand(ApplyToAll, () => Selected is not null && Slides.Count > 1);
        SaveCommand = new RelayCommand(() => Save());

        FillBackgrounds();
        Slides.CollectionChanged += (_, _) => Renumber();
        foreach (var slide in song.Slides.Count == 0 ? [new ChurchSlide(ChurchSlideKind.Verse, string.Empty)] : song.Slides)
        {
            Slides.Add(new EditorSlide(slide.Kind, slide.Text, slide.Style));
        }

        Selected = Slides[0];
    }

    /// <summary>The slide, its look or the title changed: the preview draws it again.</summary>
    public event Action? PreviewChanged;

    public RelayCommand AddCommand { get; }

    public RelayCommand DuplicateCommand { get; }

    public RelayCommand DeleteSlideCommand { get; }

    public RelayCommand MoveUpCommand { get; }

    public RelayCommand MoveDownCommand { get; }

    public RelayCommand ApplyToAllCommand { get; }

    public RelayCommand SaveCommand { get; }

    public IReadOnlyList<NamedChoice> Languages { get; } = [new("en", "English"), new("fr", "Français"), new("sw", "Kiswahili")];

    public IReadOnlyList<NamedChoice> Kinds { get; } =
        Enum.GetValues<ChurchSlideKind>().Select(kind => new NamedChoice(kind.ToString(), CardLabels.SongSlide(kind, 0))).ToList();

    public IReadOnlyList<NamedChoice> Sizes { get; } =
        new[] { 1.3, 1.15, 1, 0.85, 0.7 }.Select(size => new NamedChoice(SizeKey(size), size == 1 ? Loc.T("ChurchSong_SizeAuto") : $"{size * 100:0} %")).ToList();

    public IReadOnlyList<NamedChoice> TextColors { get; } = ThemeEditorViewModel.CreateTextColorChoices();

    public ObservableCollection<ThemeChoice> Backgrounds { get; } = [];

    public ObservableCollection<EditorSlide> Slides { get; } = [];

    public bool IsSaved => original.Id != 0;

    public string WindowTitle => Loc.T(IsSaved ? "ChurchSong_EditTitle" : "ChurchSong_New");

    public string Title
    {
        get => title;
        set
        {
            if (SetProperty(ref title, value))
            {
                PreviewChanged?.Invoke();
            }
        }
    }

    public NamedChoice Language
    {
        get => language;
        set => SetProperty(ref language, value ?? language);
    }

    public string MusicalKey
    {
        get => musicalKey;
        set => SetProperty(ref musicalKey, value);
    }

    public string Author
    {
        get => author;
        set => SetProperty(ref author, value);
    }

    public bool RepeatChorus
    {
        get => repeatChorus;
        set => SetProperty(ref repeatChorus, value);
    }

    public string Message
    {
        get => message;
        set => SetProperty(ref message, value);
    }

    public EditorSlide? Selected
    {
        get => selected;
        set
        {
            if (SetProperty(ref selected, value))
            {
                RaiseSlide();
                RaiseCommands();
            }
        }
    }

    public bool HasSlide => Selected is not null;

    public string SlideText
    {
        get => Selected?.Text ?? string.Empty;
        set
        {
            if (Selected is not null && !showingSlide && Selected.Text != value)
            {
                Selected.Text = value;
                PreviewChanged?.Invoke();
            }
        }
    }

    public NamedChoice? Kind
    {
        get => Selected is null ? null : Kinds[(int)Selected.Kind];
        set
        {
            if (Selected is not null && !showingSlide && value?.Key is { } key)
            {
                Selected.Kind = Enum.Parse<ChurchSlideKind>(key);
                Renumber();
            }
        }
    }

    public NamedChoice? Size
    {
        get => Selected is null ? null : Sizes.FirstOrDefault(choice => choice.Key == SizeKey(Selected.Style.Size)) ?? Sizes[2];
        set
        {
            if (value?.Key is { } key)
            {
                Change(style => style with { Size = double.Parse(key, CultureInfo.InvariantCulture) });
            }
        }
    }

    public bool IsBold
    {
        get => Selected?.Style.Bold == true;
        set => Change(style => style with { Bold = value });
    }

    public bool IsItalic
    {
        get => Selected?.Style.Italic == true;
        set => Change(style => style with { Italic = value });
    }

    public bool IsLeft
    {
        get => Selected?.Style.Align == "left";
        set => Align(value, "left");
    }

    public bool IsCentre
    {
        get => Selected?.Style.Align == "center";
        set => Align(value, "center");
    }

    public bool IsRight
    {
        get => Selected?.Style.Align == "right";
        set => Align(value, "right");
    }

    public NamedChoice? TextColor
    {
        get => TextColors.FirstOrDefault(choice => choice.Key == Selected?.Style.TextColor) ?? TextColors[0];
        set
        {
            if (value is not null)
            {
                Change(style => style with { TextColor = value.Key });
            }
        }
    }

    public ThemeChoice? Background
    {
        get => Backgrounds.FirstOrDefault(choice => choice.Id == Selected?.Style.ThemeId) ?? Backgrounds.FirstOrDefault();
        set
        {
            if (value is not null)
            {
                Change(style => style with { ThemeId = value.Id });
            }
        }
    }

    /// <summary>The song as it is in the window now; slides without words are left out.</summary>
    public ChurchSong Current => original with
    {
        Title = Title.Trim(),
        Language = Language.Key!,
        MusicalKey = MusicalKey.Trim(),
        Author = Author.Trim(),
        RepeatChorus = RepeatChorus,
        Slides = Slides.Where(slide => slide.HasWords).Select(slide => slide.ToSlide()).ToList()
    };

    public bool HasChanges => !Current.SameContent(original);

    /// <summary>Position of the slide on screen in <see cref="Current"/>, or -1 when it has no words.</summary>
    public int CurrentIndex => Selected is { HasWords: true } ? Slides.Where(slide => slide.HasWords).ToList().IndexOf(Selected) : -1;

    private int SelectedIndex => Selected is null ? -1 : Slides.IndexOf(Selected);

    public bool Save()
    {
        var song = Current;
        if (song.Title.Length == 0 || song.Slides.Count == 0)
        {
            Message = Loc.T(song.Title.Length == 0 ? "ChurchSong_NeedsTitle" : "ChurchSong_NeedsWords");
            return false;
        }

        try
        {
            original = save(song);
            Message = Loc.F("ChurchSong_Saved", original.Title);
            OnPropertyChanged(nameof(IsSaved));
            OnPropertyChanged(nameof(WindowTitle));
            return true;
        }
        catch (Exception ex)
        {
            App.LogStartupError("A church song could not be saved.", ex);
            Message = Loc.F("ChurchSong_SaveFailed", ex.Message);
            return false;
        }
    }

    /// <summary>Adds the pasted lyrics after the slides already written; slides without words are replaced.</summary>
    public int AddLyrics(string lyrics)
    {
        var slides = LyricsSplitter.Split(lyrics);
        if (slides.Count == 0)
        {
            return 0;
        }

        var style = Selected?.Style ?? ChurchSlideStyle.Default;
        foreach (var empty in Slides.Where(slide => !slide.HasWords).ToList())
        {
            Slides.Remove(empty);
        }

        var first = Slides.Count;
        foreach (var slide in slides)
        {
            Slides.Add(new EditorSlide(slide.Kind, slide.Text, style));
        }

        Selected = Slides[first];
        Message = Loc.F("ChurchSong_Split", slides.Count);
        return slides.Count;
    }

    public void Move(int from, int to)
    {
        if (from < 0 || from >= Slides.Count || to < 0 || to >= Slides.Count || from == to)
        {
            return;
        }

        var slide = Slides[from];
        Slides.Move(from, to);
        Selected = slide;
        RaiseCommands();
    }

    /// <summary>The themes may have changed in the "Themes…" window.</summary>
    public void ReloadThemes()
    {
        showingSlide = true;
        FillBackgrounds();
        showingSlide = false;
        RaiseSlide();
    }

    private static string SizeKey(double size) => size.ToString(CultureInfo.InvariantCulture);

    private void FillBackgrounds()
    {
        Backgrounds.Clear();
        Backgrounds.Add(new ThemeChoice(null, Loc.T("ChurchSong_SameBackground"), ProjectionThemeService.Instance.LibraryTheme));
        foreach (var theme in ProjectionThemeService.Instance.All)
        {
            Backgrounds.Add(new ThemeChoice(theme.Id, ProjectionThemeService.DisplayName(theme), theme));
        }
    }

    private void Insert(EditorSlide slide)
    {
        Slides.Insert(SelectedIndex + 1, slide);
        Selected = slide;
    }

    private void DeleteSlide()
    {
        var index = SelectedIndex;
        Slides.RemoveAt(index);
        if (Slides.Count == 0)
        {
            Slides.Add(new EditorSlide(ChurchSlideKind.Verse, string.Empty, ChurchSlideStyle.Default));
        }

        Selected = Slides[Math.Min(index, Slides.Count - 1)];
    }

    private void ApplyToAll()
    {
        foreach (var slide in Slides)
        {
            slide.Style = Selected!.Style;
        }

        Message = Loc.T("ChurchSong_AppliedToAll");
    }

    private void Align(bool chosen, string align)
    {
        if (chosen)
        {
            Change(style => style with { Align = align });
        }
    }

    private void Change(Func<ChurchSlideStyle, ChurchSlideStyle> change)
    {
        if (Selected is null || showingSlide)
        {
            return;
        }

        var changed = change(Selected.Style);
        if (changed == Selected.Style)
        {
            return;
        }

        Selected.Style = changed;
        Message = SongSlideLook.IsReadable(changed) ? string.Empty : Loc.T("ChurchSong_HardToRead");
        PreviewChanged?.Invoke();
    }

    private void Renumber()
    {
        int verses = 0, bridges = 0;
        foreach (var slide in Slides)
        {
            slide.Label = CardLabels.SongSlide(slide.Kind, slide.Kind switch
            {
                ChurchSlideKind.Verse => ++verses,
                ChurchSlideKind.Bridge => ++bridges,
                _ => 0
            });
        }

        RaiseCommands();
    }

    private void RaiseSlide()
    {
        // The controls read the slide again; what they write back meanwhile is ignored.
        showingSlide = true;
        foreach (var name in new[]
                 {
                     nameof(HasSlide), nameof(SlideText), nameof(Kind), nameof(Size), nameof(IsBold), nameof(IsItalic),
                     nameof(IsLeft), nameof(IsCentre), nameof(IsRight), nameof(TextColor), nameof(Background)
                 })
        {
            OnPropertyChanged(name);
        }

        showingSlide = false;
        PreviewChanged?.Invoke();
    }

    private void RaiseCommands()
    {
        foreach (var command in new[] { DuplicateCommand, DeleteSlideCommand, MoveUpCommand, MoveDownCommand, ApplyToAllCommand })
        {
            command.RaiseCanExecuteChanged();
        }
    }
}
