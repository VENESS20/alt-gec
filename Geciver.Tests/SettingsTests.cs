using Geciver.Core.Settings;
using Xunit;

namespace Geciver.Tests;

public class SwitcherSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "GeciverTests-" + Guid.NewGuid().ToString("N"));

    public SwitcherSettingsTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* en iyi çaba */ }
    }

    [Fact]
    public void Dosya_yoksa_varsayilanlar()
    {
        var s = SwitcherSettings.Load(Path.Combine(_dir, "yok.json"));
        Assert.True(s.ReplaceSystemAltTab);
        Assert.True(s.IncludeMinimized);
        Assert.True(s.AllMonitors);
        Assert.True(s.ShowThumbnails);
        Assert.True(s.DisableWhenFullscreen);
        Assert.Equal("dark", s.Theme);
        Assert.False(s.StartWithWindows);
        Assert.Empty(s.ExcludedProcesses);
    }

    [Fact]
    public void Yaz_oku_gidis_donus()
    {
        var path = Path.Combine(_dir, "alt", "settings.json");
        new SwitcherSettings
        {
            ReplaceSystemAltTab = false,
            IncludeMinimized = false,
            AllMonitors = false,
            ShowThumbnails = false,
            DisableWhenFullscreen = false,
            Theme = "light",
            StartWithWindows = true,
            ExcludedProcesses = new List<string> { "spotify", "Teams" },
        }.Save(path);

        var s = SwitcherSettings.Load(path);
        Assert.False(s.ReplaceSystemAltTab);
        Assert.False(s.IncludeMinimized);
        Assert.False(s.AllMonitors);
        Assert.False(s.ShowThumbnails);
        Assert.False(s.DisableWhenFullscreen);
        Assert.Equal("light", s.Theme);
        Assert.True(s.StartWithWindows);
        Assert.Equal(new[] { "spotify", "Teams" }, s.ExcludedProcesses.ToArray());
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Theory]
    [InlineData("{ bozuk")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[1]")]
    [InlineData("{\"Theme\": 5}")]
    public void Bozuk_dosyada_varsayilana_doner(string content)
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, content);
        var s = SwitcherSettings.Load(path);
        Assert.True(s.ReplaceSystemAltTab);
        Assert.Equal("dark", s.Theme);
    }

    [Fact]
    public void Gecersiz_degerler_duzeltilir()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path,
            "{ \"Theme\": \"mor\", \"ExcludedProcesses\": [\" Spotify.exe \", \"spotify\", \"\", \"  \", \"Teams\"] }");
        var s = SwitcherSettings.Load(path);
        Assert.Equal("dark", s.Theme);
        Assert.Equal(new[] { "Spotify", "Teams" }, s.ExcludedProcesses.ToArray());
    }

    [Fact]
    public void Null_dislanan_liste_bos_listeye_doner()
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"ExcludedProcesses\": null }");
        Assert.Empty(SwitcherSettings.Load(path).ExcludedProcesses);
    }

    [Fact]
    public void ToOptions_alanlari_aktarir()
    {
        var s = new SwitcherSettings
        {
            IncludeMinimized = false,
            AllMonitors = false,
            ExcludedProcesses = new List<string> { "teams" },
        };
        var o = s.ToOptions(ownProcessId: 77, currentMonitorIndex: 2);
        Assert.False(o.IncludeMinimized);
        Assert.False(o.AllMonitors);
        Assert.Equal(2, o.CurrentMonitorIndex);
        Assert.Equal(77, o.OwnProcessId);
        Assert.Contains("teams", o.ExcludedProcesses);
    }
}
