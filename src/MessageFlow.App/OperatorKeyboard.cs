using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace MessageFlow.App;

/// <summary>
/// One rule for the operator's navigation keys in the main window.
///
/// 1.0.11 field report: "while I navigate, the language changes by itself". After the operator
/// chose a language (or a text size) in the top bar, that drop-down kept the keyboard focus; the
/// window then ignored the arrows (they were left to "the control") and the closed drop-down used
/// them to step to the next language. The same trap existed for every control that reacts to
/// arrows or Space: source pills, scope chips, tabs, check boxes, the Bible translation list.
///
/// Now: arrows, Page Up/Down (presentation clickers) and Space mean "next / previous" everywhere
/// except where the operator is typing, inside an open drop-down, or moving up and down a list.
/// A closed drop-down never reacts to keys at all; it only changes when it is opened and an item
/// is chosen.
/// </summary>
public static class OperatorKeyboard
{
    public enum Intent
    {
        /// <summary>Leave the key to the focused control.</summary>
        None,

        Next,

        Previous,

        /// <summary>Not navigation, but the focused control must not get it either.</summary>
        Swallow
    }

    /// <summary>
    /// The whole decision for one key press, as the main window applies it: navigate, swallow,
    /// or leave the key to the focused control. Marks <paramref name="e"/> handled when the
    /// focused control must not see the key.
    /// </summary>
    public static Intent Handle(KeyEventArgs e, ModifierKeys modifiers, DependencyObject? focused, Func<bool> next, Func<bool> previous)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var intent = Classify(key, modifiers, focused);
        switch (intent)
        {
            case Intent.None:
                return intent;
            case Intent.Swallow:
                e.Handled = true;
                return intent;
        }

        var moved = intent == Intent.Next ? next() : previous();
        if (moved || FocusedControlWouldReact(focused) || focused is null)
        {
            e.Handled = true;
        }

        return intent;
    }

    public static Intent Classify(Key key, ModifierKeys modifiers, DependencyObject? focused)
    {
        if (modifiers != ModifierKeys.None)
        {
            return Intent.None;
        }

        if (IsTyping(focused) || IsInsideOpenDropDown(focused))
        {
            return Intent.None;
        }

        var direction = key switch
        {
            Key.Right or Key.Down or Key.PageDown or Key.Space => Intent.Next,
            Key.Left or Key.Up or Key.PageUp => Intent.Previous,
            _ => Intent.None
        };

        if (FindSelf<ComboBox>(focused) is not null)
        {
            // A closed drop-down: arrows navigate; letters, Home and End would silently pick
            // another item (typing "s" chose Kiswahili), so they are dropped. F4 / Alt+Down still open it.
            if (direction != Intent.None)
            {
                return direction;
            }

            return IsSelectionKey(key) ? Intent.Swallow : Intent.None;
        }

        if (direction == Intent.None)
        {
            return Intent.None;
        }

        // Lists keep Up/Down (and Home/End) to move through their own rows.
        if (key is Key.Up or Key.Down && IsInsideList(focused))
        {
            return Intent.None;
        }

        return direction;
    }

    /// <summary>
    /// True when the control would otherwise act on the key itself (move a selection, switch a
    /// tab, tick a box): the key is then consumed even when there is nothing to navigate.
    /// </summary>
    public static bool FocusedControlWouldReact(DependencyObject? focused) =>
        FindSelf<ComboBox>(focused) is not null ||
        focused is ButtonBase or TabItem or TabControl or Slider or ScrollBar ||
        FindSelf<TabItem>(focused) is not null ||
        FindSelf<RadioButton>(focused) is not null ||
        FindSelf<CheckBox>(focused) is not null;

    public static bool IsTyping(DependencyObject? focused) =>
        focused is TextBoxBase or PasswordBox ||
        (focused is ComboBox { IsEditable: true }) ||
        (FindSelf<ComboBox>(focused) is { IsEditable: true } &&
         FindSelf<TextBoxBase>(focused) is not null);

    public static bool IsInsideOpenDropDown(DependencyObject? focused) =>
        focused is ComboBoxItem ||
        FindSelf<ComboBox>(focused) is { IsDropDownOpen: true };

    private static bool IsInsideList(DependencyObject? focused) =>
        focused is ListBoxItem or ListBox or TreeViewItem or TreeView or DataGrid or DataGridCell ||
        FindSelf<ListBox>(focused) is not null ||
        FindSelf<DataGrid>(focused) is not null;

    private static bool IsSelectionKey(Key key) =>
        key is Key.Home or Key.End ||
        key is >= Key.A and <= Key.Z ||
        key is >= Key.D0 and <= Key.D9 ||
        key is >= Key.NumPad0 and <= Key.NumPad9;

    private static T? FindSelf<T>(DependencyObject? element) where T : DependencyObject
    {
        for (var current = element; current is not null; current = Parent(current))
        {
            if (current is T match)
            {
                return match;
            }

            if (current is Window)
            {
                return null;
            }
        }

        return null;
    }

    private static DependencyObject? Parent(DependencyObject element) =>
        element is Visual or System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element)
            : LogicalTreeHelper.GetParent(element);
}
