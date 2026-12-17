using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MessageFlow.App.ViewModels;

namespace MessageFlow.Tests;

/// <summary>
/// 1.0.13: a progress bar bound to a property that has no public setter stopped the main window
/// from opening at all (WPF binds these properties both ways by default). No unit test opens the
/// main window, so every such binding in every window is checked here.
/// </summary>
public sealed class WindowBindingsTests
{
    // Properties that WPF writes back to the source unless the binding says Mode=OneWay.
    private static readonly HashSet<string> TwoWayByDefault =
    [
        "ProgressBar.Value", "Slider.Value", "ScrollBar.Value",
        "TextBox.Text", "ComboBox.Text", "Run.Text",
        "CheckBox.IsChecked", "RadioButton.IsChecked", "ToggleButton.IsChecked", "MenuItem.IsChecked",
        "ListBox.SelectedItem", "ListBox.SelectedIndex", "ListBox.SelectedValue",
        "ComboBox.SelectedItem", "ComboBox.SelectedIndex", "ComboBox.SelectedValue", "ComboBox.IsDropDownOpen",
        "ListView.SelectedItem", "ListView.SelectedIndex", "DataGrid.SelectedItem",
        "TabControl.SelectedItem", "TabControl.SelectedIndex", "TabItem.IsSelected", "ListBoxItem.IsSelected",
        "Expander.IsExpanded", "Popup.IsOpen"
    ];

    [Fact]
    public void NoWindowWritesToAPropertyThatCannotBeWritten()
    {
        var writable = typeof(MainViewModel).Assembly.GetTypes()
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .GroupBy(property => property.Name)
            .ToDictionary(group => group.Key, group => group.Any(property => property.GetSetMethod() is not null));

        var app = Path.Combine(NoHardCodedStringsTests.Root(), "src", "MessageFlow.App");
        var checkedBindings = 0;
        var failures = new List<string>();
        foreach (var file in Directory.EnumerateFiles(app, "*.xaml", SearchOption.AllDirectories)
                     .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                                    !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            foreach (var element in XDocument.Load(file).Descendants())
            {
                foreach (var attribute in element.Attributes())
                {
                    if (!TwoWayByDefault.Contains($"{element.Name.LocalName}.{attribute.Name.LocalName}") ||
                        Regex.Match(attribute.Value, @"^\{Binding\s+(?:Path=)?(\w+)\s*[,}]") is not { Success: true } match ||
                        Regex.IsMatch(attribute.Value, @"Mode=One|RelativeSource|ElementName|Source="))
                    {
                        continue;
                    }

                    checkedBindings++;
                    if (writable.TryGetValue(match.Groups[1].Value, out var canWrite) && !canWrite)
                    {
                        failures.Add($"{Path.GetFileName(file)}: {element.Name.LocalName}.{attribute.Name.LocalName} = {attribute.Value}");
                    }
                }
            }
        }

        Assert.True(checkedBindings > 20, $"only {checkedBindings} bindings found");
        Assert.True(failures.Count == 0, "Add Mode=OneWay:" + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }
}
