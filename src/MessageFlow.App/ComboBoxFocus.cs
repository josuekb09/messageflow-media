using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MessageFlow.App;

/// <summary>
/// Set on every drop-down by the application style. A closed drop-down must not keep the
/// keyboard: when it closes, the main window takes the focus back to its content, and while it
/// is closed the mouse wheel over it is ignored (it would otherwise step to the next item).
/// </summary>
public static class ComboBoxFocus
{
    public static readonly DependencyProperty ReturnFocusOnCloseProperty = DependencyProperty.RegisterAttached(
        "ReturnFocusOnClose",
        typeof(bool),
        typeof(ComboBoxFocus),
        new PropertyMetadata(false, OnChanged));

    public static bool GetReturnFocusOnClose(DependencyObject element) => (bool)element.GetValue(ReturnFocusOnCloseProperty);

    public static void SetReturnFocusOnClose(DependencyObject element, bool value) => element.SetValue(ReturnFocusOnCloseProperty, value);

    private static void OnChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not ComboBox comboBox)
        {
            return;
        }

        comboBox.DropDownClosed -= DropDownClosed;
        comboBox.PreviewMouseWheel -= PreviewMouseWheel;
        if (e.NewValue is true)
        {
            comboBox.DropDownClosed += DropDownClosed;
            comboBox.PreviewMouseWheel += PreviewMouseWheel;
        }
    }

    private static void DropDownClosed(object? sender, EventArgs e)
    {
        if (sender is not ComboBox { IsEditable: false } comboBox || Window.GetWindow(comboBox) is not MainWindow window)
        {
            return;
        }

        // After the drop-down has finished closing and the selection is applied.
        _ = comboBox.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, window.ReturnFocusToContent);
    }

    private static void PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (sender is ComboBox { IsDropDownOpen: false, IsEditable: false } comboBox)
        {
            // Let the page under it scroll instead.
            e.Handled = true;
            var forward = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = comboBox };
            (comboBox.Parent as UIElement ?? System.Windows.Media.VisualTreeHelper.GetParent(comboBox) as UIElement)?.RaiseEvent(forward);
        }
    }
}
