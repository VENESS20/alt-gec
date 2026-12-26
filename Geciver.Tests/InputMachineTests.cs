using Geciver.Core.Input;
using Xunit;
using static Geciver.Core.Input.VirtualKeys;

namespace Geciver.Tests;

public class SwitcherInputMachineTests
{
    private static KeyEvent Dn(int vk) => new(vk, true);
    private static KeyEvent Up(int vk) => new(vk, false);

    /// <summary>Alt basılı + Tab ile geçişi açar.</summary>
    private static SwitcherInputMachine Opened()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        var r = m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.Open, r.Action);
        return m;
    }

    [Fact]
    public void Alt_Tab_acar_tabi_yutar_alt_birakilinca_onaylar()
    {
        var m = new SwitcherInputMachine();

        var altDown = m.Handle(Dn(LMenu));
        Assert.Equal(SwitcherAction.None, altDown.Action);
        Assert.False(altDown.Swallow);

        var open = m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.Open, open.Action);
        Assert.True(open.Swallow);
        Assert.False(open.Reverse);
        Assert.False(open.SameApp);
        Assert.True(m.IsActive);

        var tabUp = m.Handle(Up(Tab));
        Assert.Equal(SwitcherAction.None, tabUp.Action);
        Assert.True(tabUp.Swallow); // Tab'ın bırakılması da yutulur

        var altUp = m.Handle(Up(LMenu));
        Assert.Equal(SwitcherAction.Commit, altUp.Action);
        Assert.False(altUp.Swallow);          // Alt bırakılması sisteme gider
        Assert.True(altUp.SuppressMenuActivation);
        Assert.False(m.IsActive);
    }

    [Fact]
    public void Alt_olmadan_Tab_gecirilir()
    {
        var m = new SwitcherInputMachine();
        var r = m.Handle(Dn(Tab));
        Assert.Equal(InputResult.Pass, r);
        Assert.False(m.IsActive);
    }

    [Fact]
    public void Ctrl_Alt_Tab_ve_Win_Alt_Tab_gecirilir()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        m.Handle(Dn(LControl));
        Assert.Equal(InputResult.Pass, m.Handle(Dn(Tab)));
        m.Handle(Up(LControl));
        m.Handle(Dn(LWin));
        Assert.Equal(InputResult.Pass, m.Handle(Dn(Tab)));
        Assert.False(m.IsActive);
    }

    [Fact]
    public void Shift_Alt_Tab_ters_acar()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        m.Handle(Dn(LShift));
        var r = m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.Open, r.Action);
        Assert.True(r.Reverse);
    }

    [Fact]
    public void Acikken_Tab_ileri_Shift_Tab_geri_ve_tus_tekrari()
    {
        var m = Opened();
        m.Handle(Up(Tab));

        Assert.Equal(SwitcherAction.Next, m.Handle(Dn(Tab)).Action);
        Assert.Equal(SwitcherAction.Next, m.Handle(Dn(Tab)).Action); // basılı tutma (tekrar)
        m.Handle(Up(Tab));

        m.Handle(Dn(LShift));
        Assert.Equal(SwitcherAction.Previous, m.Handle(Dn(Tab)).Action);
        m.Handle(Up(Tab));
        m.Handle(Up(LShift));
        Assert.Equal(SwitcherAction.Next, m.Handle(Dn(Tab)).Action);
    }

    [Fact]
    public void Acikken_ok_tuslari_Enter_Delete_Backspace()
    {
        var m = Opened();
        Assert.Equal(SwitcherAction.Previous, m.Handle(Dn(Left)).Action);
        Assert.Equal(SwitcherAction.Next, m.Handle(Dn(Right)).Action);
        Assert.Equal(SwitcherAction.MoveUp, m.Handle(Dn(Up_)).Action);
        Assert.Equal(SwitcherAction.MoveDown, m.Handle(Dn(Down)).Action);
        Assert.Equal(SwitcherAction.CloseSelected, m.Handle(Dn(Delete)).Action);
        Assert.Equal(SwitcherAction.SearchBackspace, m.Handle(Dn(Back)).Action);

        foreach (var key in new[] { Left, Right, Up_, Down, Delete, Back })
            Assert.True(m.Handle(Dn(key)).Swallow);

        var enter = m.Handle(Dn(Enter));
        Assert.Equal(SwitcherAction.Commit, enter.Action);
        Assert.True(enter.Swallow);
        Assert.False(m.IsActive);
    }

    private const int Up_ = VirtualKeys.Up;

    [Fact]
    public void Escape_iptal_eder_ve_alt_birakilinca_menu_etkinlesmesi_bastirilir()
    {
        var m = Opened();
        var esc = m.Handle(Dn(Escape));
        Assert.Equal(SwitcherAction.Cancel, esc.Action);
        Assert.True(esc.Swallow);
        Assert.False(m.IsActive);

        Assert.True(m.Handle(Up(Escape)).Swallow);

        var altUp = m.Handle(Up(LMenu));
        Assert.Equal(SwitcherAction.None, altUp.Action); // onay YOK
        Assert.True(altUp.SuppressMenuActivation);
        Assert.False(altUp.Swallow);
    }

    [Fact]
    public void Arama_karakterleri_yutulur_ve_tus_kodu_dondurulur()
    {
        var m = Opened();
        var a = m.Handle(Dn(0x41));
        Assert.Equal(SwitcherAction.SearchChar, a.Action);
        Assert.Equal(0x41, a.VirtualKey);
        Assert.True(a.Swallow);

        Assert.Equal(SwitcherAction.SearchChar, m.Handle(Dn(0x35)).Action); // '5'
        Assert.Equal(SwitcherAction.SearchChar, m.Handle(Dn(Space)).Action);
    }

    [Fact]
    public void Acikken_Alt_F4_yutulur_diger_tuslar_gecer()
    {
        var m = Opened();
        var f4 = m.Handle(Dn(F4));
        Assert.Equal(SwitcherAction.None, f4.Action);
        Assert.True(f4.Swallow);

        Assert.Equal(InputResult.Pass, m.Handle(Dn(0x70))); // F1
    }

    [Fact]
    public void Devre_disiyken_hicbir_sey_yutulmaz()
    {
        var m = new SwitcherInputMachine { Enabled = false };
        m.Handle(Dn(LMenu));
        Assert.Equal(InputResult.Pass, m.Handle(Dn(Tab)));
        Assert.False(m.IsActive);
        Assert.Equal(InputResult.Pass, m.Handle(Up(Tab)));
    }

    [Fact]
    public void Ayni_uygulama_tusu_acar_ve_acikken_ilerletir()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        var open = m.Handle(Dn(Oem3));
        Assert.Equal(SwitcherAction.Open, open.Action);
        Assert.True(open.SameApp);
        Assert.False(open.Reverse);

        m.Handle(Up(Oem3));
        Assert.Equal(SwitcherAction.Next, m.Handle(Dn(Oem3)).Action);
    }

    [Fact]
    public void Ayni_uygulama_tusu_sifirsa_kapali()
    {
        var m = new SwitcherInputMachine { SameAppVirtualKey = 0 };
        m.Handle(Dn(LMenu));
        Assert.Equal(InputResult.Pass, m.Handle(Dn(Oem3)));
    }

    [Fact]
    public void Sol_ve_sag_Alt_birlikte_basiliysa_biri_birakilinca_onaylanmaz()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(LMenu));
        m.Handle(Dn(RMenu));
        m.Handle(Dn(Tab));
        Assert.True(m.IsActive);

        Assert.Equal(SwitcherAction.None, m.Handle(Up(LMenu)).Action);
        Assert.True(m.IsActive);

        Assert.Equal(SwitcherAction.Commit, m.Handle(Up(RMenu)).Action);
        Assert.False(m.IsActive);
    }

    [Fact]
    public void Reset_gecisi_kapatir()
    {
        var m = Opened();
        m.Reset();
        Assert.False(m.IsActive);
        // Reset sonrası Alt bırakılınca onay üretilmez
        Assert.NotEqual(SwitcherAction.Commit, m.Handle(Up(LMenu)).Action);
    }

    [Fact]
    public void Genel_Menu_ve_Shift_Control_kodlari_da_izlenir()
    {
        var m = new SwitcherInputMachine();
        m.Handle(Dn(Menu));   // genel Alt (0x12)
        m.Handle(Dn(Shift));  // genel Shift (0x10)
        var r = m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.Open, r.Action);
        Assert.True(r.Reverse);
    }

    [Fact]
    public void OpenGate_false_ise_Alt_Tab_sisteme_gecer_ve_yutulmaz()
    {
        var m = new SwitcherInputMachine { OpenGate = () => false };
        m.Handle(Dn(LMenu));

        var r = m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.None, r.Action);
        Assert.False(r.Swallow);
        Assert.False(m.IsActive);

        var up = m.Handle(Up(Tab));
        Assert.False(up.Swallow);
    }

    [Fact]
    public void OpenGate_true_veya_istisna_ise_normal_acilir()
    {
        var m = new SwitcherInputMachine { OpenGate = () => true };
        m.Handle(Dn(LMenu));
        Assert.Equal(SwitcherAction.Open, m.Handle(Dn(Tab)).Action);

        var m2 = new SwitcherInputMachine { OpenGate = () => throw new InvalidOperationException() };
        m2.Handle(Dn(LMenu));
        Assert.Equal(SwitcherAction.Open, m2.Handle(Dn(Tab)).Action);
    }

    [Fact]
    public void ResetAll_takili_degistiricileri_temizler()
    {
        var m = new SwitcherInputMachine();
        // Win+L oturum kilidi benzetimi: LWin basılır ama bırakma olayı kilit ekranında kaybolur
        m.Handle(Dn(LWin));
        m.ResetAll();

        m.Handle(Dn(LMenu));
        var open = m.Handle(Dn(Tab));
        Assert.Equal(SwitcherAction.Open, open.Action);
        Assert.True(m.IsActive);
    }

    [Fact]
    public void TryReactivate_Alt_basiliyken_yeniden_etkinlestirir_birakilinca_false_doner()
    {
        var m = Opened();
        var esc = m.Handle(Dn(Escape));
        Assert.Equal(SwitcherAction.Cancel, esc.Action);
        Assert.False(m.IsActive);

        // Esc yalnızca aramayı temizlediyse ve Alt hâlâ basılıysa yeniden etkinleşir
        Assert.True(m.TryReactivate());
        Assert.True(m.IsActive);
        Assert.Equal(SwitcherAction.Next, m.Handle(Dn(Tab)).Action);

        var commit = m.Handle(Up(LMenu));
        Assert.Equal(SwitcherAction.Commit, commit.Action);
        Assert.True(commit.SuppressMenuActivation);

        // Alt bırakıldıktan sonra TryReactivate false döner
        Assert.False(m.TryReactivate());
        Assert.False(m.IsActive);
    }

    [Fact]
    public void Turkce_OEM_harf_tuslari_arama_karakteri_olarak_yutulur()
    {
        var m = Opened();
        foreach (var vk in new[] { 0xBA, 0xBF, 0xDB, 0xDC, 0xDD, 0xDE })
        {
            var r = m.Handle(Dn(vk));
            Assert.Equal(SwitcherAction.SearchChar, r.Action);
            Assert.True(r.Swallow);
            Assert.Equal(vk, r.VirtualKey);
        }

        // SameAppVirtualKey (varsayılan Oem3 = 0xC0) arama karakteri değil gezinme olarak kalır
        Assert.Equal(SwitcherAction.Next, m.Handle(Dn(Oem3)).Action);
    }
}
