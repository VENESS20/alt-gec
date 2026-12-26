using Geciver.Core.Session;
using Xunit;
using static Geciver.Tests.T;

namespace Geciver.Tests;

public class SwitcherSessionTests
{
    [Fact]
    public void Ilk_secim_bir_onceki_pencere()
    {
        Assert.Equal(1, new SwitcherSession(Many(5)).SelectedIndex);
        Assert.Equal(0, new SwitcherSession(Many(1)).SelectedIndex);
        Assert.Null(new SwitcherSession(Many(0)).Selected);
    }

    [Fact]
    public void Reverse_ile_son_pencere_secili()
    {
        var s = new SwitcherSession(Many(5), reverse: true);
        Assert.Equal(4, s.SelectedIndex);
        Assert.Equal(5, s.Selected!.Handle);
    }

    [Fact]
    public void Next_Previous_sarar()
    {
        var s = new SwitcherSession(Many(3)); // seçili 1
        s.Next();
        Assert.Equal(2, s.SelectedIndex);
        s.Next();
        Assert.Equal(0, s.SelectedIndex);
        s.Previous();
        Assert.Equal(2, s.SelectedIndex);
    }

    [Fact]
    public void Bos_listede_gezinme_cokmez()
    {
        var s = new SwitcherSession(Many(0));
        s.Next();
        s.Previous();
        s.MoveRow(1, 3);
        s.SelectIndex(5);
        Assert.Null(s.Selected);
        Assert.Null(s.RemoveSelected());
    }

    [Theory]
    [InlineData(4, 1, 1)]   // 7 öğe, 3 sütun: 4 aşağı → 7 yok → aynı sütunun ilk satırı (1)
    [InlineData(6, 1, 0)]
    [InlineData(0, 1, 3)]
    [InlineData(1, -1, 4)]  // yukarı taşınca son satırda 1+6=7 yok → 4
    [InlineData(0, -1, 6)]
    [InlineData(4, -1, 1)]
    public void MoveRow_izgarada_sarar(int start, int rows, int expected)
    {
        var s = new SwitcherSession(Many(7));
        s.SelectIndex(start);
        s.MoveRow(rows, 3);
        Assert.Equal(expected, s.SelectedIndex);
    }

    [Fact]
    public void Sorgu_filtreler_secimi_basa_alir_temizlenince_ilk_secime_doner()
    {
        var list = new[]
        {
            W(1, "Alfa", "a"), W(2, "Beta", "b"), W(3, "Gama", "g"), W(4, "Beta İki", "b2"),
        };
        var s = new SwitcherSession(list);
        Assert.Equal(1, s.SelectedIndex);

        s.SetQuery("beta");
        Assert.Equal(2, s.Count);
        Assert.Equal(0, s.SelectedIndex);
        Assert.Equal(2, s.Selected!.Handle);

        s.SetQuery("");
        Assert.Equal(4, s.Count);
        Assert.Equal(1, s.SelectedIndex);
    }

    [Fact]
    public void AppendChar_ve_Backspace()
    {
        var list = new[] { W(1, "Alfa", "a"), W(2, "Beta", "b") };
        var s = new SwitcherSession(list);
        s.AppendChar('b');
        s.AppendChar('e');
        Assert.Equal("be", s.Query);
        Assert.Equal(1, s.Count);
        s.Backspace();
        s.Backspace();
        s.Backspace(); // boşken zararsız
        Assert.Equal("", s.Query);
        Assert.Equal(2, s.Count);
    }

    [Fact]
    public void RemoveSelected_secimi_sinirda_tutar()
    {
        var s = new SwitcherSession(Many(3));
        s.SelectIndex(2);
        var removed = s.RemoveSelected();
        Assert.Equal(3, removed!.Handle);
        Assert.Equal(2, s.Count);
        Assert.Equal(1, s.SelectedIndex);
        Assert.Equal(2, s.Selected!.Handle);
    }

    [Fact]
    public void Remove_secimden_onceki_pencere_secimi_kaydirir()
    {
        var s = new SwitcherSession(Many(4));
        s.SelectIndex(2); // handle 3
        s.Remove(1);      // önceki bir pencere kapandı
        Assert.Equal(3, s.Selected!.Handle);
        Assert.Equal(1, s.SelectedIndex);
    }

    [Fact]
    public void Remove_bilinmeyen_handle_zararsiz()
    {
        var s = new SwitcherSession(Many(3));
        s.Remove(999);
        Assert.Equal(3, s.Count);
    }

    [Fact]
    public void Remove_sorgu_filtresindeyken_tum_listeden_de_cikarir()
    {
        var list = new[] { W(1, "Beta bir", "x"), W(2, "Beta iki", "y"), W(3, "Gama", "z") };
        var s = new SwitcherSession(list);
        s.SetQuery("beta");
        s.Remove(1);
        s.SetQuery("");
        Assert.Equal(new long[] { 2, 3 }, s.Visible.Select(w => w.Handle).ToArray());
    }

    [Fact]
    public void Changed_olayi_tetiklenir()
    {
        var s = new SwitcherSession(Many(3));
        var n = 0;
        s.Changed += (_, _) => n++;
        s.Next();
        s.Previous();
        s.SetQuery("x");
        Assert.Equal(3, n);
    }
}

public class GridLayoutTests
{
    [Fact]
    public void Tek_pencere_en_buyuk_kart()
    {
        var r = GridLayout.Compute(1, 1920, 1080);
        Assert.Equal(1, r.Columns);
        Assert.Equal(1, r.Rows);
        Assert.Equal(320, r.CardWidth, 6);
        Assert.False(r.NeedsScroll);
    }

    [Fact]
    public void Dort_pencere_genis_alanda_tek_satira_dizilir()
    {
        var r = GridLayout.Compute(4, 1920, 1080);
        Assert.Equal(4, r.Columns);
        Assert.Equal(1, r.Rows);
        Assert.Equal(320, r.CardWidth, 6);
        Assert.Equal(320 / 1.6 + 40, r.CardHeight, 6);
    }

    [Fact]
    public void Sigan_yerlesim_alana_tasmaz_ve_tum_kartlari_kapsar()
    {
        foreach (var count in new[] { 1, 2, 3, 5, 8, 13, 21, 30 })
        {
            var r = GridLayout.Compute(count, 1200, 700);
            Assert.True(r.Columns * r.Rows >= count, $"count={count}");
            if (!r.NeedsScroll)
            {
                var totalH = r.Rows * r.CardHeight + r.Gap * (r.Rows + 1);
                var totalW = r.Columns * r.CardWidth + r.Gap * (r.Columns + 1);
                Assert.True(totalH <= 700 + 1e-9, $"count={count} h={totalH}");
                Assert.True(totalW <= 1200 + 1e-9, $"count={count} w={totalW}");
            }
        }
    }

    [Fact]
    public void Cok_pencere_kucuk_alanda_kaydirma_ister_ve_en_az_kart_boyutunu_korur()
    {
        var r = GridLayout.Compute(100, 800, 600);
        Assert.True(r.NeedsScroll);
        Assert.Equal(4, r.Columns);
        Assert.Equal(180, r.CardWidth, 6);
        Assert.True(r.CardWidth >= 160);
    }

    [Fact]
    public void Sifir_pencere_cokmez()
    {
        var r = GridLayout.Compute(0, 800, 600);
        Assert.Equal(0, r.Rows);
    }

    [Fact]
    public void Dar_alanda_en_az_bir_sutun()
    {
        var r = GridLayout.Compute(5, 100, 600);
        Assert.Equal(1, r.Columns);
        Assert.True(r.NeedsScroll);
        Assert.True(r.CardWidth >= 160);
    }
}
