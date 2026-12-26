using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Geciver.App.Services;
using Geciver.Core.Settings;
using Geciver.Core.Windows;

namespace Geciver.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SwitcherSettings _settings;
    private readonly Action<SwitcherSettings> _onSave;
    private readonly WindowService _windowService;
    private readonly ObservableCollection<string> _excludedProcesses = new();

    public SettingsWindow(SwitcherSettings settings, Action<SwitcherSettings> onSave, WindowService? windowService = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _onSave = onSave ?? throw new ArgumentNullException(nameof(onSave));
        _windowService = windowService ?? new WindowService();

        InitializeComponent();
        LstExcludedProcesses.ItemsSource = _excludedProcesses;

        LoadSettings();
    }

    private void LoadSettings()
    {
        ChkReplaceAltTab.IsChecked = _settings.ReplaceSystemAltTab;
        ChkStartWithWindows.IsChecked = AutoStartHelper.IsAutoStartEnabled();
        ChkDisableWhenFullscreen.IsChecked = _settings.DisableWhenFullscreen;

        ChkIncludeMinimized.IsChecked = _settings.IncludeMinimized;
        ChkAllMonitors.IsChecked = _settings.AllMonitors;
        ChkShowThumbnails.IsChecked = _settings.ShowThumbnails;

        foreach (ComboBoxItem item in CmbTheme.Items)
        {
            if (string.Equals(item.Tag?.ToString(), _settings.Theme, StringComparison.OrdinalIgnoreCase))
            {
                CmbTheme.SelectedItem = item;
                break;
            }
        }
        if (CmbTheme.SelectedItem == null && CmbTheme.Items.Count > 0)
        {
            CmbTheme.SelectedIndex = 0;
        }

        _excludedProcesses.Clear();
        foreach (var proc in _settings.ExcludedProcesses)
        {
            _excludedProcesses.Add(proc);
        }
    }

    private void BtnAddExcluded_Click(object sender, RoutedEventArgs e)
    {
        AddCurrentExcluded();
    }

    private void BtnPickRunningProcess_Click(object sender, RoutedEventArgs e)
    {
        var windows = _windowService.EnumerateWindows(new SwitcherOptions
        {
            AllMonitors = true,
            IncludeMinimized = true,
            OwnProcessId = Environment.ProcessId
        });

        var picker = new ProcessPickerWindow(windows, _windowService, _excludedProcesses)
        {
            Owner = this
        };

        if (picker.ShowDialog() == true)
        {
            foreach (var proc in picker.SelectedProcessNames)
            {
                var clean = WindowFilter.StripExe(proc);
                if (!_excludedProcesses.Any(p => string.Equals(p, clean, StringComparison.OrdinalIgnoreCase)))
                {
                    _excludedProcesses.Add(clean);
                }
            }
        }
    }

    private void TxtNewExcluded_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddCurrentExcluded();
            e.Handled = true;
        }
    }

    private void AddCurrentExcluded()
    {
        var text = TxtNewExcluded.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var clean = WindowFilter.StripExe(text);
        if (!_excludedProcesses.Any(p => string.Equals(p, clean, StringComparison.OrdinalIgnoreCase)))
        {
            _excludedProcesses.Add(clean);
        }
        TxtNewExcluded.Clear();
    }

    private void BtnRemoveExcluded_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.DataContext is string proc)
        {
            _excludedProcesses.Remove(proc);
        }
    }

    private void BtnResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        ChkReplaceAltTab.IsChecked = true;
        ChkStartWithWindows.IsChecked = false;
        ChkDisableWhenFullscreen.IsChecked = true;

        ChkIncludeMinimized.IsChecked = true;
        ChkAllMonitors.IsChecked = true;
        ChkShowThumbnails.IsChecked = true;

        CmbTheme.SelectedIndex = 0; // Dark
        _excludedProcesses.Clear();
    }

    private void BtnCancel_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        _settings.ReplaceSystemAltTab = ChkReplaceAltTab.IsChecked ?? true;
        _settings.StartWithWindows = ChkStartWithWindows.IsChecked ?? false;
        _settings.DisableWhenFullscreen = ChkDisableWhenFullscreen.IsChecked ?? true;

        _settings.IncludeMinimized = ChkIncludeMinimized.IsChecked ?? true;
        _settings.AllMonitors = ChkAllMonitors.IsChecked ?? true;
        _settings.ShowThumbnails = ChkShowThumbnails.IsChecked ?? true;

        if (CmbTheme.SelectedItem is ComboBoxItem item && item.Tag is string theme)
        {
            _settings.Theme = theme;
        }

        _settings.ExcludedProcesses = _excludedProcesses.ToList();
        _settings.Normalize();

        try
        {
            _settings.Save(SwitcherSettings.DefaultPath);
            AutoStartHelper.SetAutoStart(_settings.StartWithWindows);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Ayarlar kaydedilirken hata oluştu:\n{ex.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        _onSave(_settings);
        Close();
    }
}
