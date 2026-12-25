using System.Runtime.InteropServices;
using System.Text;
namespace Govori.Core;

static unsafe class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct GUITHREADINFO { public int Size; public uint Flags; public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret; public RECT CaretRect; }
    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort Vk, Scan; public uint Flags, Time; public nint Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int X, Y; public uint Data, Flags, Time; public nint Extra; }
    [StructLayout(LayoutKind.Explicit)] public struct INPUTUNION { [FieldOffset(0)] public KEYBDINPUT K; [FieldOffset(0)] public MOUSEINPUT M; }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint Type; public INPUTUNION U; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTDEVICE { public ushort Page, Usage; public uint Flags; public nint Hwnd; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWINPUTHEADER { public uint Type, Size; public nint Device, WParam; }
    [StructLayout(LayoutKind.Sequential)] public struct RAWKEYBOARD { public RAWINPUTHEADER H; public ushort Make, Flags, Reserved, VKey; public uint Message, Extra; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NOTIFYICONDATA
    {
        public int Size; public nint Hwnd; public uint Id, Flags, Callback; public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags; public Guid Guid; public nint BalloonIcon;
    }

    [DllImport("user32", SetLastError = true)] public static extern bool RegisterHotKey(nint h, int id, uint mods, uint vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(nint h, int id);
    [DllImport("user32")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32")] public static extern bool IsWindow(nint h);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint h, StringBuilder s, int n);
    [DllImport("user32")] public static extern uint SendInput(uint n, INPUT* p, int size);
    [DllImport("user32")] public static extern nint MonitorFromWindow(nint h, uint flags);
    [DllImport("user32")] public static extern bool GetMonitorInfoW(nint m, ref MONITORINFO i);
    [DllImport("shcore")] public static extern int GetDpiForMonitor(nint m, int type, out uint x, out uint y);
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hh, uint flags);
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLongPtr(nint h, int i, nint v);
    [DllImport("user32")] public static extern bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO i);
    [DllImport("user32")] public static extern bool ClientToScreen(nint h, ref POINT p);
    [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32", SetLastError = true)] public static extern bool RegisterRawInputDevices(RAWINPUTDEVICE* d, uint n, uint size);
    [DllImport("user32")] public static extern uint GetRawInputData(nint h, uint cmd, void* data, uint* size, uint header);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessageW(string s);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern uint RegisterClipboardFormatW(string s);
    [DllImport("user32")] public static extern bool DestroyIcon(nint h);
    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern bool Shell_NotifyIconW(uint msg, ref NOTIFYICONDATA d);
    [DllImport("shell32", CharSet = CharSet.Unicode)] public static extern uint ExtractIconExW(string f, int i, out nint large, out nint small, uint n);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(nint h, int attr, ref int v, int size);
    [DllImport("kernel32")] public static extern nint OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32")] public static extern bool CloseHandle(nint h);
    [DllImport("kernel32")] public static extern nint GetCurrentProcess();
    [DllImport("kernel32")] public static extern bool AttachConsole(int pid);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern bool QueryFullProcessImageNameW(nint h, uint flags, StringBuilder s, ref int n);
    [DllImport("psapi")] public static extern bool EmptyWorkingSet(nint h);
    [DllImport("advapi32", SetLastError = true)] public static extern bool OpenProcessToken(nint p, uint access, out nint tok);
    [DllImport("advapi32")] public static extern bool GetTokenInformation(nint tok, int cls, out int v, int len, out int ret);

    public static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public static string ClassOf(nint h) { var s = new StringBuilder(128); GetClassNameW(h, s, 128); return s.ToString(); }

    /// Windows не даёт обычной программе вводить текст в окна, запущенные от администратора.
    public static bool IsElevated(nint proc)
    {
        if (!OpenProcessToken(proc, 8, out var t)) return Marshal.GetLastWin32Error() == 5;
        try { return GetTokenInformation(t, 20, out int v, 4, out _) && v != 0; }
        finally { CloseHandle(t); }
    }

    public static (string App, bool Elevated) Describe(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        var p = OpenProcess(0x1000, false, pid);
        if (p == 0) return ("", false);
        try
        {
            var s = new StringBuilder(1024); int n = 1024;
            string path = QueryFullProcessImageNameW(p, 0, s, ref n) ? s.ToString() : "", name = "";
            if (path.Length > 0)
            {
                try { name = System.Diagnostics.FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() ?? ""; } catch { }
                if (name.Length is 0 or > 40) name = System.IO.Path.GetFileNameWithoutExtension(path);
            }
            return (name, IsElevated(p));
        }
        finally { CloseHandle(p); }
    }
}
