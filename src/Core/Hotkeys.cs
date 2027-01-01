using System.Windows.Input;
using System.Windows.Interop;
using static Govori.Core.Native;
namespace Govori.Core;

public enum Hot { Dictate = 1, History, CopyLast, Escape, FinishEnter, FinishSpace, PasteLast, FinishPolish }

/// Сочетания через RegisterHotKey: без перехвата клавиатуры, поэтому антивирусы не ругаются.
/// Двойной Ctrl слушается через Raw Input и только если включён.
sealed unsafe class Hotkeys
{
    readonly nint _h;
    readonly HashSet<Hot> _on = new();
    public event Action<Hot, int>? Pressed;   // клавиша и код, по которому видно отпускание

    public Hotkeys(HwndSource src) { _h = src.Handle; src.AddHook(Hook); }

    public static bool TryParse(string s, out ModifierKeys m, out Key k)
    {
        m = 0; k = Key.None;
        foreach (var p in s.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            switch (p)
            {
                case "Ctrl": m |= ModifierKeys.Control; break;
                case "Shift": m |= ModifierKeys.Shift; break;
                case "Alt": m |= ModifierKeys.Alt; break;
                case "Win": m |= ModifierKeys.Windows; break;
                default: if (!Enum.TryParse(p, out k)) return false; break;
            }
        return k != Key.None;
    }

    public bool Set(Hot id, string combo)
    {
        Clear(id);
        if (string.IsNullOrEmpty(combo)) return true;
        if (!TryParse(combo, out var m, out var k)) return false;
        int vk = KeyInterop.VirtualKeyFromKey(k);
        if (!RegisterHotKey(_h, (int)id, (uint)m | 0x4000, (uint)vk)) return false;
        _vk[id] = vk; _on.Add(id);
        return true;
    }
    readonly Dictionary<Hot, int> _vk = new();

    public void Clear(Hot id) { if (_on.Remove(id)) UnregisterHotKey(_h, (int)id); }

    public void SetDoubleCtrl(bool on)
    {
        var d = new RAWINPUTDEVICE { Page = 1, Usage = 6, Flags = on ? 0x100u : 1u, Hwnd = on ? _h : 0 };
        RegisterRawInputDevices(&d, 1, (uint)sizeof(RAWINPUTDEVICE));
        _clean = false;
    }

    long _lastUp; bool _clean, _down;
    void Raw(nint l)
    {
        RAWKEYBOARD k; uint n = (uint)sizeof(RAWKEYBOARD);
        if (GetRawInputData(l, 0x10000003, &k, &n, (uint)sizeof(RAWINPUTHEADER)) == uint.MaxValue || k.H.Type != 1) return;
        bool up = (k.Flags & 1) != 0;
        if (k.VKey != 0x11) { _clean = false; _lastUp = 0; return; }
        if (up)
        {
            _down = false;
            _lastUp = _clean ? Environment.TickCount64 : 0;
        }
        else if (!_down)
        {
            _down = true; _clean = true;
            if (_lastUp != 0 && Environment.TickCount64 - _lastUp < 320) { _lastUp = 0; _clean = false; Pressed?.Invoke(Hot.Dictate, 0x11); }
        }
    }

    nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == 0x0312) { var id = (Hot)(int)w; Pressed?.Invoke(id, _vk.GetValueOrDefault(id)); handled = true; }
        else if (msg == 0x00FF) Raw(l);
        return 0;
    }
}
