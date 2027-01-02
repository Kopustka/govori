using System.IO;
using System.Text.Json;
using System.Text.Encodings.Web;
using System.Text.Unicode;
namespace Govori.Core;

public enum OverlayPlace { Bottom, Top, Caret }
public enum AppTheme { System, Light, Dark }
/// Type: короткое печатается, длинное вставляется через буфер (имя осталось от 1.0, оно записано в настройках).
/// Keys: всегда по буквам.
public enum InsertMode { Type, Paste, CopyOnly, Keys }

public class Replacement { public string From { get; set; } = ""; public string To { get; set; } = ""; }

public class Settings
{
    public string DictateKey { get; set; } = "Ctrl+Shift+Space";
    public string HistoryKey { get; set; } = "Ctrl+Shift+H";
    public string PasteLastKey { get; set; } = "Ctrl+Alt+V";
    public string CopyLastKey { get; set; } = "Ctrl+Alt+C";
    public bool DoubleCtrl { get; set; }
    public string Microphone { get; set; } = "";
    public OverlayPlace Place { get; set; } = OverlayPlace.Bottom;
    public AppTheme Theme { get; set; } = AppTheme.System;
    public InsertMode Insert { get; set; } = InsertMode.Type;
    /// Enter и пробел во время записи заканчивают её и вставляют текст.
    public bool FinishKeys { get; set; } = true;
    /// После вставки нажать Enter, чтобы сообщение ушло сразу.
    public bool AutoSend { get; set; }
    /// Ключ Groq, зашифрованный Windows. Адрес и модель пустые: берутся значения из Polisher.
    public string PolishKey { get; set; } = "";
    /// Своя инструкция для модели. Пусто: стандартная, и она обновляется вместе с программой.
    public string PolishPrompt { get; set; } = "";
    public string PolishUrl { get; set; } = "";
    public string PolishModel { get; set; } = "";
    public bool AutoUpdate { get; set; } = true;
    /// Версия, которую уже пробовали поставить сами.
    public string UpdateTried { get; set; } = "";
    public bool TrailingSpace { get; set; } = true;
    public bool VoiceCommands { get; set; } = true;
    public bool LivePreview { get; set; } = true;
    public bool Sounds { get; set; } = true;
    public int SilenceStopSec { get; set; } = 30;
    public int UnloadMinutes { get; set; } = 5;
    public bool KeepHistory { get; set; } = true;
    public int HistoryLimit { get; set; } = 500;
    public List<Replacement> Replacements { get; set; } = new();

    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    public static Settings Current { get; private set; } = Load();
    public static event Action? Changed;

    static Settings Load()
    {
        try { if (File.Exists(Paths.Settings)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(Paths.Settings), Json) ?? new(); }
        catch (Exception e)
        {
            Paths.LogError("settings", e);
            try { File.Copy(Paths.Settings, Paths.Settings + ".broken", true); } catch { }
        }
        return new();
    }

    public void Save()
    {
        try { Paths.WriteAtomic(Paths.Settings, JsonSerializer.Serialize(this, Json)); }
        catch (Exception e) { Paths.LogError("settings", e); }
        Changed?.Invoke();
    }
}
