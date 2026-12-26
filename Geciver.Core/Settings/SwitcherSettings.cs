using System.Text.Json;
using Geciver.Core.Windows;

namespace Geciver.Core.Settings;

/// <summary>Kullanıcı ayarları; bozuk/eksik dosyada çökmeden varsayılanlara döner.</summary>
public sealed class SwitcherSettings
{
    /// <summary>true: sistemin Alt-Tab'ı yerine geçer (düşük seviyeli klavye kancası). false: kanca kurulmaz.</summary>
    public bool ReplaceSystemAltTab { get; set; } = true;

    public bool IncludeMinimized { get; set; } = true;
    public bool AllMonitors { get; set; } = true;
    public bool ShowThumbnails { get; set; } = true;

    /// <summary>true: tam ekran bir uygulama (oyun) öndeyken Alt-Tab'a dokunulmaz, sistem kendi geçişini kullanır.</summary>
    public bool DisableWhenFullscreen { get; set; } = true;

    /// <summary>"dark", "light" veya "system".</summary>
    public string Theme { get; set; } = "dark";

    public bool StartWithWindows { get; set; }

    /// <summary>Listede gösterilmeyecek işlem adları (".exe" olmadan saklanır).</summary>
    public List<string> ExcludedProcesses { get; set; } = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Geciver", "settings.json");

    /// <summary>Uygulamanın eski adıyla (AltGeç) kaydedilmiş ayarların yeri.</summary>
    public static string LegacyPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AltGec", "settings.json");

    /// <summary>Yeni ayar dosyası yoksa eskisini kopyalar; eski dosyaya dokunmaz. Kopyaladıysa true.</summary>
    public static bool ImportLegacy(string legacyPath, string path)
    {
        try
        {
            if (File.Exists(path) || !File.Exists(legacyPath)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(legacyPath, path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false; // varsayılan ayarlarla devam
        }
    }

    public static SwitcherSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return new SwitcherSettings().Normalize();
            var loaded = JsonSerializer.Deserialize<SwitcherSettings>(File.ReadAllText(path), JsonOptions);
            return (loaded ?? new SwitcherSettings()).Normalize();
        }
        catch (Exception)
        {
            return new SwitcherSettings().Normalize();
        }
    }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(tmp, path, overwrite: true);
    }

    public SwitcherSettings Normalize()
    {
        Theme = (Theme ?? "dark").Trim().ToLowerInvariant();
        if (Theme is not ("dark" or "light" or "system")) Theme = "dark";

        ExcludedProcesses ??= new List<string>();
        ExcludedProcesses = ExcludedProcesses
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => WindowFilter.StripExe(p.Trim()))
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return this;
    }

    public SwitcherOptions ToOptions(int ownProcessId, int currentMonitorIndex = 0) => new()
    {
        IncludeMinimized = IncludeMinimized,
        AllMonitors = AllMonitors,
        CurrentMonitorIndex = currentMonitorIndex,
        ExcludedProcesses = ExcludedProcesses.ToArray(),
        OwnProcessId = ownProcessId,
    };
}
