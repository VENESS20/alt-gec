using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;

namespace Geciver.App.Services;

public sealed class TrayIconManager : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _contextMenu;
    private readonly WinForms.ToolStripMenuItem _replaceAltTabItem;
    private readonly Drawing.Font _boldFont;
    private readonly Action _onShowSwitcher;
    private readonly Action<bool> _onToggleReplaceAltTab;
    private readonly Action _onOpenSettings;
    private readonly Action _onExit;
    private readonly bool _isSafeMode;
    private bool _disposed;

    public TrayIconManager(
        Action onShowSwitcher,
        Action<bool> onToggleReplaceAltTab,
        Action onOpenSettings,
        Action onExit,
        bool replaceAltTabEnabled = true,
        bool isSafeMode = false)
    {
        _onShowSwitcher = onShowSwitcher ?? throw new ArgumentNullException(nameof(onShowSwitcher));
        _onToggleReplaceAltTab = onToggleReplaceAltTab ?? throw new ArgumentNullException(nameof(onToggleReplaceAltTab));
        _onOpenSettings = onOpenSettings ?? throw new ArgumentNullException(nameof(onOpenSettings));
        _onExit = onExit ?? throw new ArgumentNullException(nameof(onExit));
        _isSafeMode = isSafeMode;

        _notifyIcon = new WinForms.NotifyIcon
        {
            Visible = true,
            Icon = CreateAppIcon()
        };

        _contextMenu = new WinForms.ContextMenuStrip();
        var showItem = new WinForms.ToolStripMenuItem("Geçişi Aç", null, (_, _) => _onShowSwitcher());
        _boldFont = new Drawing.Font(showItem.Font, Drawing.FontStyle.Bold);
        showItem.Font = _boldFont;

        _replaceAltTabItem = new WinForms.ToolStripMenuItem(
            _isSafeMode ? "Alt+Tab'ı devral (Güvenli Kip)" : "Alt+Tab'ı devral")
        {
            CheckOnClick = !_isSafeMode,
            Enabled = !_isSafeMode,
            Checked = !_isSafeMode && replaceAltTabEnabled
        };
        _replaceAltTabItem.Click += (_, _) =>
        {
            if (!_isSafeMode)
            {
                UpdateStatusText(_replaceAltTabItem.Checked);
                _onToggleReplaceAltTab(_replaceAltTabItem.Checked);
            }
        };

        _contextMenu.Items.Add(showItem);
        _contextMenu.Items.Add(_replaceAltTabItem);
        _contextMenu.Items.Add(new WinForms.ToolStripSeparator());
        _contextMenu.Items.Add(new WinForms.ToolStripMenuItem("Ayarlar...", null, (_, _) => _onOpenSettings()));
        _contextMenu.Items.Add(new WinForms.ToolStripSeparator());
        _contextMenu.Items.Add(new WinForms.ToolStripMenuItem("Çıkış", null, (_, _) => _onExit()));

        _notifyIcon.ContextMenuStrip = _contextMenu;
        _notifyIcon.DoubleClick += (_, _) => _onShowSwitcher();
        UpdateStatusText(!_isSafeMode && replaceAltTabEnabled);
    }

    public void SetReplaceAltTabChecked(bool enabled)
    {
        if (_disposed) return;
        var effective = !_isSafeMode && enabled;
        _replaceAltTabItem.Checked = effective;
        UpdateStatusText(effective);
    }

    private void UpdateStatusText(bool active)
    {
        if (_isSafeMode)
        {
            _notifyIcon.Text = "Geçiver (Güvenli Kip - Kanca Kapalı)";
        }
        else
        {
            _notifyIcon.Text = active
                ? "Geçiver - Etkin (Alt+Tab Devralındı)"
                : "Geçiver - Duraklatıldı";
        }
    }

    private static Drawing.Icon CreateAppIcon()
    {
        // 32x32 temiz ve şık bir simge çiz
        using var bmp = new Drawing.Bitmap(32, 32);
        using (var g = Drawing.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Drawing.Color.Transparent);

            // Mavi arka plan
            using var brush = new Drawing.SolidBrush(Drawing.Color.FromArgb(0, 120, 215));
            g.FillEllipse(brush, 2, 2, 28, 28);

            // Beyaz iki pencere/kart simgesi
            using var pen = new Drawing.Pen(Drawing.Color.White, 2.0f);
            g.DrawRectangle(pen, 7, 7, 12, 10);
            g.DrawRectangle(pen, 12, 12, 12, 10);
        }

        var hIcon = bmp.GetHicon();
        try
        {
            using var temp = Drawing.Icon.FromHandle(hIcon);
            return (Drawing.Icon)temp.Clone();
        }
        finally
        {
            Interop.NativeMethods.DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip = null;
        _contextMenu.Dispose();
        _boldFont.Dispose();
        _notifyIcon.Icon?.Dispose();
        _notifyIcon.Dispose();
    }
}
