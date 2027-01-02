using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Govori.Core;
namespace Govori.UI;

public partial class SettingsWindow : Window
{
    readonly Settings S = Settings.Current;
    bool _ready;
    public event Action? HistoryRequested;

    public SettingsWindow()
    {
        InitializeComponent(); Win.Setup(this, 40);
        var nav = new[] { N0, N1, N2, N5, N3, N4 }; var pages = new[] { P0, P1, P2, P5, P3, P4 };
        for (int i = 0; i < nav.Length; i++)
        {
            int n = i;
            nav[i].Checked += (_, _) => { for (int j = 0; j < pages.Length; j++) pages[j].Visibility = j == n ? Visibility.Visible : Visibility.Collapsed; Scroll.ScrollToTop(); };
        }
        CloseBtn.Click += (_, _) => Close(); MinBtn.Click += (_, _) => WindowState = WindowState.Minimized;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && Keyboard.FocusedElement is not HotkeyBox) Close(); };
        Closed += (_, _) => { S.Replacements.RemoveAll(r => string.IsNullOrWhiteSpace(r.From)); S.Save(); };

        var mics = new List<(string, string)> { ("Как в системе", "") };
        try { mics.AddRange(Recorder.Devices().Select(d => (d, d))); } catch (Exception e) { Paths.LogError("mics", e); }
        if (S.Microphone.Length > 0 && mics.All(m => m.Item2 != S.Microphone)) mics.Add((S.Microphone + " (отключён)", S.Microphone));
        Pick(Mic, mics, S.Microphone, v => S.Microphone = v);
        Pick(Place, new() { ("Внизу экрана", OverlayPlace.Bottom), ("Вверху экрана", OverlayPlace.Top), ("У текстового курсора", OverlayPlace.Caret) }, S.Place, v => S.Place = v);
        Pick(Silence, new() { ("Через 10 секунд", 10), ("Через 30 секунд", 30), ("Через минуту", 60), ("Никогда", 0) }, S.SilenceStopSec, v => S.SilenceStopSec = v);
        Pick(Look, new() { ("Как в системе", AppTheme.System), ("Светлое", AppTheme.Light), ("Тёмное", AppTheme.Dark) }, S.Theme, v => { S.Theme = v; Theme.Apply(); });
        Pick(Unload, new() { ("Через минуту", 1), ("Через 5 минут", 5), ("Через 30 минут", 30), ("Никогда", 0) }, S.UnloadMinutes, v => S.UnloadMinutes = v);
        Pick(Ins, new() { ("Вставлять автоматически", InsertMode.Type), ("Всегда через буфер", InsertMode.Paste), ("Печатать по буквам", InsertMode.Keys), ("Только копировать", InsertMode.CopyOnly) }, S.Insert, v => S.Insert = v);
        Pick(Limit, new() { ("100 записей", 100), ("500 записей", 500), ("2000 записей", 2000) }, S.HistoryLimit, v => { S.HistoryLimit = v; History.Trim(); });
        Flag(Live, S.LivePreview, v => S.LivePreview = v); Flag(Snd, S.Sounds, v => S.Sounds = v);
        Flag(Fin, S.FinishKeys, v => S.FinishKeys = v); Flag(Send, S.AutoSend, v => S.AutoSend = v);
        Flag(Dbl, S.DoubleCtrl, v => S.DoubleCtrl = v); Flag(Space, S.TrailingSpace, v => S.TrailingSpace = v);
        Flag(Cmd, S.VoiceCommands, v => S.VoiceCommands = v); Flag(Keep, S.KeepHistory, v => S.KeepHistory = v);
        Flag(Auto, Autostart.On, v => Autostart.On = v);
        Keys(KDict, S.DictateKey, v => S.DictateKey = v); Keys(KHist, S.HistoryKey, v => S.HistoryKey = v); Keys(KPaste, S.PasteLastKey, v => S.PasteLastKey = v); Keys(KCopy, S.CopyLastKey, v => S.CopyLastKey = v);

        foreach (var r in S.Replacements) AddRow(r);
        AddRule.Click += (_, _) => { var r = new Replacement(); S.Replacements.Add(r); AddRow(r).Focus(); };
        bool sure = false;
        ClearBtn.Click += (_, _) => { if (!sure) { sure = true; ClearBtn.Content = "Точно удалить всё?"; } else { History.Clear(); sure = false; ClearState(); } };
        ClearBtn.LostKeyboardFocus += (_, _) => { if (sure) { sure = false; ClearState(); } };
        ClearState(); OpenHist.Click += (_, _) => HistoryRequested?.Invoke();
        SaveKey.Click += async (_, _) => await SaveKeyAsync(); KeyBox.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await SaveKeyAsync(); };
        DropKey.Click += (_, _) => { Polisher.Key = ""; KeyNoteSet(null); KeyView(); };
        GetKey.Click += (_, _) => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://console.groq.com/keys") { UseShellExecute = true }); } catch (Exception x) { Paths.LogError("browser", x); KeyNoteSet("Откройте в браузере: console.groq.com/keys", "Text2"); } };
        KeyView();
        PromptBox.Text = Polisher.Prompt; PromptView();
        PromptBox.TextChanged += (_, _) => { Polisher.Prompt = PromptBox.Text; PromptView(); };
        PromptBox.LostKeyboardFocus += (_, _) => { Settings.Current.Save(); if (PromptBox.Text.Trim().Length == 0) PromptBox.Text = Polisher.Prompt; };
        Closing += (_, _) => Settings.Current.Save();
        // Замена через выделение, а не через Text: Ctrl+Z вернёт свою инструкцию.
        ResetPrompt.Click += (_, _) => { PromptBox.SelectAll(); PromptBox.SelectedText = Polisher.DefaultPrompt; PromptBox.Select(0, 0); PromptBox.ScrollToHome(); Settings.Current.Save(); PromptBox.Focus(); };
        Flag(Upd, S.AutoUpdate, v => S.AutoUpdate = v);
        UpdBtn.Click += async (_, _) => { if (Updater.Ready != null) await Updater.InstallAsync("--settings"); else await Updater.CheckAsync(); };
        Updater.Changed += UpdView; Closed += (_, _) => Updater.Changed -= UpdView; UpdView();
        Ver.Text = GetType().Assembly.GetName().Version!.ToString(3);
        _ready = true; ShowKeyErrors();
    }

    void UpdView()
    {
        UpdRow.Hint = Updater.Status;
        UpdBtn.Content = Updater.Ready != null ? "Обновить сейчас" : "Проверить"; UpdBtn.IsEnabled = !Updater.Status.EndsWith('…');
    }
    void PromptView()
    {
        bool own = Settings.Current.PolishPrompt.Length > 0;
        PromptRow.Hint = own ? "Работает ваша инструкция. Изменения сохраняются сами." : "Сейчас стандартная. Меняйте прямо здесь, всё сохраняется само.";
        ResetPrompt.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
    }
    void KeyView()
    {
        bool on = Polisher.HasKey;
        KeyRow.Hint = on ? "Ключ добавлен и зашифрован на этом компьютере." : "Каждый пользуется своим ключом. Он хранится зашифрованным на этом компьютере.";
        DropKey.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        KeyBox.Visibility = SaveKey.Visibility = KeyHelp.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        KeyForm.Visibility = on && KeyState.Visibility != Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }
    void KeyNoteSet(string? text, string brush = "Danger")
    {
        KeyState.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible; KeyState.Text = text ?? "";
        KeyState.SetResourceReference(TextBlock.ForegroundProperty, brush);
    }
    async Task SaveKeyAsync()
    {
        var k = KeyBox.Text.Trim();
        if (k.Length == 0) { KeyNoteSet("Вставьте ключ в это поле."); return; }
        if (!SaveKey.IsEnabled) return;
        SaveKey.IsEnabled = false; KeyNoteSet("Проверяю…", "Text2");
        var f = await Polisher.CheckAsync(k); SaveKey.IsEnabled = true;
        if (f == PolishFail.BadKey) { KeyNoteSet("Groq не принял этот ключ. Скопируйте его целиком, он начинается с gsk_."); return; }
        try { Polisher.Key = k; } catch (Exception x) { Paths.LogError("polish-key", x); KeyNoteSet("Windows не смогла зашифровать ключ, он не сохранён."); return; }
        KeyBox.Clear();
        if (f == PolishFail.None) KeyNoteSet("Ключ работает. Во время записи нажмите Tab.", "Good");
        else KeyNoteSet("Ключ сохранён, но проверить его не удалось: нет связи с Groq.", "Text2");
        KeyView();
    }

    void ClearState()
    {
        int n = History.Items.Count; ClearBtn.IsEnabled = n > 0; ClearBtn.Content = "Очистить";
        ClearRow.Hint = n > 0 ? $"Сейчас {n} {HistoryWindow.Plural(n, "запись", "записи", "записей")}." : "История пуста.";
    }

    void Save() { if (_ready) S.Save(); }

    void Pick<T>(ComboBox c, List<(string Name, T Value)> items, T cur, Action<T> set)
    {
        Label(c);
        foreach (var i in items) c.Items.Add(new ComboBoxItem { Content = i.Name, Tag = i.Value });
        int at = items.FindIndex(i => Equals(i.Value, cur));
        if (at < 0) { c.Items.Add(new ComboBoxItem { Content = cur?.ToString(), Tag = cur }); at = items.Count; }
        c.SelectedIndex = at;
        c.SelectionChanged += (_, _) => { if (c.SelectedItem is ComboBoxItem { Tag: T v }) { set(v); Save(); } };
    }
    void Flag(CheckBox c, bool cur, Action<bool> set) { Label(c); c.IsChecked = cur; c.Click += (_, _) => { set(c.IsChecked == true); Save(); }; }
    void Keys(HotkeyBox b, string cur, Action<string> set) { Label(b); b.Value = cur; b.Recorded += v => { set(v); Save(); ShowKeyErrors(); }; }
    /// Экранный диктор читает подпись строки, в которой стоит элемент.
    static void Label(FrameworkElement e) { if (e.Parent is Row r) AutomationProperties.SetName(e, r.Title); }

    public static HashSet<Hot> Busy { get; } = new();
    void ShowKeyErrors()
    {
        var bad = new List<string>();
        if (Busy.Contains(Hot.Dictate)) bad.Add(KeyCaps.PrettyAll(S.DictateKey));
        if (Busy.Contains(Hot.History)) bad.Add(KeyCaps.PrettyAll(S.HistoryKey));
        if (Busy.Contains(Hot.PasteLast)) bad.Add(KeyCaps.PrettyAll(S.PasteLastKey));
        if (Busy.Contains(Hot.CopyLast)) bad.Add(KeyCaps.PrettyAll(S.CopyLastKey));
        KeyNote.SetResourceReference(TextBlock.ForegroundProperty, bad.Count > 0 ? "Danger" : "Text2");
        KeyNote.Text = bad.Count > 0 ? $"Уже занято другой программой: {string.Join(", ", bad)}. Выберите другое сочетание."
            : "Щёлкните по сочетанию и нажмите новое. Backspace убирает его. Во время диктовки Esc отменяет запись.";
    }

    TextBox AddRow(Replacement r)
    {
        var g = new Grid { Margin = new(0, 0, 0, 8) };
        foreach (var w in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new() { Width = w });
        var a = new TextBox { Text = r.From }; var b = new TextBox { Text = r.To };
        AutomationProperties.SetName(a, "Что заменить"); AutomationProperties.SetName(b, "На что заменить");
        var to = new TextBlock { Text = "заменить на", FontSize = 12, Margin = new(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center }; to.SetResourceReference(TextBlock.ForegroundProperty, "Text2");
        var x = new Button { Style = (Style)FindResource("Caption"), Margin = new(4, 0, 0, 0), Content = new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = (System.Windows.Media.Geometry)FindResource("IcX") } };
        AutomationProperties.SetName(x, "Удалить замену");
        a.TextChanged += (_, _) => r.From = a.Text; b.TextChanged += (_, _) => r.To = b.Text;
        a.LostFocus += (_, _) => Save(); b.LostFocus += (_, _) => Save();
        x.Click += (_, _) => { S.Replacements.Remove(r); Rules.Children.Remove(g); Save(); };
        Grid.SetColumn(to, 1); Grid.SetColumn(b, 2); Grid.SetColumn(x, 3);
        g.Children.Add(a); g.Children.Add(to); g.Children.Add(b); g.Children.Add(x); Rules.Children.Add(g);
        return a;
    }

    internal void PromptShot() { PromptBox.AppendText("\nДобавь в конце эмодзи."); Scroll.ScrollToEnd(); }
    internal void Page(int i) => new[] { N0, N1, N2, N5, N3, N4 }[i].IsChecked = true;
}

static class Autostart
{
    const string K = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool On
    {
        get { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(K); return k?.GetValue("Govori") != null; }
        set { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(K); if (value) k.SetValue("Govori", $"\"{Environment.ProcessPath}\" --background"); else k.DeleteValue("Govori", false); }
    }
}
