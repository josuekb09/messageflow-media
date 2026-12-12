using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using MessageFlow.App;

namespace MessageFlow.Tests;

/// <summary>
/// Field report on 1.0.11 (French-speaking church): "while I navigate, the language changes by
/// itself: English, then Swahili...". The language drop-down kept the keyboard after it was used,
/// and the window left the arrow keys to it. These tests press the operator's keys on real WPF
/// controls, through the same decision the main window uses, and check that only the text moves.
/// </summary>
public sealed class OperatorKeyboardTests
{
    private static readonly string[] Languages = ["English", "Français", "Kiswahili"];

    private static readonly Key[] NavigationKeys = [Key.Right, Key.Left, Key.Down, Key.Up, Key.PageDown, Key.PageUp, Key.Space];

    private sealed class Bench
    {
        public required Window Window { get; init; }
        public required ComboBox Language { get; init; }
        public required ComboBox Size { get; init; }
        public required RadioButton FirstPill { get; init; }
        public required RadioButton SecondPill { get; init; }
        public required TabControl Tabs { get; init; }
        public required CheckBox Light { get; init; }
        public required ListBox Paragraphs { get; init; }
        public required TextBox Search { get; init; }
        public int Moves { get; set; }
    }

    /// <summary>The 1.0.11 rule: arrows were ignored whenever any drop-down had the focus.</summary>
    private static void OldRule(object sender, KeyEventArgs e, Bench bench, DependencyObject focused)
    {
        var ignore = focused is TextBox or PasswordBox or RichTextBox or ComboBox;
        if (Keyboard.Modifiers == ModifierKeys.None && e.Key is Key.Left or Key.Right && !ignore)
        {
            bench.Moves++;
            e.Handled = true;
        }
    }

    private static Bench Build()
    {
        var language = new ComboBox { ItemsSource = Languages, SelectedIndex = 0 };
        var size = new ComboBox { ItemsSource = new[] { "Small", "Medium", "Large" }, SelectedIndex = 1 };
        var first = new RadioButton { Content = "All", GroupName = "pills", IsChecked = true };
        var second = new RadioButton { Content = "Brother Branham", GroupName = "pills" };
        var tabs = new TabControl();
        tabs.Items.Add(new TabItem { Header = "Sermons" });
        tabs.Items.Add(new TabItem { Header = "Bible" });
        tabs.SelectedIndex = 0;
        var light = new CheckBox { Content = "Light", IsChecked = false };
        var paragraphs = new ListBox { ItemsSource = new[] { "1", "2", "3", "4" }, SelectedIndex = 1 };
        var search = new TextBox { Text = "abc" };
        var panel = new StackPanel();
        foreach (UIElement child in new UIElement[] { language, size, first, second, tabs, light, paragraphs, search })
        {
            panel.Children.Add(child);
        }

        var window = new Window
        {
            Content = panel,
            Width = 400,
            Height = 600,
            Left = -20000,
            Top = -20000,
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStyle = WindowStyle.None
        };
        window.Show();
        window.UpdateLayout();
        return new Bench
        {
            Window = window,
            Language = language,
            Size = size,
            FirstPill = first,
            SecondPill = second,
            Tabs = tabs,
            Light = light,
            Paragraphs = paragraphs,
            Search = search
        };
    }

    /// <summary>
    /// Presses <paramref name="key"/> on <paramref name="target"/> the way WPF delivers a real key:
    /// the window sees the tunnelling PreviewKeyDown first; only if it leaves the key unhandled
    /// does the control get KeyDown (and, for Space on a button, KeyUp).
    /// </summary>
    private static void Press(Bench bench, UIElement target, Key key, bool oldRule)
    {
        var source = PresentationSource.FromVisual(bench.Window)!;
        var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        if (oldRule)
        {
            OldRule(bench.Window, preview, bench, target);
        }
        else
        {
            OperatorKeyboard.Handle(preview, ModifierKeys.None, target, () => { bench.Moves++; return true; }, () => { bench.Moves++; return true; });
        }

        if (preview.Handled)
        {
            return;
        }

        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyUpEvent });
    }

    [Fact]
    public void Reproduction_with_the_1_0_11_rule_the_arrow_keys_change_the_language()
    {
        Sta.Run(() =>
        {
            var bench = Build();
            try
            {
                for (var i = 0; i < 2; i++)
                {
                    Press(bench, bench.Language, Key.Down, oldRule: true);
                }

                // English -> Français -> Kiswahili, exactly what the operator saw, and no paragraph moved.
                Assert.Equal("Kiswahili", bench.Language.SelectedItem);
                Assert.Equal(0, bench.Moves);
            }
            finally
            {
                bench.Window.Close();
            }
        });
    }

    [Fact]
    public void Fifty_navigation_keys_on_each_top_bar_drop_down_move_the_text_and_never_the_language_or_size()
    {
        Sta.Run(() =>
        {
            var bench = Build();
            try
            {
                foreach (var target in new[] { bench.Language, bench.Size })
                {
                    for (var i = 0; i < 50; i++)
                    {
                        Press(bench, target, NavigationKeys[i % NavigationKeys.Length], oldRule: false);
                    }
                }

                Assert.Equal("English", bench.Language.SelectedItem);
                Assert.Equal("Medium", bench.Size.SelectedItem);
                Assert.Equal(100, bench.Moves);
            }
            finally
            {
                bench.Window.Close();
            }
        });
    }

    [Theory]
    [InlineData(Key.S)]
    [InlineData(Key.F)]
    [InlineData(Key.E)]
    [InlineData(Key.Home)]
    [InlineData(Key.End)]
    public void Typing_on_a_closed_drop_down_never_picks_another_item(Key key)
    {
        Sta.Run(() =>
        {
            var bench = Build();
            try
            {
                bench.Language.SelectedIndex = 1;
                Press(bench, bench.Language, key, oldRule: false);
                Assert.Equal("Français", bench.Language.SelectedItem);
            }
            finally
            {
                bench.Window.Close();
            }
        });
    }

    [Fact]
    public void Pills_tabs_and_check_boxes_do_not_react_to_navigation_keys()
    {
        Sta.Run(() =>
        {
            var bench = Build();
            try
            {
                UIElement[] targets = [bench.FirstPill, bench.Tabs, (UIElement)bench.Tabs.Items[0], bench.Light];
                foreach (var target in targets)
                {
                    foreach (var key in NavigationKeys)
                    {
                        Press(bench, target, key, oldRule: false);
                    }
                }

                Assert.True(bench.FirstPill.IsChecked);
                Assert.False(bench.SecondPill.IsChecked);
                Assert.Equal(0, bench.Tabs.SelectedIndex);
                Assert.False(bench.Light.IsChecked);
                Assert.Equal(targets.Length * NavigationKeys.Length, bench.Moves);
            }
            finally
            {
                bench.Window.Close();
            }
        });
    }

    [Fact]
    public void Typing_in_a_search_box_and_an_open_drop_down_keep_their_keys()
    {
        Sta.Run(() =>
        {
            var bench = Build();
            try
            {
                foreach (var key in NavigationKeys)
                {
                    Assert.Equal(OperatorKeyboard.Intent.None, OperatorKeyboard.Classify(key, ModifierKeys.None, bench.Search));
                }

                bench.Language.IsDropDownOpen = true;
                Assert.Equal(OperatorKeyboard.Intent.None, OperatorKeyboard.Classify(Key.Down, ModifierKeys.None, bench.Language));
                bench.Language.IsDropDownOpen = false;
            }
            finally
            {
                bench.Window.Close();
            }
        });
    }

    [Fact]
    public void Lists_keep_up_and_down_but_left_right_page_and_space_navigate()
    {
        Assert.Equal(OperatorKeyboard.Intent.None, Classify(Key.Down));
        Assert.Equal(OperatorKeyboard.Intent.None, Classify(Key.Up));
        Assert.Equal(OperatorKeyboard.Intent.Next, Classify(Key.Right));
        Assert.Equal(OperatorKeyboard.Intent.Next, Classify(Key.PageDown));
        Assert.Equal(OperatorKeyboard.Intent.Next, Classify(Key.Space));
        Assert.Equal(OperatorKeyboard.Intent.Previous, Classify(Key.Left));
        Assert.Equal(OperatorKeyboard.Intent.Previous, Classify(Key.PageUp));

        static OperatorKeyboard.Intent Classify(Key key)
        {
            var result = OperatorKeyboard.Intent.None;
            Sta.Run(() => result = OperatorKeyboard.Classify(key, ModifierKeys.None, new ListBox()));
            return result;
        }
    }
}
