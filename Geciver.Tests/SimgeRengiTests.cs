using System.Windows.Media;
using Geciver.App.Services;
using Xunit;

namespace Geciver.Tests;

public class SimgeRengiTests
{
    private static byte[] Doldur(params (int Adet, byte R, byte G, byte B, byte A)[] renkler) =>
        renkler.SelectMany(r => Enumerable.Range(0, r.Adet).SelectMany(_ => new[] { r.B, r.G, r.R, r.A })).ToArray();

    [Fact]
    public void Baskin_renk_beyaz_ve_gri_piksellerden_etkilenmez()
    {
        var renk = SimgeRengi.Baskin(Doldur((600, 255, 255, 255, 255), (200, 120, 120, 120, 255), (200, 230, 40, 30, 255), (50, 30, 90, 220, 255)));
        Assert.Equal(Color.FromRgb(230, 40, 30), renk);
    }

    [Fact]
    public void Gri_veya_saydam_simgenin_rengi_yoktur()
    {
        Assert.Null(SimgeRengi.Baskin(Doldur((500, 200, 200, 200, 255), (2, 255, 0, 0, 255))));
        Assert.Null(SimgeRengi.Baskin(Doldur((500, 255, 0, 0, 10))));
        Assert.Null(SimgeRengi.Baskin(Array.Empty<byte>()));
        Assert.Null(SimgeRengi.Bul(null));
    }

    [Theory]
    [InlineData(10, 20, 90)]
    [InlineData(255, 230, 60)]
    public void Renk_iki_temada_da_secilir(byte r, byte g, byte b)
    {
        Assert.True(SimgeRengi.Isik(SimgeRengi.Okunur(Color.FromRgb(r, g, b), koyu: true)) >= 0.2);
        Assert.True(SimgeRengi.Isik(SimgeRengi.Okunur(Color.FromRgb(r, g, b), koyu: false)) <= 0.32);
    }
}
