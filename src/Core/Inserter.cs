using System.Windows;
using static Govori.Core.Native;
namespace Govori.Core;

public enum InsertResult { Inserted, Copied, CopiedElevated, Failed }

static class Inserter
{
    const ushort Shift = 0x10, Ctrl = 0x11, Enter = 0x0D;

    public static async Task<InsertResult> InsertAsync(string text, InsertMode mode)
    {
        var fg = GetForegroundWindow();
        var cls = fg == 0 ? "" : ClassOf(fg);
        if (mode == InsertMode.CopyOnly || fg == 0 || cls is "Progman" or "WorkerW" or "Shell_TrayWnd")
            return Copy(text) ? InsertResult.Copied : InsertResult.Failed;
        if (Describe(fg).Elevated && !IsElevated(GetCurrentProcess()))
            return Copy(text) ? InsertResult.CopiedElevated : InsertResult.Failed;

        await ModifiersUpAsync();
        if (mode == InsertMode.Paste && await PasteAsync(text)) return InsertResult.Inserted;
        if (await TypeAsync(text)) return InsertResult.Inserted;
        return Copy(text) ? InsertResult.Copied : InsertResult.Failed;
    }

    public static bool PressEnter() => Send(Key(Enter, false), Key(Enter, true));

    public static bool Copy(string text)
    {
        for (int i = 0; i < 6; i++)
        {
            try { Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text), true); return true; }
            catch { Thread.Sleep(30); }   // буфер занят другой программой
        }
        return false;
    }

    /// Если сочетание ещё зажато, буквы превратились бы в команды.
    static async Task ModifiersUpAsync()
    {
        int[] mods = { 0x10, 0x11, 0x12, 0x5B, 0x5C };
        for (int i = 0; i < 75 && mods.Any(Down); i++) await Task.Delay(20);
        var up = mods.Where(Down).Select(vk => Key((ushort)vk, true)).ToArray();
        if (up.Length > 0) Send(up);
    }

    /// Посимвольный ввод Unicode: буфер обмена и раскладка не участвуют.
    static async Task<bool> TypeAsync(string text)
    {
        var q = new List<INPUT>(64);
        foreach (char c in text.Replace("\r\n", "\n"))
        {
            if (c == '\n')
            {
                // Shift+Enter: в чатах обычный Enter отправил бы сообщение.
                q.Add(Key(Shift, false)); q.Add(Key(Enter, false)); q.Add(Key(Enter, true)); q.Add(Key(Shift, true));
            }
            else { q.Add(Char(c, false)); q.Add(Char(c, true)); }
            if (q.Count >= 60)
            {
                if (!Send(q.ToArray())) return false;
                q.Clear();
                await Task.Delay(4);
            }
        }
        return q.Count == 0 || Send(q.ToArray());
    }

    static async Task<bool> PasteAsync(string text)
    {
        string? old = null;
        try
        {
            var cur = Clipboard.GetDataObject();
            if (cur != null && cur.GetFormats(false).Length > 0)
            {
                old = Clipboard.ContainsText() ? Clipboard.GetText() : null;
                if (old == null) return false;   // картинка или файлы: не трогаем, печатаем
            }
            var d = new DataObject(DataFormats.UnicodeText, text);
            d.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream(new byte[4]));
            Clipboard.SetDataObject(d, true);
        }
        catch { return false; }
        if (!Send(Key(Ctrl, false), Key(0x56, false), Key(0x56, true), Key(Ctrl, true))) return false;
        await Task.Delay(700);
        try { if (Clipboard.ContainsText() && Clipboard.GetText() == text) { if (old != null) Clipboard.SetDataObject(old, true); else Clipboard.Clear(); } } catch { }
        return true;
    }

    static INPUT Key(ushort vk, bool up) => new() { Type = 1, U = { K = { Vk = vk, Flags = up ? 2u : 0 } } };
    static INPUT Char(char c, bool up) => new() { Type = 1, U = { K = { Scan = c, Flags = 4u | (up ? 2u : 0) } } };

    static unsafe bool Send(params INPUT[] a)
    {
        fixed (INPUT* p = a) return SendInput((uint)a.Length, p, sizeof(INPUT)) == a.Length;
    }
}
