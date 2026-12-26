namespace Geciver.Core.Windows;

/// <summary>
/// En son kullanılan pencere sırası. Arayüz, ön plan penceresi her değiştiğinde <see cref="RecordActivation"/> çağırır
/// (örn. EVENT_SYSTEM_FOREGROUND). Tek iş parçacığından (arayüz) kullanılmalıdır.
/// </summary>
public sealed class MruTracker
{
    private readonly List<long> _order = new();
    private readonly int _capacity;

    public MruTracker(int capacity = 512)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
    }

    /// <summary>En yeniden en eskiye pencere tutamakları.</summary>
    public IReadOnlyList<long> Order => _order;

    public void RecordActivation(long handle)
    {
        if (handle == 0) return;
        _order.Remove(handle);
        _order.Insert(0, handle);
        if (_order.Count > _capacity) _order.RemoveRange(_capacity, _order.Count - _capacity);
    }

    public void Remove(long handle) => _order.Remove(handle);

    /// <summary>Artık var olmayan pencereleri listeden atar.</summary>
    public void Prune(IEnumerable<long> alive)
    {
        var set = new HashSet<long>(alive);
        _order.RemoveAll(h => !set.Contains(h));
    }

    /// <summary>
    /// Pencereleri MRU sırasına dizer; hiç etkinleşmemiş olanlar verilen (z-sırası) düzeniyle sona gider. Kararlı sıralama.
    /// </summary>
    public IReadOnlyList<WindowInfo> Sort(IReadOnlyList<WindowInfo> windows)
    {
        var rank = new Dictionary<long, int>(_order.Count);
        for (var i = 0; i < _order.Count; i++) rank[_order[i]] = i;

        return windows
            .Select((w, i) => (w, i))
            .OrderBy(t => rank.TryGetValue(t.w.Handle, out var r) ? r : int.MaxValue)
            .ThenBy(t => t.i)
            .Select(t => t.w)
            .ToList();
    }
}
