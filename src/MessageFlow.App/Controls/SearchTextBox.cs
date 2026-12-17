using System.Windows;
using System.Windows.Controls;

namespace MessageFlow.App.Controls;

/// <summary>A search box: magnifier on the left, grey text while empty, × to clear (style in App.xaml).</summary>
[TemplatePart(Name = "PART_Clear", Type = typeof(Button))]
public sealed class SearchTextBox : TextBox
{
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder), typeof(string), typeof(SearchTextBox), new PropertyMetadata(string.Empty));

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Clear") is Button clear)
        {
            clear.Click += (_, _) =>
            {
                // SetCurrentValue keeps the binding.
                SetCurrentValue(TextProperty, string.Empty);
                Focus();
            };
        }
    }
}
