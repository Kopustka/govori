using System.Windows.Interop;
using static Govori.Core.Native;
namespace Govori.Core;

sealed class Tray : IDisposable
{
    const uint Msg = 0x8001;
    readonly nint _h; readonly nint _icon;
    readonly uint _recreated = RegisterWindowMessageW("TaskbarCreated");
    string _tip = "Говори";
    public event Action? Click, Menu;

    public Tray(HwndSource src)
    {
        _h = src.Handle; src.AddHook(Hook);
        ExtractIconExW(Environment.ProcessPath!, 0, out var big, out _icon, 1);
        if (big != 0) DestroyIcon(big);
        Do(0);
    }

    public void Tip(string s) { _tip = s; Do(1); }

    void Do(uint op)
    {
        var d = new NOTIFYICONDATA { Hwnd = _h, Id = 1, Flags = 7 | 0x80, Callback = Msg, Icon = _icon, Tip = _tip, Info = "", InfoTitle = "" };
        d.Size = System.Runtime.InteropServices.Marshal.SizeOf<NOTIFYICONDATA>();
        Shell_NotifyIconW(op, ref d);
    }

    nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == Msg)
        {
            int e = (int)l & 0xFFFF;
            if (e == 0x202) Click?.Invoke(); else if (e == 0x205) Menu?.Invoke();
            handled = true;
        }
        else if (msg == _recreated) Do(0);   // проводник перезапустился
        return 0;
    }

    public void Dispose() { Do(2); if (_icon != 0) DestroyIcon(_icon); }
}
