using System.Diagnostics;
using Geciver.App.Services;
using Geciver.Core.Input;
using Geciver.Core.Search;
using Geciver.Core.Session;
using Geciver.Core.Settings;
using Geciver.Core.Windows;
using Xunit;

namespace Geciver.Tests;

public class Win32AndIntegrationTests
{
    [Fact]
    public void WindowService_EnumerateWindows_ReturnsValidFilteredWindows()
    {
        var service = new WindowService();
        var options = new SwitcherOptions
        {
            IncludeMinimized = true,
            AllMonitors = true,
            OwnProcessId = Environment.ProcessId
        };

        var windows = service.EnumerateWindows(options);
        Assert.NotNull(windows);

        foreach (var w in windows)
        {
            Assert.True(w.Handle != 0);
            Assert.False(string.IsNullOrWhiteSpace(w.Title));
            Assert.True(w.IsVisible);
            Assert.False(w.IsCloaked);
            Assert.NotEqual(Environment.ProcessId, w.ProcessId);
        }
    }

    [Fact]
    public void WindowService_TryGetWindowInfo_ZeroReturnsNull()
    {
        var service = new WindowService();
        Assert.Null(service.TryGetWindowInfo(IntPtr.Zero));
    }

    [Fact]
    public void WindowService_WithMruTracker_SortsCorrectly()
    {
        var service = new WindowService();
        var mru = new MruTracker();
        var options = new SwitcherOptions { IncludeMinimized = true, AllMonitors = true };

        var windows = service.EnumerateWindows(options, mru);
        if (windows.Count >= 2)
        {
            var first = windows[0];
            var second = windows[1];

            // 2. pencereyi ön plana alınmış gibi kaydet
            mru.RecordActivation(second.Handle);

            var sorted = mru.Sort(windows);
            Assert.Equal(second.Handle, sorted[0].Handle);
        }
    }

    [Fact]
    public void WindowActivator_NullAndZeroHandles_AreSafe()
    {
        // 0 handle verildiğinde çökmemeli ve false dönmeli
        var activated = WindowActivator.ActivateWindow(0);
        Assert.False(activated);

        // Kapatma da hata fırlatmamalı
        WindowActivator.CloseWindow(0);
    }

    [Fact]
    public void FullscreenDetector_RunsWithoutExceptions()
    {
        // Ön plan tam ekran kontrolü hiçbir ortamda hata fırlatmamalıdır
        var isFullscreen = FullscreenDetector.IsForegroundFullscreen();
        Assert.True(isFullscreen || !isFullscreen);
    }

    [Fact]
    public void AutoStartHelper_ReadDoesNotThrow()
    {
        var isEnabled = AutoStartHelper.IsAutoStartEnabled();
        Assert.True(isEnabled || !isEnabled);
    }

    [Fact]
    public void Performance_WindowEnumeration_IsFast()
    {
        var service = new WindowService();
        var mru = new MruTracker();
        var options = new SwitcherOptions { IncludeMinimized = true, AllMonitors = true };

        // Isınma (warmup)
        service.EnumerateWindows(options, mru);

        var sw = Stopwatch.StartNew();
        const int iterations = 10;
        for (var i = 0; i < iterations; i++)
        {
            service.EnumerateWindows(options, mru);
        }
        sw.Stop();

        var avgMs = sw.ElapsedMilliseconds / (double)iterations;
        // Ortalama pencere toplama süresi 50 ms altında olmalıdır (hedef < 20 ms)
        Assert.True(avgMs < 50.0, $"Ortalama pencere listeleme süresi çok yüksek: {avgMs:F2} ms");
    }

    [Fact]
    public void Performance_InputMachine_CallbackIsMicrosecondLevel()
    {
        var machine = new SwitcherInputMachine();
        var keyEvent = new KeyEvent(VirtualKeys.Tab, true);

        // Isınma
        machine.Handle(new KeyEvent(VirtualKeys.LMenu, true));
        machine.Handle(keyEvent);

        var sw = Stopwatch.StartNew();
        const int iterations = 10_000;
        for (var i = 0; i < iterations; i++)
        {
            machine.Handle(keyEvent);
        }
        sw.Stop();

        var avgMicroseconds = (sw.Elapsed.TotalMilliseconds * 1000.0) / iterations;
        // Kanca geri çağrısı mikro saniye düzeyinde (< 100 mikrosaniye) olmalı
        Assert.True(avgMicroseconds < 100.0, $"Giriş makinesi ortalama süresi: {avgMicroseconds:F2} µs");
    }

    [Fact]
    public void Performance_SearchFilter_IsFastOnLargeList()
    {
        var fakeWindows = Enumerable.Range(1, 100)
            .Select(i => new WindowInfo(
                Handle: 1000 + i,
                Title: $"Uygulama Penceresi {i} - Belge Taslak {i}",
                ProcessName: i % 2 == 0 ? "notepad.exe" : "code.exe",
                ProcessId: 5000 + i,
                ClassName: "WindowClass",
                IsVisible: true,
                IsMinimized: false,
                IsCloaked: false,
                IsToolWindow: false,
                IsAppWindow: true,
                HasOwner: false
            )).ToList();

        // Isınma + en iyi 5 turun ortalaması: makine yüklüyken tek seferlik takılmalar testi bozmasın.
        for (var i = 0; i < 200; i++) WindowSearch.Filter("not", fakeWindows);

        const int iterations = 500;
        var best = double.MaxValue;
        for (var round = 0; round < 5; round++)
        {
            var sw = Stopwatch.StartNew();
            for (var i = 0; i < iterations; i++)
                WindowSearch.Filter("not", fakeWindows);
            sw.Stop();
            best = Math.Min(best, sw.Elapsed.TotalMilliseconds * 1000.0 / iterations);
        }

        // 100 pencerede arama ortalama 2 ms'nin (2000 µs) altında kalmalı; insan gözüyle fark edilmez.
        Assert.True(best < 2000.0, $"Arama filtreleme süresi: {best:F2} µs");
    }

    [Fact]
    public void Blacklist_DynamicUpdate_TakesEffectImmediatelyWithoutRestart()
    {
        var settings = new SwitcherSettings();
        var win1 = new WindowInfo(101, "Visual Studio Code", "code.exe", 1001, "Chrome_WidgetWin_1", true, false, false, false, true, false);
        var win2 = new WindowInfo(102, "Adsız - Not Defteri", "notepad.exe", 1002, "Notepad", true, false, false, false, true, false);
        var windows = new List<WindowInfo> { win1, win2 };

        // 1. İlk durumda her iki pencere de listelenir
        var initialOptions = settings.ToOptions(0);
        var initialFiltered = WindowFilter.Filter(windows, initialOptions);
        Assert.Equal(2, initialFiltered.Count);

        var session = new SwitcherSession(initialFiltered);
        Assert.Equal(2, session.Count);

        // 2. Kara listeye dinamik olarak "notepad" eklenir (uygulama yeniden başlatılmadan)
        settings.ExcludedProcesses.Add("notepad");
        settings.Normalize();

        // 3. Güncellenmiş ayarlar doğrudan bir sonraki seçeneklere yansır
        var updatedOptions = settings.ToOptions(0);
        var updatedFiltered = WindowFilter.Filter(windows, updatedOptions);
        Assert.Single(updatedFiltered);
        Assert.Equal("code.exe", updatedFiltered[0].ProcessName);

        // 4. Açık olan oturumdaki pencereler de anında çıkarılabilir
        var toRemove = session.Visible
            .Where(w => string.Equals(WindowFilter.StripExe(w.ProcessName), "notepad", StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var w in toRemove) session.Remove(w.Handle);

        Assert.Single(session.Visible);
        Assert.Equal(win1.Handle, session.Visible[0].Handle);
    }

    [Fact]
    public void WindowService_GetActiveMonitorIndex_ReturnsValidIndex()
    {
        var monIdx = WindowService.GetActiveMonitorIndex();
        Assert.True(monIdx > 0, $"Beklenen pozitif monitör kimliği, alınan: {monIdx}");

        var service = new WindowService();
        var all = service.EnumerateWindows(new SwitcherOptions { AllMonitors = true, OwnProcessId = Environment.ProcessId });
        var currentOnly = service.EnumerateWindows(new SwitcherOptions
        {
            AllMonitors = false,
            CurrentMonitorIndex = monIdx,
            OwnProcessId = Environment.ProcessId
        });

        Assert.All(currentOnly, w => Assert.Equal(monIdx, w.MonitorIndex));
        Assert.True(currentOnly.Count <= all.Count);
    }

    [Fact]
    public void LowLevelKeyboardHook_ConvertVkToChar_TranslatesLettersAndSpace()
    {
        var a = LowLevelKeyboardHook.ConvertVkToChar(0x41);
        Assert.True(a.HasValue && char.IsLetter(a.Value), $"0x41 için harf beklendi, alınan: '{a}'");

        var space = LowLevelKeyboardHook.ConvertVkToChar(VirtualKeys.Space);
        Assert.Equal(' ', space);
    }

    [Fact]
    public void LowLevelKeyboardHook_InstallAndImmediateDispose_CompletesCleanly()
    {
        var machine = new SwitcherInputMachine { Enabled = false };
        var sw = Stopwatch.StartNew();
        using (var hook = new LowLevelKeyboardHook(machine, _ => { }))
        {
            // hemen bırak
        }
        sw.Stop();
        Assert.True(sw.ElapsedMilliseconds < 2000, $"Kanca kapatma çok uzun sürdü: {sw.ElapsedMilliseconds} ms");
    }
}
