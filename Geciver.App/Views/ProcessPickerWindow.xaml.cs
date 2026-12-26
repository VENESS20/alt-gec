using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Geciver.App.Services;
using Geciver.Core.Search;
using Geciver.Core.Windows;

namespace Geciver.App.Views;

public sealed class RunningProcessItem
{
    public required string ProcessName { get; init; }
    public ImageSource? Icon { get; init; }
    public required string SampleTitle { get; init; }
}

public partial class ProcessPickerWindow : Window
{
    private readonly List<RunningProcessItem> _allItems = new();
    private readonly ObservableCollection<RunningProcessItem> _filteredItems = new();

    public List<string> SelectedProcessNames { get; private set; } = new();

    public ProcessPickerWindow(IEnumerable<WindowInfo> windows, WindowService windowService, IEnumerable<string> existingExcluded)
    {
        InitializeComponent();
        LstProcesses.ItemsSource = _filteredItems;

        var excludedSet = new HashSet<string>(existingExcluded.Select(WindowFilter.StripExe), StringComparer.OrdinalIgnoreCase);

        // Pencereleri işlem adına göre grupla (tekrarsız)
        var groups = windows
            .GroupBy(w => WindowFilter.StripExe(w.ProcessName), StringComparer.OrdinalIgnoreCase)
            .Where(g => !string.IsNullOrEmpty(g.Key) && !excludedSet.Contains(g.Key))
            .OrderBy(g => g.Key);

        foreach (var group in groups)
        {
            var firstWindow = group.First();
            var icon = windowService.GetWindowIcon(firstWindow);
            var count = group.Count();
            var titleInfo = count > 1 ? $"{count} pencere: \"{firstWindow.Title}\"" : $"\"{firstWindow.Title}\"";

            var item = new RunningProcessItem
            {
                ProcessName = group.Key,
                Icon = icon,
                SampleTitle = titleInfo
            };
            _allItems.Add(item);
        }

        FilterItems(string.Empty);
    }

    private void FilterItems(string query)
    {
        _filteredItems.Clear();
        var q = TextFold.Fold(query.Trim());
        foreach (var item in _allItems)
        {
            if (string.IsNullOrEmpty(q) ||
                TextFold.Fold(item.ProcessName).Contains(q) ||
                TextFold.Fold(item.SampleTitle).Contains(q))
            {
                _filteredItems.Add(item);
            }
        }
    }

    private void TxtSearchProcess_TextChanged(object sender, TextChangedEventArgs e)
    {
        FilterItems(TxtSearchProcess.Text);
    }

    private void LstProcesses_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ConfirmSelection();
    }

    private void BtnSelect_Click(object sender, RoutedEventArgs e)
    {
        ConfirmSelection();
    }

    private void ConfirmSelection()
    {
        if (LstProcesses.SelectedItem is RunningProcessItem item)
        {
            SelectedProcessNames = new List<string> { item.ProcessName };
            DialogResult = true;
            Close();
        }
        else if (LstProcesses.SelectedItems.Count > 0)
        {
            SelectedProcessNames = LstProcesses.SelectedItems.Cast<RunningProcessItem>().Select(i => i.ProcessName).ToList();
            DialogResult = true;
            Close();
        }
        else
        {
            MessageBox.Show("Lütfen listeden en az bir uygulama seçin.", "Seçim Yapılmadı", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
