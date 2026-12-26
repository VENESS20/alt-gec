using Geciver.Core.Search;
using Xunit;
using static Geciver.Tests.T;

namespace Geciver.Tests;

public class TextFoldTests
{
    [Theory]
    [InlineData("İstanbul", "istanbul")]
    [InlineData("ISPARTA", "isparta")]
    [InlineData("ışık", "isik")]
    [InlineData("ŞİŞE", "sise")]
    [InlineData("Çalışma Öğrenci Ğ Ü", "calisma ogrenci g u")]
    [InlineData("", "")]
    public void Fold(string input, string expected) => Assert.Equal(expected, TextFold.Fold(input));

    [Fact]
    public void Fold_null_bos_doner() => Assert.Equal("", TextFold.Fold(null));
}

public class WindowSearchTests
{
    [Fact]
    public void Bos_sorgu_sifir_puan_ve_listeyi_aynen_dondurur()
    {
        var list = Many(3);
        Assert.Equal(0, WindowSearch.Score("", list[0]));
        Assert.Equal(0, WindowSearch.Score("   ", list[0]));
        Assert.Same(list, WindowSearch.Filter("  ", list));
    }

    [Fact]
    public void Puanlama_islem_oneki_baslik_sozcuk_oneki_icerir()
    {
        Assert.Equal(0, WindowSearch.Score("chr", W(title: "Haberler - Google", proc: "chrome")));
        Assert.Equal(1, WindowSearch.Score("chr", W(title: "Chrome indirme", proc: "firefox")));
        Assert.Equal(2, WindowSearch.Score("chr", W(title: "Archrome", proc: "x")));
        Assert.Null(WindowSearch.Score("chr", W(title: "Not Defteri", proc: "notepad")));
    }

    [Fact]
    public void Tum_sozcukler_eslesmeli_puanlar_toplanir()
    {
        var w = W(title: "not defteri", proc: "notepad");
        Assert.Equal(1, WindowSearch.Score("def not", w)); // def:1 (başlık sözcüğü), not:0 (işlem öneki)
        Assert.Null(WindowSearch.Score("not zzz", w));
    }

    [Fact]
    public void Turkce_harfler_ascii_ile_bulunur_ve_exe_yok_sayilir()
    {
        Assert.NotNull(WindowSearch.Score("calisma", W(title: "Çalışma Notları", proc: "word")));
        Assert.NotNull(WindowSearch.Score("ISTANBUL", W(title: "istanbul haritası", proc: "maps")));
        Assert.Equal(0, WindowSearch.Score("code", W(title: "x", proc: "Code.exe")));
        Assert.Null(WindowSearch.Score("exe", W(title: "x", proc: "Code.exe")));
    }

    [Fact]
    public void Filter_puana_gore_siralar_esit_puanda_sirayi_korur()
    {
        var w3 = W(3, "Archrome", "x");
        var w2 = W(2, "Chrome indirme", "firefox");
        var w1 = W(1, "Haberler - Google Chrome", "chrome");
        var w4 = W(4, "Chrome başka", "edge"); // w2 ile aynı puan (1)
        var result = WindowSearch.Filter("chr", new[] { w3, w2, w4, w1 });
        Assert.Equal(new long[] { 1, 2, 4, 3 }, result.Select(w => w.Handle).ToArray());
    }

    [Fact]
    public void Filter_eslesmeyenleri_eler()
    {
        var list = new[] { W(1, "Alfa", "a"), W(2, "Beta", "b") };
        var result = WindowSearch.Filter("bet", list);
        Assert.Single(result);
        Assert.Equal(2, result[0].Handle);
        Assert.Empty(WindowSearch.Filter("yok", list));
    }
}
