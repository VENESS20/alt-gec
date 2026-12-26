using Geciver.Core.Search;
using Geciver.Core.Windows;

namespace Geciver.Core.Session;

/// <summary>
/// Açık geçiş penceresinin durumu: görünen liste, seçili öğe, arama. Alt-Tab davranışı: ilk seçim "bir önceki" pencere
/// (dizin 1); Shift ile açılırsa sonuncu. Arayüzden bağımsızdır, tek iş parçacığında kullanılır.
/// </summary>
public sealed class SwitcherSession
{
    private readonly List<WindowInfo> _all;
    private List<WindowInfo> _visible;

    public SwitcherSession(IEnumerable<WindowInfo> windowsInMruOrder, bool reverse = false)
    {
        _all = windowsInMruOrder.ToList();
        _visible = new List<WindowInfo>(_all);
        Reverse = reverse;
        SelectedIndex = InitialIndex();
    }

    public bool Reverse { get; }
    public string Query { get; private set; } = string.Empty;
    public IReadOnlyList<WindowInfo> Visible => _visible;
    public int Count => _visible.Count;
    public int SelectedIndex { get; private set; }

    public WindowInfo? Selected =>
        SelectedIndex >= 0 && SelectedIndex < _visible.Count ? _visible[SelectedIndex] : null;

    public event EventHandler? Changed;

    public void Next()
    {
        if (_visible.Count == 0) return;
        SelectedIndex = (SelectedIndex + 1) % _visible.Count;
        RaiseChanged();
    }

    public void Previous()
    {
        if (_visible.Count == 0) return;
        SelectedIndex = (SelectedIndex - 1 + _visible.Count) % _visible.Count;
        RaiseChanged();
    }

    /// <summary>Izgarada dikey gezinme. rows: +1 aşağı, -1 yukarı. Kenarı aşınca aynı sütunun karşı ucuna sarar.</summary>
    public void MoveRow(int rows, int columns)
    {
        if (_visible.Count == 0 || columns <= 0 || rows == 0) return;
        var count = _visible.Count;
        var idx = SelectedIndex;

        for (var step = 0; step < Math.Abs(rows); step++)
        {
            if (rows > 0)
            {
                var t = idx + columns;
                idx = t < count ? t : idx % columns;
            }
            else
            {
                var t = idx - columns;
                if (t >= 0)
                {
                    idx = t;
                }
                else
                {
                    var lastRowStart = (count - 1) / columns * columns;
                    var target = lastRowStart + idx % columns;
                    if (target >= count) target -= columns;
                    idx = Math.Max(0, target);
                }
            }
        }

        SelectedIndex = idx;
        RaiseChanged();
    }

    /// <summary>Fare üzerine gelince vb. doğrudan seçim.</summary>
    public void SelectIndex(int index)
    {
        if (_visible.Count == 0) return;
        SelectedIndex = Math.Clamp(index, 0, _visible.Count - 1);
        RaiseChanged();
    }

    public void SetQuery(string? query)
    {
        Query = query ?? string.Empty;
        _visible = WindowSearch.Filter(Query, _all).ToList();
        SelectedIndex = string.IsNullOrWhiteSpace(Query) ? InitialIndex() : 0;
        RaiseChanged();
    }

    public void AppendChar(char c) => SetQuery(Query + c);

    public void Backspace()
    {
        if (Query.Length == 0) return;
        SetQuery(Query[..^1]);
    }

    /// <summary>Seçili pencereyi listeden çıkarır (arayüz önce WM_CLOSE gönderir). Çıkarılanı döndürür.</summary>
    public WindowInfo? RemoveSelected()
    {
        var selected = Selected;
        if (selected is null) return null;
        Remove(selected.Handle);
        return selected;
    }

    /// <summary>Pencere dışarıdan kapandıysa listeden çıkarır; seçim mümkün olduğunca aynı pencerede kalır.</summary>
    public void Remove(long handle)
    {
        _all.RemoveAll(w => w.Handle == handle);
        var idx = _visible.FindIndex(w => w.Handle == handle);
        if (idx < 0) return;

        _visible.RemoveAt(idx);
        if (idx < SelectedIndex) SelectedIndex--;
        SelectedIndex = _visible.Count == 0 ? 0 : Math.Clamp(SelectedIndex, 0, _visible.Count - 1);
        RaiseChanged();
    }

    private int InitialIndex()
    {
        if (_visible.Count <= 1) return 0;
        return Reverse ? _visible.Count - 1 : 1;
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
