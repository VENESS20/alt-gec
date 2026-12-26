using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Geciver.App.Services;

/// <summary>Uygulama simgesinin baskın rengini bulur; seçili kartın çerçevesi bu renge boyanır.</summary>
public static class SimgeRengi
{
    private const int Dilim = 24;
    private static readonly ConditionalWeakTable<ImageSource, object> Bellek = new();

    /// <summary>Simgenin baskın canlı rengi; simge yoksa veya gri/siyah-beyazsa null.</summary>
    public static Color? Bul(ImageSource? simge)
    {
        if (simge is not BitmapSource resim) return null;
        if (Bellek.TryGetValue(simge, out var kayit)) return kayit as Color?;
        Color? renk = null;
        try
        {
            var bgra = new FormatConvertedBitmap(resim, PixelFormats.Bgra32, null, 0);
            var pikseller = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
            bgra.CopyPixels(pikseller, bgra.PixelWidth * 4, 0);
            renk = Baskin(pikseller);
        }
        catch (Exception ex) when (ex is NotSupportedException or ArgumentException or OverflowException or System.Runtime.InteropServices.COMException)
        {
            // okunamayan simge: uygulamanın kendi vurgu rengi kullanılır
        }

        Bellek.AddOrUpdate(simge, (object?)renk ?? DBNull.Value);
        return renk;
    }

    /// <summary>Pikselleri renk tonuna göre dilimler, canlılığa göre tartar, en ağır dilimin ortalamasını verir.</summary>
    public static Color? Baskin(byte[] bgra)
    {
        var agirlik = new double[Dilim];
        var toplam = new double[Dilim, 3];
        var dolu = 0;
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            if (bgra[i + 3] < 128) continue;
            dolu++;
            double b = bgra[i], g = bgra[i + 1], r = bgra[i + 2];
            var enCok = Math.Max(r, Math.Max(g, b));
            var fark = enCok - Math.Min(r, Math.Min(g, b));
            if (enCok < 40 || fark / enCok < 0.2) continue;
            var ton = enCok == r ? (g - b) / fark : enCok == g ? 2 + (b - r) / fark : 4 + (r - g) / fark;
            var d = (int)((ton + 6) % 6 / 6 * Dilim) % Dilim;
            var a = fark / 255 * (enCok / 255);
            agirlik[d] += a;
            toplam[d, 0] += r * a;
            toplam[d, 1] += g * a;
            toplam[d, 2] += b * a;
        }

        var en = Array.IndexOf(agirlik, agirlik.Max());
        // Tek tük renkli piksel simgeyi renkli yapmaz.
        if (dolu == 0 || agirlik[en] < dolu * 0.02) return null;
        return Color.FromRgb(Ort(0), Ort(1), Ort(2));
        byte Ort(int kanal) => (byte)Math.Round(toplam[en, kanal] / agirlik[en]);
    }

    /// <summary>Rengi zeminde seçilecek kadar açar (koyu tema) ya da koyultur (açık tema).</summary>
    public static Color Okunur(Color renk, bool koyu)
    {
        for (var i = 0; i < 12; i++)
        {
            var p = Isik(renk);
            if (koyu ? p >= 0.24 : p <= 0.3) break;
            renk = koyu
                ? Color.FromRgb(Ac(renk.R), Ac(renk.G), Ac(renk.B))
                : Color.FromRgb((byte)(renk.R * 0.9), (byte)(renk.G * 0.9), (byte)(renk.B * 0.9));
        }

        return renk;
        static byte Ac(byte k) => (byte)(k + (255 - k) * 0.14);
    }

    public static double Isik(Color c)
    {
        return 0.2126 * Dogrusal(c.R) + 0.7152 * Dogrusal(c.G) + 0.0722 * Dogrusal(c.B);
        static double Dogrusal(byte k) { var v = k / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
    }
}
