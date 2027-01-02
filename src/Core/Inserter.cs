using System.Windows;
using static Govori.Core.Native;
namespace Govori.Core;

public enum InsertResult { Inserted, Copied, CopiedElevated, Failed }

static class Inserter
{
    const ushort Shift = 0x10, Ctrl = 0x11, Enter = 0x0D;
    const int Batch = 30;   // столько букв уходит одним вызовом, это всегда мгновенно

    public static async Task<InsertResult> InsertAsync(string text, InsertMode mode, string? rich = null)
    {
        var fg = GetForegroundWindow();
        var cls = fg == 0 ? "" : ClassOf(fg);
        if (mode == InsertMode.CopyOnly || fg == 0 || cls is "Progman" or "WorkerW" or "Shell_TrayWnd")
            return Copy(text, rich) ? InsertResult.Copied : InsertResult.Failed;
        if (Describe(fg).Elevated && !IsElevated(GetCurrentProcess()))
            return Copy(text, rich) ? InsertResult.CopiedElevated : InsertResult.Failed;

        await ModifiersUpAsync();
        // Программа перерисовывает поле на каждую букву, и длинный текст появлялся бы кусками.
        bool paste = mode == InsertMode.Paste || mode == InsertMode.Type && text.Length > Batch;
        if (paste && await Paster.PasteAsync(text, rich, fg, () => PressPaste(cls))) return InsertResult.Inserted;
        if (await TypeAsync(text)) return InsertResult.Inserted;
        return Copy(text, rich) ? InsertResult.Copied : InsertResult.Failed;
    }

    public static bool PressEnter() => Send(Key(Enter, false), Key(Enter, true));

    public static bool Copy(string text, string? rich = null)
    {
        var d = new DataObject(DataFormats.UnicodeText, text.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        if (rich != null) d.SetData(DataFormats.Html, Rich.Clip(rich));
        for (int i = 0; i < 6; i++)
        {
            try { Clipboard.SetDataObject(d, true); return true; }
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
            if (q.Count >= Batch * 2)
            {
                if (!Send(q.ToArray())) return false;
                q.Clear();
                await Task.Delay(4);
            }
        }
        return q.Count == 0 || Send(q.ToArray());
    }

    static bool PressPaste(string cls)
    {
        // В этих терминалах Ctrl+V не вставляет.
        var (mod, key) = cls is "PuTTY" or "mintty" ? (Shift, (ushort)0x2D) : (Ctrl, (ushort)0x56);
        return Send(Key(mod, false), Key(key, false), Key(key, true), Key(mod, true));
    }

    static INPUT Key(ushort vk, bool up) => new() { Type = 1, U = { K = { Vk = vk, Flags = up ? 2u : 0 } } };
    static INPUT Char(char c, bool up) => new() { Type = 1, U = { K = { Scan = c, Flags = 4u | (up ? 2u : 0) } } };

    static unsafe bool Send(params INPUT[] a)
    {
        fixed (INPUT* p = a) return SendInput((uint)a.Length, p, sizeof(INPUT)) == a.Length;
    }
}
