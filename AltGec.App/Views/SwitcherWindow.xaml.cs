using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using AltGec.App.Interop;
using AltGec.App.Services;
using AltGec.Core.Session;
using AltGec.Core.Settings;
using AltGec.Core.Windows;

namespace AltGec.App.Views;

public sealed class WindowCardModel : INotifyPropertyChanged
{
    private bool _isSelected;

    public WindowCardModel(WindowInfo window, ImageSource? icon, double width, double height, double gap, int index)
    {
        Window = window;
        Icon = icon;
        CardWidth = width;
        CardHeight = height;
        Margin = new Thickness(gap / 2);
        Index = index;
    }

    public WindowInfo Window { get; }
    public ImageSource? Icon { get; }
    public string Title => Window.Title;
    public string ProcessName => Window.ProcessName;
    public double CardWidth { get; set; }
    public double CardHeight { get; set; }
    public Thickness Margin { get; set; }
    public int Index { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public partial class SwitcherWindow : Window
{
    private SwitcherSession? _session;
    private GridLayoutResult? _layout;
    private readonly WindowService _windowService;
    private SwitcherSettings _settings;
    private readonly List<WindowCardModel> _cardModels = new();
    private readonly Dictionary<long, IntPtr> _thumbnails = new();
    private readonly Dictionary<long, FrameworkElement> _placeholders = new();
    private bool _isClosingSession;
    private bool _activatedForKeyboard;
    private IntPtr _hwnd;

    public SwitcherWindow(WindowService windowService, SwitcherSettings settings)
    {
        _windowService = windowService ?? throw new ArgumentNullException(nameof(windowService));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        InitializeComponent();
        ApplyTheme();

        SourceInitialized += OnSourceInitialized;
        Deactivated += OnWindowDeactivated;
        KeyDown += OnWindowKeyDown;
        TextInput += OnWindowTextInput;
        CardScrollViewer.ScrollChanged += (_, _) => UpdateAllThumbnails();

        // HWND'yi şimdiden oluştur: ilk Alt+Tab'ta pencere/stil kurulumu gecikmesi olmasın.
        new WindowInteropHelper(this).EnsureHandle();
    }

    public void UpdateSettings(SwitcherSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        ApplyTheme();
    }

    public void ApplyTheme()
    {
        var useLight = ResolveIsLightTheme(_settings.Theme);
        if (useLight)
        {
            SetBrush("RootBgBrush", 0xF0, 0xF4, 0xF4, 0xF5);
            SetBrush("RootBorderBrush", 0xFF, 0xD4, 0xD4, 0xD8);
            SetBrush("CardBgBrush", 0xFF, 0xFF, 0xFF, 0xFF);
            SetBrush("CardSelectedBgBrush", 0xFF, 0xE6, 0xF2, 0xFB);
            SetBrush("CardBorderBrush", 0xFF, 0xD4, 0xD4, 0xD8);
            SetBrush("CardSelectedBorderBrush", 0xFF, 0x00, 0x78, 0xD4);
            SetBrush("ThumbnailBgBrush", 0xFF, 0xE4, 0xE4, 0xE7);
            SetBrush("SearchBgBrush", 0xFF, 0xFF, 0xFF, 0xFF);
            SetBrush("PrimaryTextBrush", 0xFF, 0x18, 0x18, 0x1B);
            SetBrush("SecondaryTextBrush", 0xFF, 0x52, 0x52, 0x5B);
            SetBrush("MutedTextBrush", 0xFF, 0x71, 0x71, 0x7A);
        }
        else
        {
            SetBrush("RootBgBrush", 0xE6, 0x18, 0x18, 0x1B);
            SetBrush("RootBorderBrush", 0xFF, 0x3F, 0x3F, 0x46);
            SetBrush("CardBgBrush", 0xFF, 0x25, 0x25, 0x28);
            SetBrush("CardSelectedBgBrush", 0xFF, 0x32, 0x32, 0x38);
            SetBrush("CardBorderBrush", 0xFF, 0x3F, 0x3F, 0x46);
            SetBrush("CardSelectedBorderBrush", 0xFF, 0x00, 0x78, 0xD4);
            SetBrush("ThumbnailBgBrush", 0xFF, 0x18, 0x18, 0x1B);
            SetBrush("SearchBgBrush", 0xFF, 0x27, 0x27, 0x2A);
            SetBrush("PrimaryTextBrush", 0xFF, 0xFF, 0xFF, 0xFF);
            SetBrush("SecondaryTextBrush", 0xFF, 0xA1, 0xA1, 0xAA);
            SetBrush("MutedTextBrush", 0xFF, 0x71, 0x71, 0x7A);
        }
    }

    private void SetBrush(string key, byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        Resources[key] = brush;
    }

    private static bool ResolveIsLightTheme(string? theme)
    {
        if (string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(theme, "dark", StringComparison.OrdinalIgnoreCase)) return false;

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            if (key?.GetValue("AppsUseLightTheme") is int val)
            {
                return val != 0;
            }
        }
        catch
        {
            // yut, koyu temaya dön
        }
        return false;
    }

    /// <summary>
    /// Kanca kipinde pencere odak çalmamalı (WS_EX_NOACTIVATE). Tepsiden elle açılınca ise klavye ile gezinebilmek için
    /// etkinleşebilmeli; önceden NOACTIVATE hep açık kaldığı için Tab/oklar/Enter tepsiden açılışta çalışmıyordu.
    /// </summary>
    private void SetNoActivate(bool noActivate)
    {
        if (_hwnd == IntPtr.Zero) return;
        var exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        var updated = noActivate ? exStyle | NativeMethods.WS_EX_NOACTIVATE : exStyle & ~(long)NativeMethods.WS_EX_NOACTIVATE;
        if (updated != exStyle)
        {
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)updated);
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;

        // Odak çalmayan (WS_EX_NOACTIVATE) ve görev çubuğunda görünmeyen (WS_EX_TOOLWINDOW) pencere stili
        var exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
        exStyle |= NativeMethods.WS_EX_TOOLWINDOW;
        exStyle |= NativeMethods.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, (IntPtr)exStyle);
    }

    public event Action? SessionClosed;

    public void Next() => _session?.Next();
    public void Previous() => _session?.Previous();
    public void MoveUp()
    {
        if (_session != null && _layout != null)
            _session.MoveRow(-1, _layout.Columns);
    }
    public void MoveDown()
    {
        if (_session != null && _layout != null)
            _session.MoveRow(1, _layout.Columns);
    }
    public void CloseSelected()
    {
        if (_session?.Selected != null)
        {
            CloseWindowAndRemove(_session.Selected.Handle);
        }
    }

    private void CloseWindowAndRemove(long handle)
    {
        WindowActivator.CloseWindow(handle);
        _session?.Remove(handle);
        if (_session != null && _session.Count == 0 && string.IsNullOrEmpty(_session.Query))
        {
            CancelAndClose();
        }
    }
    public void SearchBackspace() => _session?.Backspace();
    public void SearchChar(char c) => _session?.AppendChar(c);

    public void ShowSession(SwitcherSession session, bool activateForKeyboard = false)
    {
        if (_session != null) _session.Changed -= OnSessionChanged;
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _session.Changed += OnSessionChanged;
        _isClosingSession = false;
        _activatedForKeyboard = activateForKeyboard;
        ApplyTheme();
        SetNoActivate(!activateForKeyboard);

        // 1. Hedef Monitörü Belirle (Fare imleci veya ön plan penceresine göre)
        NativeMethods.GetCursorPos(out var cursorPos);
        var foregroundHwnd = NativeMethods.GetForegroundWindow();
        IntPtr hMonitor = IntPtr.Zero;

        // Kullanıcı sol/diğer monitöre tıkladığında (masaüstü veya uygulama) fare veya pencere oradadır
        if (foregroundHwnd != IntPtr.Zero && !IsShellWindow(foregroundHwnd))
        {
            hMonitor = NativeMethods.MonitorFromWindow(foregroundHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }
        else
        {
            hMonitor = NativeMethods.MonitorFromPoint(cursorPos, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        if (hMonitor == IntPtr.Zero)
        {
            hMonitor = NativeMethods.MonitorFromPoint(cursorPos, NativeMethods.MONITOR_DEFAULTTONEAREST);
        }

        var mi = new NativeMethods.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        NativeMethods.GetMonitorInfo(hMonitor, ref mi);

        // 2. O Monitörün Gerçek Donanım DPI Ölçeğini Al (PerMonitorV2)
        double dpiX = 1.0;
        double dpiY = 1.0;
        try
        {
            if (NativeMethods.GetDpiForMonitor(hMonitor, NativeMethods.MDT_EFFECTIVE_DPI, out uint monDpiX, out uint monDpiY) == 0)
            {
                dpiX = monDpiX / 96.0;
                dpiY = monDpiY / 96.0;
            }
        }
        catch
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            dpiX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            dpiY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;
        }

        if (dpiX <= 0) dpiX = 1.0;
        if (dpiY <= 0) dpiY = 1.0;

        int workWidthPx = mi.rcWork.Width;
        int workHeightPx = mi.rcWork.Height;

        double workAreaDipWidth = workWidthPx / dpiX;
        double workAreaDipHeight = workHeightPx / dpiY;

        double maxAvailableWidth = workAreaDipWidth * 0.85;
        double maxAvailableHeight = workAreaDipHeight * 0.85;

        // 3. Izgara boyutunu hesapla
        _layout = GridLayout.Compute(session.Count, maxAvailableWidth, maxAvailableHeight);

        // Kart modellerini oluştur
        RebuildCardModels();

        // Pencere genişlik ve yüksekliğini belirle (DIP cinsinden)
        var totalCols = Math.Max(1, Math.Min(_layout.Columns, session.Count));
        var totalRows = _layout.Rows;
        
        var desiredWidthDip = totalCols * (_layout.CardWidth + _layout.Gap) + _layout.Gap + 36;
        var desiredHeightDip = Math.Min(maxAvailableHeight, totalRows * (_layout.CardHeight + _layout.Gap) + _layout.Gap + 110);

        double targetWidthDip = Math.Min(desiredWidthDip, maxAvailableWidth);
        double targetHeightDip = Math.Min(desiredHeightDip, maxAvailableHeight);

        Width = targetWidthDip;
        Height = targetHeightDip;

        // 4. Fiziksel Piksel Konumu (Negatif koordinatlı sol monitörlerde kaymayı engeller)
        int targetWidthPx = (int)Math.Round(targetWidthDip * dpiX);
        int targetHeightPx = (int)Math.Round(targetHeightDip * dpiY);

        int targetLeftPx = mi.rcWork.Left + (workWidthPx - targetWidthPx) / 2;
        int targetTopPx = mi.rcWork.Top + (workHeightPx - targetHeightPx) / 2;

        UpdateSearchAndHeader();

        // 5. Pencereyi Doğrudan Win32 SetWindowPos ile Konumlandır (WPF negatif koordinat kaydırma hatasını çözer!)
        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.SetWindowPos(
                _hwnd,
                IntPtr.Zero,
                targetLeftPx,
                targetTopPx,
                targetWidthPx,
                targetHeightPx,
                NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        Left = targetLeftPx / dpiX;
        Top = targetTopPx / dpiY;

        Show();

        // Pencere gösterildikten sonra konum güvencesi
        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.SetWindowPos(
                _hwnd,
                IntPtr.Zero,
                targetLeftPx,
                targetTopPx,
                targetWidthPx,
                targetHeightPx,
                NativeMethods.SWP_NOZORDER | (activateForKeyboard ? 0 : NativeMethods.SWP_NOACTIVATE) | NativeMethods.SWP_SHOWWINDOW);
        }

        if (activateForKeyboard)
        {
            Activate();
            Focus();
        }

        // Layout güncellendiğinde DWM önizlemelerini güncelle
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            UpdateAllThumbnails();
        });
    }

    private static bool IsShellWindow(IntPtr hWnd)
    {
        var classSb = new System.Text.StringBuilder(256);
        NativeMethods.GetClassName(hWnd, classSb, 256);
        var cls = classSb.ToString();
        return string.Equals(cls, "Progman", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cls, "WorkerW", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cls, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(cls, "Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildCardModels()
    {
        ClearThumbnails();
        _cardModels.Clear();

        if (_session == null || _layout == null) return;

        var visible = _session.Visible;
        for (var i = 0; i < visible.Count; i++)
        {
            var w = visible[i];
            var icon = _windowService.GetWindowIcon(w);
            var model = new WindowCardModel(w, icon, _layout.CardWidth, _layout.CardHeight, _layout.Gap, i)
            {
                IsSelected = (i == _session.SelectedIndex)
            };
            _cardModels.Add(model);
        }

        CardsItemsControl.ItemsSource = null;
        CardsItemsControl.ItemsSource = _cardModels;
        WindowCountText.Text = $"{_session.Count} pencere";
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        if (_session == null) return;

        // Liste içeriği veya sırası değiştiyse kartları yeniden yapılandır
        var rebuilt = false;
        if (!CardsMatchSession())
        {
            RebuildCardModels();
            rebuilt = true;
        }
        else
        {
            // Yalnızca seçili olanı güncelle
            for (var i = 0; i < _cardModels.Count; i++)
            {
                _cardModels[i].IsSelected = (i == _session.SelectedIndex);
            }
        }

        UpdateSearchAndHeader();
        ScrollSelectedIntoView();

        // Kart konumları yalnız liste yeniden kurulduğunda değişir; her Tab'ta tüm DWM küçük resimlerini güncellemek gereksiz.
        if (rebuilt)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
            {
                UpdateAllThumbnails();
            });
        }
    }

    private bool CardsMatchSession()
    {
        if (_session == null || _cardModels.Count != _session.Visible.Count) return false;
        for (var i = 0; i < _cardModels.Count; i++)
        {
            if (_cardModels[i].Window.Handle != _session.Visible[i].Handle) return false;
        }
        return true;
    }

    private void ScrollSelectedIntoView()
    {
        if (_session == null || _session.SelectedIndex < 0 || _session.SelectedIndex >= _cardModels.Count) return;
        var selectedModel = _cardModels[_session.SelectedIndex];
        var container = CardsItemsControl.ItemContainerGenerator.ContainerFromItem(selectedModel) as FrameworkElement;
        container?.BringIntoView();
    }

    private void UpdateSearchAndHeader()
    {
        if (_session == null) return;
        if (string.IsNullOrEmpty(_session.Query))
        {
            SearchBoxBorder.Visibility = Visibility.Collapsed;
            SearchQueryText.Text = string.Empty;
        }
        else
        {
            SearchBoxBorder.Visibility = Visibility.Visible;
            SearchQueryText.Text = _session.Query;
        }

        WindowCountText.Text = $"{_session.Count} pencere";
        EmptyResultsPanel.Visibility = (_session.Count == 0 && !string.IsNullOrEmpty(_session.Query))
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    /// <summary>
    /// Arama metni varsa temizleyip pencereyi açık bırakır ve <c>true</c> döner; yoksa pencereyi kapatır ve <c>false</c> döner.
    /// </summary>
    public bool CancelOrClearSearch()
    {
        if (_session != null && !string.IsNullOrEmpty(_session.Query))
        {
            _session.SetQuery(string.Empty);
            return true;
        }

        CancelAndClose();
        return false;
    }

    public void CommitAndClose()
    {
        if (_isClosingSession) return;
        _isClosingSession = true;

        var selected = _session?.Selected;
        HideSwitcher();

        if (selected != null)
        {
            WindowActivator.ActivateWindow(selected.Handle);
        }
    }

    public void CancelAndClose()
    {
        if (_isClosingSession) return;
        _isClosingSession = true;
        HideSwitcher();
    }

    private void HideSwitcher()
    {
        ClearThumbnails();
        if (_session != null)
        {
            _session.Changed -= OnSessionChanged;
            _session = null;
        }
        Hide();
        SessionClosed?.Invoke();
    }

    private void OnThumbnailPlaceholderLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement elem && elem.DataContext is WindowCardModel card)
        {
            _placeholders[card.Window.Handle] = elem;
            if (_settings.ShowThumbnails)
            {
                UpdateThumbnail(card.Window.Handle, elem);
            }
        }
    }

    private void OnThumbnailPlaceholderUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement elem && elem.DataContext is WindowCardModel card)
        {
            // Liste yeniden kurulurken eski öğenin Unloaded'ı yenisinin Loaded'ından SONRA gelebilir; yalnız kendi kaydını sil.
            if (_placeholders.TryGetValue(card.Window.Handle, out var current) && ReferenceEquals(current, elem))
            {
                _placeholders.Remove(card.Window.Handle);
                UnregisterThumbnail(card.Window.Handle);
            }
        }
    }

    private void UpdateAllThumbnails()
    {
        if (!_settings.ShowThumbnails || _hwnd == IntPtr.Zero || !IsVisible) return;

        foreach (var pair in _placeholders)
        {
            UpdateThumbnail(pair.Key, pair.Value);
        }
    }

    private void UpdateThumbnail(long hwnd, FrameworkElement placeholder)
    {
        if (!_settings.ShowThumbnails || _hwnd == IntPtr.Zero || !IsVisible) return;
        if (!placeholder.IsLoaded || placeholder.ActualWidth <= 0 || placeholder.ActualHeight <= 0) return;

        try
        {
            // Ekran/Pencere göreli koordinatlarını al
            var transform = placeholder.TransformToAncestor(this);
            var point = transform.Transform(new Point(0, 0));

            var dpi = VisualTreeHelper.GetDpi(this);
            var dpiX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
            var dpiY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

            var destLeft = (int)Math.Round(point.X * dpiX);
            var destTop = (int)Math.Round(point.Y * dpiY);
            var destRight = (int)Math.Round((point.X + placeholder.ActualWidth) * dpiX);
            var destBottom = (int)Math.Round((point.Y + placeholder.ActualHeight) * dpiY);

            // ScrollViewer görünür alanı dışına taşan kartların DWM küçük resimlerini gizle (üst/alt çubuğa taşmasın)
            var isClippedOut = false;
            if (CardScrollViewer.IsLoaded && CardScrollViewer.ViewportHeight > 0)
            {
                var svPoint = CardScrollViewer.TransformToAncestor(this).Transform(new Point(0, 0));
                var svTop = (int)Math.Round(svPoint.Y * dpiY);
                var svBottom = (int)Math.Round((svPoint.Y + CardScrollViewer.ViewportHeight) * dpiY);
                if (destBottom <= svTop || destTop >= svBottom)
                {
                    isClippedOut = true;
                }
                else
                {
                    destTop = Math.Max(destTop, svTop);
                    destBottom = Math.Min(destBottom, svBottom);
                    if (destBottom <= destTop) isClippedOut = true;
                }
            }

            var destRect = new NativeMethods.RECT(destLeft, destTop, destRight, destBottom);

            if (!_thumbnails.TryGetValue(hwnd, out var thumbId))
            {
                if (isClippedOut) return;
                var hr = NativeMethods.DwmRegisterThumbnail(_hwnd, (IntPtr)hwnd, out thumbId);
                if (hr != 0 || thumbId == IntPtr.Zero)
                {
                    return;
                }
                _thumbnails[hwnd] = thumbId;
            }

            var props = new NativeMethods.DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = NativeMethods.DWM_TNP_RECTDESTINATION | NativeMethods.DWM_TNP_VISIBLE | NativeMethods.DWM_TNP_OPACITY,
                rcDestination = destRect,
                opacity = 255,
                fVisible = !isClippedOut,
                fSourceClientAreaOnly = false
            };

            NativeMethods.DwmUpdateThumbnailProperties(thumbId, ref props);
        }
        catch
        {
            // DWM hatalarını yut (pencere kapanmış veya erişilemiyor olabilir)
        }
    }

    private void UnregisterThumbnail(long hwnd)
    {
        if (_thumbnails.TryGetValue(hwnd, out var thumbId))
        {
            NativeMethods.DwmUnregisterThumbnail(thumbId);
            _thumbnails.Remove(hwnd);
        }
    }

    private void ClearThumbnails()
    {
        foreach (var thumbId in _thumbnails.Values)
        {
            NativeMethods.DwmUnregisterThumbnail(thumbId);
        }
        _thumbnails.Clear();
        _placeholders.Clear();
    }

    private void OnCardMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is FrameworkElement elem && elem.DataContext is WindowCardModel card)
        {
            _session?.SelectIndex(card.Index);
        }
    }

    private void OnCardMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement elem && elem.DataContext is WindowCardModel card)
        {
            _session?.SelectIndex(card.Index);
            CommitAndClose();
        }
    }

    private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && sender is FrameworkElement elem && elem.DataContext is WindowCardModel card)
        {
            CloseWindowAndRemove(card.Window.Handle);
            e.Handled = true;
        }
    }

    private void OnContextMenuBlacklistClick(object sender, RoutedEventArgs e)
    {
        var card = GetCardFromMenuItem(sender);
        if (card != null)
        {
            BlacklistProcessAndRefresh(card.Window.ProcessName);
        }
    }

    private void OnContextMenuCloseClick(object sender, RoutedEventArgs e)
    {
        var card = GetCardFromMenuItem(sender);
        if (card != null)
        {
            CloseWindowAndRemove(card.Window.Handle);
        }
    }

    private static WindowCardModel? GetCardFromMenuItem(object sender)
    {
        if (sender is MenuItem menuItem)
        {
            if (menuItem.DataContext is WindowCardModel card) return card;
            if (menuItem.Parent is ContextMenu contextMenu && contextMenu.PlacementTarget is FrameworkElement target)
            {
                return target.DataContext as WindowCardModel;
            }
        }
        return null;
    }

    public void BlacklistProcessAndRefresh(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return;

        var clean = WindowFilter.StripExe(processName.Trim());
        if (!_settings.ExcludedProcesses.Any(p => string.Equals(p, clean, StringComparison.OrdinalIgnoreCase)))
        {
            _settings.ExcludedProcesses.Add(clean);
            _settings.Normalize();
            try
            {
                _settings.Save(SwitcherSettings.DefaultPath);
            }
            catch
            {
                // yut
            }
        }

        // Açık oturumdan bu işleme ait pencereleri anında çıkar
        if (_session != null)
        {
            var toRemove = _session.Visible
                .Where(w => string.Equals(WindowFilter.StripExe(w.ProcessName), clean, StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var w in toRemove)
            {
                _session.Remove(w.Handle);
            }

            RebuildCardModels();
            UpdateSearchAndHeader();

            if (_session.Count == 0)
            {
                CancelAndClose();
            }
            else
            {
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
                {
                    UpdateAllThumbnails();
                });
            }
        }
    }

    private void OnCloseButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.DataContext is WindowCardModel card)
        {
            CloseWindowAndRemove(card.Window.Handle);
            e.Handled = true;
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (_session == null) return;

        switch (e.Key)
        {
            case Key.Tab:
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                    _session.Previous();
                else
                    _session.Next();
                e.Handled = true;
                break;
            case Key.Right:
                _session.Next();
                e.Handled = true;
                break;
            case Key.Left:
                _session.Previous();
                e.Handled = true;
                break;
            case Key.Down:
                if (_layout != null) _session.MoveRow(1, _layout.Columns);
                e.Handled = true;
                break;
            case Key.Up:
                if (_layout != null) _session.MoveRow(-1, _layout.Columns);
                e.Handled = true;
                break;
            case Key.Enter:
                CommitAndClose();
                e.Handled = true;
                break;
            case Key.Escape:
                CancelOrClearSearch();
                e.Handled = true;
                break;
            case Key.Delete:
                CloseSelected();
                e.Handled = true;
                break;
            case Key.Back:
                _session.Backspace();
                e.Handled = true;
                break;
        }
    }

    private void OnWindowTextInput(object sender, TextCompositionEventArgs e)
    {
        if (_session == null || string.IsNullOrEmpty(e.Text)) return;
        var c = e.Text[0];
        if (!char.IsControl(c))
        {
            _session.AppendChar(c);
            e.Handled = true;
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        // Yalnızca tepsiden klavye odağıyla açılan durumlarda pencere odağı kaybedince iptal et
        if (_activatedForKeyboard && IsVisible && !_isClosingSession)
        {
            CancelAndClose();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        ClearThumbnails();
        if (_session != null)
        {
            _session.Changed -= OnSessionChanged;
            _session = null;
        }
        base.OnClosed(e);
    }
}
