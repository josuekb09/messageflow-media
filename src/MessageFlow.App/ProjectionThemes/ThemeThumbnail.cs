using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MessageFlow.App.ProjectionThemes;

/// <summary>A theme in the gallery: null <see cref="Theme"/> is the plain black default.</summary>
public sealed record ThemeChoice(string? Id, string Name, ProjectionTheme? Theme)
{
    public override string ToString() => Name;
}

/// <summary>A small live picture of a theme: its background, drawing and "Aa" in its text colour and font.</summary>
public sealed class ThemeThumbnail : Grid
{
    public static readonly DependencyProperty ThemeProperty = DependencyProperty.Register(
        nameof(Theme), typeof(ProjectionTheme), typeof(ThemeThumbnail),
        new PropertyMetadata(null, (d, _) => ((ThemeThumbnail)d).Redraw()));

    private readonly ThemeBackdrop backdrop = new();
    private readonly TextBlock sample = new()
    {
        Text = "Aa",
        FontWeight = FontWeights.SemiBold,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    public ThemeThumbnail()
    {
        ClipToBounds = true;
        Children.Add(backdrop);
        Children.Add(sample);
        SizeChanged += (_, _) => Redraw();
        Redraw();
    }

    public ProjectionTheme? Theme
    {
        get => (ProjectionTheme?)GetValue(ThemeProperty);
        set => SetValue(ThemeProperty, value);
    }

    private void Redraw()
    {
        var look = ThemeLook.Resolve(Theme);
        backdrop.Apply(look);
        sample.Foreground = look.TextBrush;
        sample.FontFamily = look.FontFamily;
        sample.FontSize = Math.Max(10, ActualHeight * 0.32);
        if (ActualWidth > 0 && ActualHeight > 0)
        {
            // The "Aa" sits in the middle; drawings stay out of it, as on the projector.
            backdrop.TextArea = new Rect(ActualWidth * 0.3, ActualHeight * 0.25, ActualWidth * 0.4, ActualHeight * 0.5);
        }
    }
}
