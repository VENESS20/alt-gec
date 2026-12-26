namespace Geciver.Core.Input;

public static class VirtualKeys
{
    public const int Back = 0x08;
    public const int Tab = 0x09;
    public const int Enter = 0x0D;
    public const int Shift = 0x10;
    public const int Control = 0x11;
    public const int Menu = 0x12; // Alt
    public const int Escape = 0x1B;
    public const int Space = 0x20;
    public const int Left = 0x25;
    public const int Up = 0x26;
    public const int Right = 0x27;
    public const int Down = 0x28;
    public const int Delete = 0x2E;
    public const int LWin = 0x5B;
    public const int RWin = 0x5C;
    public const int F4 = 0x73;
    public const int LShift = 0xA0;
    public const int RShift = 0xA1;
    public const int LControl = 0xA2;
    public const int RControl = 0xA3;
    public const int LMenu = 0xA4;
    public const int RMenu = 0xA5;
    /// <summary>"`" tuşu (ABD düzeninde 1'in solu). Düzene göre değişebilir; ayarlanabilir.</summary>
    public const int Oem3 = 0xC0;
}

public enum SwitcherAction
{
    None,
    Open,
    Next,
    Previous,
    MoveUp,
    MoveDown,
    Commit,
    Cancel,
    CloseSelected,
    SearchBackspace,
    SearchChar,
}

public readonly record struct KeyEvent(int VirtualKey, bool IsDown);

/// <param name="Action">Arayüzün yapacağı iş.</param>
/// <param name="Swallow">true ise düşük seviyeli kanca tuşu yutmalı (sisteme/uygulamaya iletmemeli).</param>
/// <param name="VirtualKey">SearchChar için basılan tuş (arayüz ToUnicode ile karaktere çevirir).</param>
/// <param name="Reverse">Open için: Shift basılı açıldı (ilk seçim son pencere).</param>
/// <param name="SameApp">Open için: yalnız ön plandaki uygulamanın pencereleri.</param>
/// <param name="SuppressMenuActivation">
/// Alt bırakılırken true ise arayüz, Alt'ın tek başına bırakılmasının menü çubuğunu etkinleştirmesini engellemelidir
/// (örn. Alt bırakılmadan önce sahte bir tuş vuruşu enjekte ederek).
/// </param>
/// <param name="SessionId">Open için: bu açılışın numarası; arayüz kapanışta <see cref="SwitcherInputMachine.Reset(int)"/> ile geri verir.</param>
public readonly record struct InputResult(
    SwitcherAction Action,
    bool Swallow,
    int VirtualKey = 0,
    bool Reverse = false,
    bool SameApp = false,
    bool SuppressMenuActivation = false,
    int SessionId = 0)
{
    public static readonly InputResult Pass = new(SwitcherAction.None, false);
}

/// <summary>
/// Düşük seviyeli klavye olaylarını Alt-Tab davranışına çeviren, Windows'tan bağımsız durum makinesi.
/// Kanca iş parçacığı yalnızca <see cref="Handle"/> çağırıp sonucu (Swallow) hemen döndürmeli, ağır işi arayüze aktarmalıdır.
/// </summary>
public sealed class SwitcherInputMachine
{
    private bool _altL, _altR, _shiftL, _shiftR, _ctrlL, _ctrlR, _winL, _winR;
    private bool _active;
    private bool _menuSuppressPending;
    private int _sessionId;
    private readonly HashSet<int> _swallowedDown = new();
    private readonly object _gate = new(); // kanca iş parçacığı ile arayüz (Reset) aynı anda erişebilir

    /// <summary>false iken hiçbir tuş yutulmaz/işlenmez (yalnız değiştirici durumu izlenir).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>"Aynı uygulamanın pencereleri" tuşu (Alt + bu tuş). 0 ise kapalı.</summary>
    public int SameAppVirtualKey { get; set; } = VirtualKeys.Oem3;

    /// <summary>
    /// Alt+Tab (veya Alt+aynı-uygulama) ile geçişi AÇMADAN hemen önce çağrılır. false dönerse tuş yutulmaz ve
    /// sisteme geçer (ör. tam ekran oyunda Windows'un kendi Alt+Tab'ı çalışsın). İstisna fırlatırsa açılışa izin verilir.
    /// </summary>
    public Func<bool>? OpenGate { get; set; }

    public bool IsActive => _active;

    private bool AltDown => _altL || _altR;
    private bool ShiftDown => _shiftL || _shiftR;
    private bool CtrlDown => _ctrlL || _ctrlR;
    private bool WinDown => _winL || _winR;

    /// <summary>Arayüz geçiş penceresini kendisi kapattığında (fare tıklaması vb.) çağrılır.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _active = false;
        }
    }

    /// <summary>
    /// Yalnız <paramref name="sessionId"/> numaralı açılışı sıfırlar. Arayüz eski geçişi kapatırken kullanıcı Alt+Tab'a yeniden
    /// basmış olabilir; o yeni açılış etkilenmez (yoksa Alt bırakılınca onay gelmez ve pencere ekranda kalır).
    /// </summary>
    public void Reset(int sessionId)
    {
        lock (_gate)
        {
            if (_sessionId == sessionId) _active = false;
        }
    }

    /// <summary>
    /// Değiştirici tuşların izlenen durumunu gerçek durumla eşitler. Yönetici penceresi, UAC veya Ctrl+Alt+Del ekranı öndeyken
    /// kanca tuş bırakmayı göremez; aksi halde Alt basılı sanılıp tek başına Tab geçişi açardı.
    /// Açık geçişin Alt'ı çoktan bırakılmışsa <see cref="SwitcherAction.Cancel"/> döner.
    /// </summary>
    public InputResult SyncModifiers(bool altL, bool altR, bool shiftL, bool shiftR, bool ctrlL, bool ctrlR, bool winL, bool winR)
    {
        lock (_gate)
        {
            (_altL, _altR, _shiftL, _shiftR) = (altL, altR, shiftL, shiftR);
            (_ctrlL, _ctrlR, _winL, _winR) = (ctrlL, ctrlR, winL, winR);
            if (AltDown) return InputResult.Pass;

            _menuSuppressPending = false;
            _swallowedDown.Clear();
            if (!_active) return InputResult.Pass;
            _active = false;
            return new InputResult(SwitcherAction.Cancel, false);
        }
    }

    /// <summary>
    /// Oturum kilidi/açılışı gibi tuş bırakma olaylarının kaybolabileceği durumlarda tüm değiştirici durumlarını da sıfırlar.
    /// </summary>
    public void ResetAll()
    {
        lock (_gate)
        {
            _active = false;
            _menuSuppressPending = false;
            _swallowedDown.Clear();
            _altL = _altR = _shiftL = _shiftR = _ctrlL = _ctrlR = _winL = _winR = false;
        }
    }

    /// <summary>
    /// Esc yalnızca arama metnini temizleyip geçiş penceresini açık bıraktığında, Alt hâlâ basılıysa durum makinesini
    /// yeniden etkinleştirir. Alt bırakılmışsa false döner (arayüz pencereyi kapatmalıdır).
    /// </summary>
    public bool TryReactivate()
    {
        lock (_gate)
        {
            if (!Enabled || !AltDown) return false;
            _active = true;
            _menuSuppressPending = true;
            return true;
        }
    }

    public InputResult Handle(KeyEvent e)
    {
        lock (_gate)
        {
            return HandleCore(e);
        }
    }

    private InputResult HandleCore(KeyEvent e)
    {
        if (TrackModifier(e, out var modifierResult)) return modifierResult;

        if (!e.IsDown)
        {
            return _swallowedDown.Remove(e.VirtualKey)
                ? new InputResult(SwitcherAction.None, true)
                : InputResult.Pass;
        }

        if (!Enabled) return InputResult.Pass;

        if (!_active)
        {
            // Esc/Enter ile kapandıktan sonra tuş basılı kalırsa tekrarları Alt+Esc / Alt+Enter olarak sisteme sızmasın.
            if (AltDown && _swallowedDown.Contains(e.VirtualKey)) return new InputResult(SwitcherAction.None, true);

            var isTab = e.VirtualKey == VirtualKeys.Tab;
            var isSameApp = SameAppVirtualKey != 0 && e.VirtualKey == SameAppVirtualKey;
            if ((isTab || isSameApp) && AltDown && !CtrlDown && !WinDown)
            {
                if (!GateAllowsOpen()) return InputResult.Pass;

                _active = true;
                _menuSuppressPending = true;
                _swallowedDown.Add(e.VirtualKey);
                _sessionId++;
                return new InputResult(SwitcherAction.Open, true, e.VirtualKey, Reverse: isTab && ShiftDown, SameApp: isSameApp, SessionId: _sessionId);
            }
            return InputResult.Pass;
        }

        return HandleActiveKey(e.VirtualKey);
    }

    private bool GateAllowsOpen()
    {
        var gate = OpenGate;
        if (gate == null) return true;
        try { return gate(); }
        catch { return true; }
    }

    private InputResult HandleActiveKey(int vk)
    {
        switch (vk)
        {
            case VirtualKeys.Tab:
                return Swallowed(ShiftDown ? SwitcherAction.Previous : SwitcherAction.Next, vk);
            case VirtualKeys.Left:
                return Swallowed(SwitcherAction.Previous, vk);
            case VirtualKeys.Right:
                return Swallowed(SwitcherAction.Next, vk);
            case VirtualKeys.Up:
                return Swallowed(SwitcherAction.MoveUp, vk);
            case VirtualKeys.Down:
                return Swallowed(SwitcherAction.MoveDown, vk);
            case VirtualKeys.Escape:
                _active = false;
                return Swallowed(SwitcherAction.Cancel, vk);
            case VirtualKeys.Enter:
                _active = false;
                return Swallowed(SwitcherAction.Commit, vk);
            case VirtualKeys.Delete:
                return Swallowed(SwitcherAction.CloseSelected, vk);
            case VirtualKeys.Back:
                return Swallowed(SwitcherAction.SearchBackspace, vk);
            case VirtualKeys.F4:
                // Alt+F4 geçiş açıkken yanlış pencereyi kapatabilir; yut.
                return Swallowed(SwitcherAction.None, vk);
        }

        if (SameAppVirtualKey != 0 && vk == SameAppVirtualKey)
            return Swallowed(ShiftDown ? SwitcherAction.Previous : SwitcherAction.Next, vk);

        if (vk == VirtualKeys.Space ||
            (vk >= 0x30 && vk <= 0x39) ||
            (vk >= 0x41 && vk <= 0x5A) ||
            (vk >= 0x60 && vk <= 0x6F) || // sayısal tuş takımı
            (vk >= 0xBA && vk <= 0xC0) ||
            (vk >= 0xDB && vk <= 0xDF) ||
            vk == 0xE2)
            return Swallowed(SwitcherAction.SearchChar, vk);

        return InputResult.Pass;
    }

    private InputResult Swallowed(SwitcherAction action, int vk)
    {
        _swallowedDown.Add(vk);
        return new InputResult(action, true, vk);
    }

    private bool TrackModifier(KeyEvent e, out InputResult result)
    {
        result = InputResult.Pass;
        var down = e.IsDown;

        switch (e.VirtualKey)
        {
            case VirtualKeys.LMenu:
            case VirtualKeys.Menu:
                _altL = down;
                break;
            case VirtualKeys.RMenu:
                _altR = down;
                break;
            case VirtualKeys.LShift:
            case VirtualKeys.Shift:
                _shiftL = down;
                return true;
            case VirtualKeys.RShift:
                _shiftR = down;
                return true;
            case VirtualKeys.LControl:
            case VirtualKeys.Control:
                _ctrlL = down;
                return true;
            case VirtualKeys.RControl:
                _ctrlR = down;
                return true;
            case VirtualKeys.LWin:
                _winL = down;
                return true;
            case VirtualKeys.RWin:
                _winR = down;
                return true;
            default:
                return false;
        }

        // Buraya yalnız Alt tuşları gelir.
        if (!down && !AltDown)
        {
            var suppress = _menuSuppressPending;
            _menuSuppressPending = false;

            if (_active)
            {
                _active = false;
                result = new InputResult(SwitcherAction.Commit, false, SuppressMenuActivation: suppress);
            }
            else if (suppress)
            {
                result = new InputResult(SwitcherAction.None, false, SuppressMenuActivation: true);
            }
        }
        return true;
    }
}
