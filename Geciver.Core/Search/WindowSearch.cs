using System.Text;
using Geciver.Core.Windows;

namespace Geciver.Core.Search;

public static class TextFold
{
    /// <summary>Küçük harfe çevirir ve Türkçe harfleri ASCII karşılığına indirger (İ/I/ı→i, ş→s, ğ→g, ü→u, ö→o, ç→c).</summary>
    public static string Fold(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text) sb.Append(FoldChar(ch));
        return sb.ToString();
    }

    private static char FoldChar(char ch) => ch switch
    {
        'İ' or 'I' or 'ı' or 'i' => 'i',
        'Ş' or 'ş' => 's',
        'Ğ' or 'ğ' => 'g',
        'Ü' or 'ü' => 'u',
        'Ö' or 'ö' => 'o',
        'Ç' or 'ç' => 'c',
        _ => char.ToLowerInvariant(ch),
    };
}

public static class WindowSearch
{
    private static readonly char[] WordSeparators = { ' ', '-', '_', '.', '/', '\\', '|', ':', '—', '–', '(', ')', '[', ']' };

    /// <summary>
    /// Sorgudaki her sözcük başlıkta veya işlem adında geçmelidir. Düşük puan = daha iyi:
    /// 0 işlem adı o sözcükle başlar, 1 başlıktaki bir sözcük onunla başlar, 2 yalnız içinde geçer. Eşleşmezse null.
    /// Boş sorgu 0 döner.
    /// </summary>
    public static int? Score(string? query, WindowInfo window)
    {
        var tokens = Tokenize(query);
        if (tokens.Length == 0) return 0;

        var title = TextFold.Fold(window.Title);
        var proc = TextFold.Fold(WindowFilter.StripExe(window.ProcessName));
        var titleWords = title.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);

        var total = 0;
        foreach (var token in tokens)
        {
            int s;
            if (proc.StartsWith(token, StringComparison.Ordinal)) s = 0;
            else if (titleWords.Any(w => w.StartsWith(token, StringComparison.Ordinal))) s = 1;
            else if (title.Contains(token, StringComparison.Ordinal) || proc.Contains(token, StringComparison.Ordinal)) s = 2;
            else return null;
            total += s;
        }
        return total;
    }

    /// <summary>Eşleşenleri puana göre sıralar (eşit puanda özgün sıra korunur). Boş sorguda listeyi olduğu gibi döndürür.</summary>
    public static IReadOnlyList<WindowInfo> Filter(string? query, IReadOnlyList<WindowInfo> windows)
    {
        if (Tokenize(query).Length == 0) return windows;

        return windows
            .Select((w, i) => (w, i, score: Score(query, w)))
            .Where(t => t.score.HasValue)
            .OrderBy(t => t.score!.Value)
            .ThenBy(t => t.i)
            .Select(t => t.w)
            .ToList();
    }

    private static string[] Tokenize(string? query) =>
        TextFold.Fold(query).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
