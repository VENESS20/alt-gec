namespace Geciver.Core.Session;

public sealed record GridLayoutResult(int Columns, int Rows, double CardWidth, double CardHeight, double Gap, bool NeedsScroll);

/// <summary>Pencere kartlarının ızgara yerleşimi (saf matematik). Kart yüksekliği = genişlik / aspect + captionHeight.</summary>
public static class GridLayout
{
    public static GridLayoutResult Compute(
        int count,
        double availableWidth,
        double availableHeight,
        double aspect = 1.6,
        double minCardWidth = 160,
        double maxCardWidth = 320,
        double gap = 16,
        double captionHeight = 40)
    {
        if (count <= 0) return new GridLayoutResult(1, 0, minCardWidth, minCardWidth / aspect + captionHeight, gap, false);

        GridLayoutResult? best = null;
        for (var cols = 1; cols <= count; cols++)
        {
            var w = Math.Min(maxCardWidth, (availableWidth - gap * (cols + 1)) / cols);
            if (w < minCardWidth) continue;

            var h = w / aspect + captionHeight;
            var rows = (count + cols - 1) / cols;
            var need = rows * h + gap * (rows + 1);
            if (need > availableHeight) continue;

            // Eşit kart boyutunda daha çok sütun (daha az satır) tercih edilir.
            if (best is null || w >= best.CardWidth) best = new GridLayoutResult(cols, rows, w, h, gap, false);
        }

        if (best is not null) return best;

        // Sığmıyor: en az kart genişliğiyle olabilecek en çok sütun, dikey kaydırma.
        var fallbackCols = (int)Math.Floor((availableWidth - gap) / (minCardWidth + gap));
        fallbackCols = Math.Clamp(fallbackCols, 1, count);
        var fw = Math.Max(minCardWidth, Math.Min(maxCardWidth, (availableWidth - gap * (fallbackCols + 1)) / fallbackCols));
        var fh = fw / aspect + captionHeight;
        return new GridLayoutResult(fallbackCols, (count + fallbackCols - 1) / fallbackCols, fw, fh, gap, true);
    }
}
