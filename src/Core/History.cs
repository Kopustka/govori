using System.IO;
using System.Text.Json;
namespace Govori.Core;

public class HistoryEntry
{
    public DateTime Time { get; set; }
    public string Text { get; set; } = "";
    public string App { get; set; } = "";
    /// Что было сказано на самом деле, если текст причёсан.
    public string? Raw { get; set; }
    /// Тот же текст с разметкой, если в нём есть списки, подзаголовки или жирный.
    public string? Rich { get; set; }
}

/// История хранится только на этом компьютере, новые записи сверху.
public static class History
{
    static List<HistoryEntry> _items = Load();
    public static IReadOnlyList<HistoryEntry> Items => _items;
    public static event Action? Changed;

    /// Последний текст доступен для копирования, даже если история выключена.
    public static string? LastText { get; private set; } = _items.FirstOrDefault()?.Text;
    public static string? LastRich { get; private set; } = _items.FirstOrDefault()?.Rich;

    static List<HistoryEntry> Load()
    {
        try { if (File.Exists(Paths.History)) return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(Paths.History), Settings.Json) ?? new(); }
        catch (Exception e)
        {
            Paths.LogError("history", e);
            try { File.Copy(Paths.History, Paths.History + ".broken", true); } catch { }
        }
        return new();
    }

    public static void Add(string text, string app, string? raw = null, string? rich = null)
    {
        LastText = text; LastRich = rich;
        if (!Settings.Current.KeepHistory) return;
        _items.Insert(0, new() { Time = DateTime.Now, Text = text, App = app, Raw = raw, Rich = rich });
        Trim();
        Save();
    }

    public static void Remove(HistoryEntry e) { _items.Remove(e); if (e.Text == LastText) { LastText = _items.FirstOrDefault()?.Text; LastRich = _items.FirstOrDefault()?.Rich; } Save(); }
    public static void Clear() { _items.Clear(); LastText = LastRich = null; Save(); }

    public static void Trim()
    {
        int n = Math.Max(10, Settings.Current.HistoryLimit);
        if (_items.Count > n) _items.RemoveRange(n, _items.Count - n);
    }

    static void Save()
    {
        try { Paths.WriteAtomic(Paths.History, JsonSerializer.Serialize(_items, Settings.Json)); }
        catch (Exception e) { Paths.LogError("history", e); }
        Changed?.Invoke();
    }

    internal static void Demo(List<HistoryEntry> items) { _items = items; }
}
