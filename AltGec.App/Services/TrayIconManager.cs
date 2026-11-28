using System.Diagnostics;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;

namespace AltGec.App.Services;

public sealed class TrayIconManager : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly Action _onShowSwitcher;
    private readonly Action _onOpenSettings;
    private readonly Action _onExit;
    private bool _disposed;

    public TrayIconManager(Action onShowSwitcher, Action onOpenSettings, Action onExit)
    {
        _onShowSwitcher = onShowSwitcher ?? throw new ArgumentNullException(nameof(onShowSwitcher));
        _onOpenSettings = onOpenSettings ?? throw new ArgumentNullException(nameof(onOpenSettings));
        _onExit = onExit ?? throw new ArgumentNullException(nameof(onExit));

        _notifyIcon = new WinForms.NotifyIcon
        {
            Text = "AltGeç - Hızlı Pencere Değiştirici",
            Visible = true,
            Icon = CreateAppIcon()
        };

        var contextMenu = new WinForms.ContextMenuStrip();
        var showItem = new WinForms.ToolStripMenuItem("Geçişi Aç", null, (_, _) => _onShowSwitcher());
        showItem.Font = new Drawing.Font(showItem.Font, Drawing.FontStyle.Bold);

        contextMenu.Items.Add(showItem);
        contextMenu.Items.Add(new WinForms.ToolStripSeparator());
        contextMenu.Items.Add(new WinForms.ToolStripMenuItem("Ayarlar...", null, (_, _) => _onOpenSettings()));
        contextMenu.Items.Add(new WinForms.ToolStripSeparator());
        contextMenu.Items.Add(new WinForms.ToolStripMenuItem("Çıkış", null, (_, _) => _onExit()));

        _notifyIcon.ContextMenuStrip = contextMenu;
        _notifyIcon.DoubleClick += (_, _) => _onShowSwitcher();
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
        var icon = (Drawing.Icon)Drawing.Icon.FromHandle(hIcon).Clone();
        Interop.NativeMethods.DestroyIcon(hIcon);
        return icon;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Icon?.Dispose();
        _notifyIcon.Dispose();
    }
}
