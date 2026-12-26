using System.Diagnostics;
using Microsoft.Win32;

namespace Geciver.App.Services;

public static class AutoStartHelper
{
    private const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "Geciver";

    private const string LegacyAppName = "AltGec";

    /// <summary>Uygulamanın eski adıyla (AltGeç) açılışta başlatma kaydı varsa yeni ada taşır; ikisi birden başlamasın.</summary>
    public static void MigrateLegacy()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, true);
            if (key?.GetValue(LegacyAppName) == null) return;
            SetAutoStart(true);
            if (key.GetValue(AppName) != null) key.DeleteValue(LegacyAppName, false);
        }
        catch
        {
            // Kayıt defteri erişim hatalarını yut
        }
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, false);
            return key?.GetValue(AppName) != null;
        }
        catch
        {
            return false;
        }
    }

    public static void SetAutoStart(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegistryKey, true);
            if (key == null) return;

            if (enable)
            {
                var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrEmpty(exePath))
                {
                    key.SetValue(AppName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(AppName, false);
            }
        }
        catch
        {
            // Kayıt defteri erişim hatalarını yut
        }
    }
}
