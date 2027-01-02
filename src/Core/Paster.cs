using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using static Govori.Core.Native;
namespace Govori.Core;

/// Вставка текста целиком через буфер обмена с возвратом прежнего содержимого.
///
/// Текст кладётся в буфер «по требованию»: Windows сама сообщает (WM_RENDERFORMAT), когда его
/// забрали. Поэтому не нужно угадывать, сколько ждать медленную программу, и старое содержимое
/// возвращается не раньше, чем она прочитает новое.
static class Paster
{
    const uint UnicodeText = 13;
    const long MaxKeep = 256L << 20;

    [DllImport("user32", SetLastError = true)] static extern bool OpenClipboard(nint h);
    [DllImport("user32")] static extern bool CloseClipboard();
    [DllImport("user32")] static extern bool EmptyClipboard();
    [DllImport("user32")] static extern uint EnumClipboardFormats(uint f);
    [DllImport("user32")] static extern nint GetClipboardData(uint f);
    [DllImport("user32")] static extern nint SetClipboardData(uint f, nint h);
    [DllImport("user32")] static extern nint GetClipboardOwner();
    [DllImport("user32")] static extern nint GetOpenClipboardWindow();
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClipboardFormatNameW(uint f, System.Text.StringBuilder s, int n);
    [DllImport("user32")] static extern nint SendMessageTimeoutW(nint h, uint msg, nint w, nint l, uint flags, uint ms, out nint res);
    [DllImport("kernel32")] static extern nint GlobalAlloc(uint flags, nuint n);
    [DllImport("kernel32")] static extern nint GlobalFree(nint h);
    [DllImport("kernel32")] static extern unsafe void* GlobalLock(nint h);
    [DllImport("kernel32")] static extern bool GlobalUnlock(nint h);
    [DllImport("kernel32")] static extern nuint GlobalSize(nint h);

    static HwndSource? _wnd;
    static string? _text, _html;
    static readonly uint HtmlFormat = RegisterClipboardFormatW("HTML Format");
    static List<(uint Format, byte[] Data)> _old = new();
    static uint _targetPid;
    static TaskCompletionSource<bool>? _taken;   // true: текст прочитала сама целевая программа
    static int _turn;   // номер вставки: новая отменяет отложенный возврат от прошлой

    /// false: вставить не вышло и буфер не изменён, текст можно напечатать.
    public static async Task<bool> PasteAsync(string text, string? rich, nint target, Func<bool> pressPaste)
    {
        _wnd ??= Create();
        if (!await OpenAsync()) return false;
        try
        {
            // Вторая вставка подряд: в буфере ещё наш текст, а настоящее содержимое уже сохранено.
            bool again = _text != null && GetClipboardOwner() == _wnd.Handle;
            if ((again ? _old : Snapshot()) is not { } old) return false;
            _turn++;
            _old = old; _text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _html = rich == null ? null : Rich.Clip(rich);
            GetWindowThreadProcessId(target, out _targetPid);
            _taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
            EmptyClipboard();
            if (_html != null) SetClipboardData(HtmlFormat, 0);   // первым идёт самый подробный формат
            SetClipboardData(UnicodeText, 0);
            Private();
        }
        finally { CloseClipboard(); }

        if (!pressPaste()) { await RestoreAsync(0); return false; }
        var taken = _taken.Task;
        // Занятая программа дойдёт до Ctrl+V позже, поэтому сначала ждём, пока она разберёт свою очередь.
        for (int i = 0; i < 20 && !taken.IsCompleted; i++)
        {
            await Task.WhenAny(taken, Task.Delay(1500));
            if (!taken.IsCompleted && await Task.Run(() => Responds(target))) { await Task.WhenAny(taken, Task.Delay(1500)); break; }
        }
        if (!taken.IsCompleted) { await RestoreAsync(0); return false; }   // эта программа не понимает Ctrl+V
        // Если буфер первым прочитал кто-то посторонний, целевой программе нужно время.
        _ = RestoreAsync(taken.Result ? 400 : 2500);
        return true;
    }

    /// При выходе из программы вернуть буфер сразу.
    public static void RestoreNow()
    {
        if (_text == null || _wnd == null) return;
        if (OpenClipboard(_wnd.Handle)) try { PutBack(); } finally { CloseClipboard(); }
    }

    static bool Responds(nint h) => SendMessageTimeoutW(h, 0, 0, 0, 2, 1000, out _) != 0;

    static HwndSource Create()
    {
        var w = new HwndSource(new HwndSourceParameters("Govori.Clipboard") { ParentWindow = -3, WindowStyle = 0 });
        w.AddHook((nint h, int msg, nint wp, nint lp, ref bool handled) =>
        {
            if (msg == 0x0305 && _text != null && ((uint)wp == UnicodeText || (uint)wp == HtmlFormat && _html != null))   // WM_RENDERFORMAT
            {
                GetWindowThreadProcessId(GetOpenClipboardWindow(), out var pid);
                if ((uint)wp == UnicodeText) Set(UnicodeText, MemoryMarshal.AsBytes((_text + "\0").AsSpan()));
                else Set(HtmlFormat, System.Text.Encoding.UTF8.GetBytes(_html + "\0"));
                _taken?.TrySetResult(pid != 0 && pid == _targetPid);
                handled = true;
            }
            return 0;
        });
        return w;
    }

    static async Task<bool> OpenAsync()
    {
        for (int i = 0; i < 20; i++)
        {
            if (OpenClipboard(_wnd!.Handle)) return true;
            await Task.Delay(15);   // буфер занят другой программой
        }
        return false;
    }

    static async Task RestoreAsync(int delay)
    {
        int turn = _turn;
        if (delay > 0) await Task.Delay(delay);
        if (_text == null || turn != _turn) return;
        if (GetClipboardOwner() != _wnd!.Handle) { Forget(); return; }   // пользователь уже скопировал другое
        if (await OpenAsync()) try { if (turn == _turn) PutBack(); } finally { CloseClipboard(); }
    }

    static void PutBack()
    {
        if (GetClipboardOwner() == _wnd!.Handle)
        {
            EmptyClipboard();
            foreach (var (f, d) in _old) Set(f, d);
            if (_old.Count > 0) Private();
        }
        Forget();
    }

    static void Forget() { _text = _html = null; _old = new(); }

    /// Не показывать служебную подмену в журнале Win+V и менеджерах буфера.
    static void Private()
    {
        foreach (var n in new[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
            Set(RegisterClipboardFormatW(n), new byte[4]);
    }

    /// Копия буфера. null: содержимое есть, но сохранить его нельзя, поэтому трогать буфер не стоит.
    static unsafe List<(uint, byte[])>? Snapshot()
    {
        var list = new List<(uint, byte[])>(); bool any = false, image = false; long total = 0;
        var time = Stopwatch.StartNew(); var name = new System.Text.StringBuilder(128);
        for (uint f = EnumClipboardFormats(0); f != 0; f = EnumClipboardFormats(f))
        {
            any = true;
            // Остальные виды картинки и текста Windows сама построит из DIB и Unicode.
            if (f is 2 or 3 or 9 or 14 or (>= 0x80 and < 0xC000)) continue;
            if (f is 1 or 7 || f is 8 or 17 && image) continue;
            if (f >= 0xC000)
            {
                name.Clear(); GetClipboardFormatNameW(f, name, 128);
                if (name.ToString() is "DataObject" or "Ole Private Data") continue;   // живые ссылки OLE, копировать бессмысленно
            }
            if (list.Count > 0 && time.ElapsedMilliseconds > 400) break;   // Excel и другие готовят форматы долго
            var h = GetClipboardData(f);
            if (h == 0) continue;
            long n = (long)GlobalSize(h);
            if (n == 0 || total + n > MaxKeep) continue;
            var p = GlobalLock(h);
            if (p == null) continue;
            list.Add((f, new ReadOnlySpan<byte>(p, (int)n).ToArray())); GlobalUnlock(h);
            total += n; image |= f is 8 or 17;
        }
        return any && list.Count == 0 ? null : list;
    }

    static unsafe void Set(uint f, ReadOnlySpan<byte> d)
    {
        var h = GlobalAlloc(2, (nuint)d.Length);
        if (h == 0) return;
        var p = GlobalLock(h);
        d.CopyTo(new Span<byte>(p, d.Length)); GlobalUnlock(h);
        if (SetClipboardData(f, h) == 0) GlobalFree(h);
    }
}
