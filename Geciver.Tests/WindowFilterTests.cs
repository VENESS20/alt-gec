using Geciver.Core.Windows;
using Xunit;
using static Geciver.Tests.T;

namespace Geciver.Tests;

public class WindowFilterTests
{
    private static readonly SwitcherOptions Default = new();

    [Fact]
    public void Normal_pencere_listelenir() => Assert.True(WindowFilter.ShouldList(W(), Default));

    [Fact]
    public void Gorunmez_gizlenmis_ve_basliksiz_pencere_listelenmez()
    {
        Assert.False(WindowFilter.ShouldList(W(visible: false), Default));
        Assert.False(WindowFilter.ShouldList(W(cloaked: true), Default));
        Assert.False(WindowFilter.ShouldList(W(title: ""), Default));
        Assert.False(WindowFilter.ShouldList(W(title: "   "), Default));
    }

    [Fact]
    public void Arac_penceresi_ve_sahipli_pencere_listelenmez_ama_AppWindow_istisna()
    {
        Assert.False(WindowFilter.ShouldList(W(tool: true), Default));
        Assert.False(WindowFilter.ShouldList(W(owner: true), Default));
        Assert.True(WindowFilter.ShouldList(W(tool: true, app: true), Default));
        Assert.True(WindowFilter.ShouldList(W(owner: true, app: true), Default));
    }

    [Fact]
    public void Kabuk_pencereleri_listelenmez()
    {
        foreach (var cls in new[] { "Progman", "WorkerW", "Shell_TrayWnd", "shell_secondarytraywnd" })
            Assert.False(WindowFilter.ShouldList(W(title: "Program Manager", cls: cls), Default), cls);
    }

    [Fact]
    public void Kendi_islemi_listelenmez_ama_sifirsa_kontrol_edilmez()
    {
        Assert.False(WindowFilter.ShouldList(W(pid: 42), new SwitcherOptions { OwnProcessId = 42 }));
        Assert.True(WindowFilter.ShouldList(W(pid: 42), new SwitcherOptions { OwnProcessId = 0 }));
    }

    [Fact]
    public void Dislanan_islemler_buyuk_kucuk_harf_ve_exe_yok_sayilarak_elenir()
    {
        var opts = new SwitcherOptions { ExcludedProcesses = new[] { "NotePad.exe" } };
        Assert.False(WindowFilter.ShouldList(W(proc: "notepad"), opts));
        Assert.False(WindowFilter.ShouldList(W(proc: "NOTEPAD.EXE"), opts));
        Assert.True(WindowFilter.ShouldList(W(proc: "calc"), opts));
    }

    [Fact]
    public void Kucultulmus_pencere_secenege_bagli()
    {
        var w = W(min: true);
        Assert.True(WindowFilter.ShouldList(w, new SwitcherOptions { IncludeMinimized = true }));
        Assert.False(WindowFilter.ShouldList(w, new SwitcherOptions { IncludeMinimized = false }));
    }

    [Fact]
    public void Monitor_secenegi()
    {
        var onSecond = W(mon: 1);
        Assert.True(WindowFilter.ShouldList(onSecond, new SwitcherOptions { AllMonitors = true, CurrentMonitorIndex = 0 }));
        Assert.False(WindowFilter.ShouldList(onSecond, new SwitcherOptions { AllMonitors = false, CurrentMonitorIndex = 0 }));
        Assert.True(WindowFilter.ShouldList(onSecond, new SwitcherOptions { AllMonitors = false, CurrentMonitorIndex = 1 }));
    }

    [Fact]
    public void Filter_sirayi_korur()
    {
        var list = new[] { W(3, "C"), W(1, "A", visible: false), W(2, "B") };
        var result = WindowFilter.Filter(list, Default);
        Assert.Equal(new long[] { 3, 2 }, result.Select(w => w.Handle).ToArray());
    }

    [Fact]
    public void SameProcess_yalniz_ayni_islemi_dondurur()
    {
        var list = new[] { W(1, pid: 10), W(2, pid: 20), W(3, pid: 10) };
        Assert.Equal(new long[] { 1, 3 }, WindowFilter.SameProcess(list, 10).Select(w => w.Handle).ToArray());
    }

    [Theory]
    [InlineData("Code.exe", "Code")]
    [InlineData("code.EXE", "code")]
    [InlineData("code", "code")]
    public void StripExe(string input, string expected) => Assert.Equal(expected, WindowFilter.StripExe(input));
}

public class MruTrackerTests
{
    [Fact]
    public void Son_etkinlesen_basa_gelir_ve_tekrar_olmaz()
    {
        var m = new MruTracker();
        m.RecordActivation(1);
        m.RecordActivation(2);
        m.RecordActivation(3);
        m.RecordActivation(1);
        Assert.Equal(new long[] { 1, 3, 2 }, m.Order.ToArray());
    }

    [Fact]
    public void Sifir_tutamak_yoksayilir()
    {
        var m = new MruTracker();
        m.RecordActivation(0);
        Assert.Empty(m.Order);
    }

    [Fact]
    public void Kapasite_asilinca_en_eskiler_dusulur()
    {
        var m = new MruTracker(3);
        for (var i = 1; i <= 5; i++) m.RecordActivation(i);
        Assert.Equal(new long[] { 5, 4, 3 }, m.Order.ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => new MruTracker(0));
    }

    [Fact]
    public void Sort_MRU_sirasi_sonra_hic_gorulmeyenler_ozgun_sirayla()
    {
        var m = new MruTracker();
        m.RecordActivation(30);
        m.RecordActivation(20); // sıra: 20, 30
        var windows = new[] { W(10), W(20), W(30), W(40) }; // z-sırası: 10,20,30,40
        var sorted = m.Sort(windows).Select(w => w.Handle).ToArray();
        Assert.Equal(new long[] { 20, 30, 10, 40 }, sorted);
    }

    [Fact]
    public void Remove_ve_Prune()
    {
        var m = new MruTracker();
        foreach (var h in new long[] { 1, 2, 3, 4 }) m.RecordActivation(h);
        m.Remove(3);
        Assert.Equal(new long[] { 4, 2, 1 }, m.Order.ToArray());
        m.Prune(new long[] { 1, 4 });
        Assert.Equal(new long[] { 4, 1 }, m.Order.ToArray());
    }
}
