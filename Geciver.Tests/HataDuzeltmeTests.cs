using System.Windows;
using System.Windows.Interop;
using Geciver.App.Interop;
using Geciver.App.Services;
using Geciver.App.Views;
using Geciver.Core.Input;
using Geciver.Core.Session;
using Geciver.Core.Settings;
using Geciver.Core.Windows;
using Xunit;
using static Geciver.Core.Input.VirtualKeys;
using static Geciver.Tests.T;

namespace Geciver.Tests;

/// <summary>Kullanımda çıkan hataların geri gelmesini engelleyen testler.</summary>
public class HataDuzeltmeTests
{
    private static KeyEvent Dn(int vk) => new(vk, true);
    private static KeyEvent Up(int vk) => new(vk, false);

    [Fact]
    public void Eski_gecisin_kapanisi_hizla_acilan_yeni_gecisi_sifirlamaz()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        var ilk = m.Handle(Dn(Tab));
        m.Handle(Up(Tab));
        m.Handle(Up(LMenu));
        m.Handle(Dn(LMenu));
        var ikinci = m.Handle(Dn(Tab));

        m.Reset(ilk.SessionId); // arayüz ilk geçişi ancak şimdi kapatabildi

        Assert.NotEqual(ilk.SessionId, ikinci.SessionId);
        Assert.True(m.IsActive);
        Assert.Equal(SwitcherAction.Commit, m.Handle(Up(LMenu)).Action);
    }

    [Theory]
    [InlineData(Escape)]
    [InlineData(Enter)]
    public void Kapatan_tus_basili_kalirsa_tekrarlari_sisteme_sizmaz(int vk)
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        var open = m.Handle(Dn(Tab));
        m.Handle(Up(Tab));
        m.Handle(Dn(vk));
        m.Reset(open.SessionId);

        Assert.True(m.Handle(Dn(vk)).Swallow);
        Assert.True(m.Handle(Up(vk)).Swallow);
        Assert.False(m.Handle(Dn(vk)).Swallow); // yeni basış uygulamaya gider
    }

    [Fact]
    public void Birakildigi_gorulmeyen_Alt_esitlenince_Tab_gecisi_acmaz()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu)); // bırakma olayı yönetici penceresinde kayboldu
        Assert.Equal(SwitcherAction.None, m.SyncModifiers(false, false, false, false, false, false, false, false).Action);
        Assert.Equal(InputResult.Pass, m.Handle(Dn(Tab)));
    }

    [Fact]
    public void Acik_gecisin_Alti_birakilmissa_esitleme_iptal_uretir()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.None, m.SyncModifiers(true, false, false, false, false, false, false, false).Action);
        Assert.True(m.IsActive);
        Assert.Equal(SwitcherAction.Cancel, m.SyncModifiers(false, false, false, false, false, false, false, false).Action);
        Assert.False(m.IsActive);
    }

    [Fact]
    public void Sayisal_tus_takimi_aramaya_yazar()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.SearchChar, m.Handle(Dn(0x65)).Action);
        Assert.Equal('5', LowLevelKeyboardHook.ConvertVkToChar(0x65));
    }

    [Fact]
    public void On_plandaki_pencere_listede_yoksa_en_son_kullanilan_secilir()
    {
        Assert.Equal(1, new SwitcherSession(Many(3)).SelectedIndex);
        Assert.Equal(0, new SwitcherSession(Many(3), firstIsCurrent: false).SelectedIndex);
        Assert.Equal(2, new SwitcherSession(Many(3), reverse: true, firstIsCurrent: false).SelectedIndex);
    }

    [Fact]
    public void Kosulla_cikarma_aramada_gorunmeyenleri_de_cikarir()
    {
        var s = new SwitcherSession(new[] { W(1, "Rapor", "word"), W(2, "Mektup", "word"), W(3, "Liste", "excel") });
        s.SetQuery("rapor");
        s.RemoveWhere(w => w.ProcessName == "word");
        s.SetQuery("");
        Assert.Equal(new long[] { 3 }, s.Visible.Select(w => w.Handle));
    }

    [Theory]
    [InlineData(true, true, true, false)]   // ekranı kaplamış normal pencere (görev çubuksuz monitör)
    [InlineData(true, false, false, true)]  // çerçevesiz oyun
    [InlineData(true, true, false, true)]   // ekranı kaplamış ama başlıksız oyun
    [InlineData(false, false, true, false)]
    public void Tam_ekran_kurali(bool covers, bool maximized, bool caption, bool expected) =>
        Assert.Equal(expected, FullscreenRule.IsFullscreen(covers, maximized, caption));

    [Fact]
    public void Suzulen_liste_canli_pencerelerin_kullanim_sirasini_unutturmaz()
    {
        Sta(() =>
        {
            var canli = new WindowInteropHelper(new Window()).EnsureHandle().ToInt64();
            var mru = new MruTracker();
            mru.RecordActivation(canli);
            mru.RecordActivation(0x7FFFFFF1); // var olmayan pencere
            // Kendi sürecimizin penceresi süzülür ama hâlâ yaşıyor.
            new WindowService().EnumerateWindows(new SwitcherOptions { OwnProcessId = Environment.ProcessId }, mru);
            Assert.Equal(new[] { canli }, mru.Order);
        });
    }

    [Fact]
    public void Iletisim_kutusu_ondeyken_sahibi_gecerli_pencere_sayilir()
    {
        Sta(() =>
        {
            var sahip = new Window();
            var sahipHwnd = new WindowInteropHelper(sahip).EnsureHandle();
            var kutu = new Window();
            var yardimci = new WindowInteropHelper(kutu) { Owner = sahipHwnd };
            var kutuHwnd = yardimci.EnsureHandle();

            var mru = new MruTracker();
            mru.RecordActivation(5);
            ForegroundTracker.Record(mru, kutuHwnd);
            Assert.Equal(new[] { kutuHwnd.ToInt64(), sahipHwnd.ToInt64(), 5 }, mru.Order);
            Assert.True(ForegroundTracker.IsCurrent(W(sahipHwnd.ToInt64()), kutuHwnd));
            Assert.False(ForegroundTracker.IsCurrent(W(5), kutuHwnd));
        });
    }

    [Fact]
    public void Gecis_penceresi_disaridan_kapatilinca_yok_olmaz()
    {
        Sta(() =>
        {
            if (Application.ResourceAssembly == null) Application.ResourceAssembly = typeof(SwitcherWindow).Assembly;
            var w = new SwitcherWindow(new WindowService(), new SwitcherSettings());
            var hwnd = new WindowInteropHelper(w).Handle;
            w.Close(); // Alt+F4 aynı yoldan gelir
            Assert.True(NativeMethods.IsWindow(hwnd));
            w.CloseForExit();
            Assert.False(NativeMethods.IsWindow(hwnd));
        });
    }

    [Fact]
    public void Eski_addaki_ayarlar_bir_kez_kopyalanir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "GeciverTests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var eski = Path.Combine(dir, "eski", "settings.json");
            var yeni = Path.Combine(dir, "yeni", "settings.json");
            Assert.False(SwitcherSettings.ImportLegacy(eski, yeni));

            new SwitcherSettings { ShowThumbnails = false }.Save(eski);
            Assert.True(SwitcherSettings.ImportLegacy(eski, yeni));
            Assert.False(SwitcherSettings.Load(yeni).ShowThumbnails);
            Assert.True(File.Exists(eski));
            Assert.False(SwitcherSettings.ImportLegacy(eski, yeni)); // var olan ayarın üstüne yazmaz
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void Sta(Action body)
    {
        Exception? hata = null;
        var t = new Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { hata = ex; }
            finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (hata != null) throw new Xunit.Sdk.XunitException(hata.ToString());
    }
}
