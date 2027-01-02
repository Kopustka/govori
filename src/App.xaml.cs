using System.IO;
using System.IO.Pipes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Govori.Core;
using Govori.UI;
namespace Govori;

public partial class App : Application
{
    enum State { Idle, Recording, Finishing }
    const string Pipe = "Govori.Commands";

    Mutex? _mutex; HwndSource _src = null!; Hotkeys _keys = null!; Tray _tray = null!; OverlayWindow _overlay = null!;
    readonly Recorder _rec = new(); Session? _session; State _state;
    readonly DispatcherTimer _watch = new() { Interval = TimeSpan.FromMilliseconds(30) };
    int _holdVk, _upTicks; long _downAt, _pressedAt; HistoryWindow? _history; SettingsWindow? _settings; SetupWindow? _setup;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var a = e.Args;
        if (a.Length > 0 && a[0] is "--transcribe" or "--shots") { await Tools.RunAsync(this, a); return; }

        string cmd = a.FirstOrDefault(x => x.StartsWith("--")) ?? "";
        _mutex = new Mutex(true, @"Local\Govori", out bool first);
        if (!first) { Send(cmd.Length > 0 ? cmd : "--settings"); Shutdown(); return; }
        if (cmd is "--quit" or "--stop" or "--cancel") { Shutdown(); return; }

        DispatcherUnhandledException += (_, x) => { Paths.LogError("ui", x.Exception); x.Handled = true; };
        TaskScheduler.UnobservedTaskException += (_, x) => { Paths.LogError("task", x.Exception); x.SetObserved(); };

        Theme.Apply();
        _src = new HwndSource(new HwndSourceParameters("Govori.Host") { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000) });
        _src.AddHook((nint h, int m, nint w, nint l, ref bool handled) => { if (m == 0x1A) Theme.Apply(); return 0; });
        _keys = new Hotkeys(_src); _keys.Pressed += OnKey;
        _tray = new Tray(_src); _tray.Click += Toggle; _tray.Menu += ShowMenu;
        _overlay = new OverlayWindow(); _overlay.Cancelled += Cancel; _overlay.Done += () => _ = StopAsync(); _overlay.Polish += () => _ = StopAsync(true);
        _watch.Tick += Watch;
        _rec.Chunk += (x, v) => { _session?.Push(x); Dispatcher.BeginInvoke(() => _overlay.Level(v)); };
        _rec.Failed += x => Dispatcher.BeginInvoke(() => { Paths.LogError("mic", x); _ = StopAsync(); });
        Settings.Changed += BindKeys; HotkeyBox.Capturing += on => { if (on) UnbindKeys(); else BindKeys(); };
        BindKeys(); Listen();
        var upd = new DispatcherTimer { Interval = Updater.Tick }; upd.Start();
        upd.Tick += (_, _) => _ = Updater.TickAsync(_state == State.Idle && _history == null && _settings == null && _setup == null);
        // После запуска возвращаем системе память, которая нужна была только для старта.
        _ = Task.Delay(8000).ContinueWith(_ => { if (!Engine.Loaded) Native.EmptyWorkingSet(Native.GetCurrentProcess()); });

        if (!ModelStore.Ready) OpenSetup();
        else if (cmd.Length > 0) Command(cmd);
        else OpenSettings();
    }

    protected override void OnExit(ExitEventArgs e) { Paster.RestoreNow(); _rec.Dispose(); _tray?.Dispose(); base.OnExit(e); }

    // ---- клавиши ----
    void UnbindKeys() { _keys.Clear(Hot.Dictate); _keys.Clear(Hot.History); _keys.Clear(Hot.PasteLast); _keys.Clear(Hot.CopyLast); _keys.SetDoubleCtrl(false); }
    void BindKeys()
    {
        var s = Settings.Current; SettingsWindow.Busy.Clear();
        foreach (var (h, k) in new[] { (Hot.Dictate, s.DictateKey), (Hot.History, s.HistoryKey), (Hot.PasteLast, s.PasteLastKey), (Hot.CopyLast, s.CopyLastKey) })
            if (!_keys.Set(h, k)) SettingsWindow.Busy.Add(h);
        _keys.SetDoubleCtrl(s.DoubleCtrl);
        _tray.Tip(s.DictateKey.Length > 0 ? $"Говори: {KeyCaps.PrettyAll(s.DictateKey)}" : "Говори");
    }

    void OnKey(Hot h, int vk)
    {
        switch (h)
        {
            case Hot.Dictate:
                if (_holdVk != 0 && _state == State.Recording) break;   // автоповтор ещё не отпущенной клавиши
                if (_state == State.Recording) _ = StopAsync();
                else if (_state == State.Idle && Start()) { _holdVk = vk; _upTicks = 0; _pressedAt = _downAt = Environment.TickCount64; }
                break;
            case Hot.History: OpenHistory(); break;
            case Hot.PasteLast: _ = PasteLastAsync(); break;
            case Hot.CopyLast: CopyLast(); break;
            case Hot.Escape: Cancel(); break;
            case Hot.FinishPolish: if (_holdVk == 0) _ = StopAsync(true); break;
            // Пока сочетание диктовки зажато, запись закончит его отпускание.
            case Hot.FinishEnter or Hot.FinishSpace: if (_holdVk == 0) _ = StopAsync(); break;
        }
    }

    /// Короткое нажатие включает запись до следующего, удержание дольше 0,4 с пишет до отпускания.
    void Watch(object? s, EventArgs e)
    {
        if (_state != State.Recording) { _watch.Stop(); return; }
        // Отпускание засчитывается, если клавиша свободна два опроса подряд: так не мешает дребезг.
        bool down = _holdVk != 0 && Native.Down(_holdVk);
        if (down) _downAt = Environment.TickCount64;
        _upTicks = _holdVk != 0 && !down ? _upTicks + 1 : 0;
        if (_upTicks >= 2)
        {
            // Считается время, когда клавишу видели зажатой: первая капсула рисуется долго,
            // и по часам короткое нажатие выглядело бы удержанием и обрывало запись.
            bool held = _downAt - _pressedAt > 400; _holdVk = 0;
            if (held) { _ = StopAsync(); return; }
        }
        int quiet = Settings.Current.SilenceStopSec;
        if (quiet > 0 && Engine.Loaded && _session != null && (DateTime.UtcNow - _session.LastSpeech).TotalSeconds > quiet) _ = StopAsync();
    }

    // ---- диктовка ----
    void Toggle() { if (_state == State.Recording) _ = StopAsync(); else if (_state == State.Idle) Start(); }

    bool Start()
    {
        if (!ModelStore.Ready) { OpenSetup(); return false; }
        if (_history is { IsVisible: true }) _history.Close();
        var ses = new Session(Settings.Current.LivePreview);
        ses.Preview += (t, l) => Dispatcher.BeginInvoke(() => { if (_state == State.Recording && _session == ses) _overlay.Preview(t, l); });
        _session = ses;
        try { _rec.Start(Settings.Current.Microphone); }
        catch (Exception e)
        {
            Paths.LogError("mic", e); ses.Cancel(); _session = null; _rec.Dispose(); Sounds.Error();
            _overlay.Message(e.Message == "no-mic" ? "Микрофон не найден" : "Нет доступа к микрофону", "IcWarn", "Danger", 3);
            return false;
        }
        _state = State.Recording; _holdVk = 0;
        Sounds.Start(); _overlay.Listen(); HoldKeys(); _watch.Start();
        return true;
    }

    /// На время записи Esc, Enter и пробел принадлежат капсуле, а не открытой программе.
    void HoldKeys()
    {
        _keys.Set(Hot.Escape, "Escape");
        if (!Settings.Current.FinishKeys) return;
        _keys.Set(Hot.FinishEnter, "Return"); _keys.Set(Hot.FinishSpace, "Space");
        if (Polisher.HasKey) _keys.Set(Hot.FinishPolish, "Tab");
    }

    /// Клавиши возвращаются только после отпускания: иначе автоповтор зажатого Enter
    /// ушёл бы в чат и отправил недописанное сообщение.
    async Task FreeKeysAsync()
    {
        for (int i = 0; i < 100 && (Native.Down(0x1B) || Native.Down(0x0D) || Native.Down(0x20) || Native.Down(0x09)); i++) await Task.Delay(20);
        if (_state == State.Recording) return;   // уже началась новая диктовка
        _keys.Clear(Hot.Escape); _keys.Clear(Hot.FinishEnter); _keys.Clear(Hot.FinishSpace); _keys.Clear(Hot.FinishPolish);
    }

    CancellationTokenSource? _polish;
    void Cancel()
    {
        _polish?.Cancel();   // во время правки Esc вставляет текст как есть
        if (_state != State.Recording) return;
        _state = State.Idle; _ = FreeKeysAsync(); _rec.Dispose(); _session?.Cancel(); _session = null; _overlay.Dismiss();
    }

    async Task StopAsync(bool polish = false)
    {
        if (_state != State.Recording) return;
        _state = State.Finishing; _overlay.Process();
        var ses = _session!;
        try
        {
            await Task.Delay(180);   // последний слог ещё в буфере микрофона
            await Task.Run(_rec.Dispose);
            var text = TextPost.Apply(await ses.FinishAsync(), Settings.Current);
            await FreeKeysAsync();
            if (text.Trim().Length == 0) { _overlay.Message("Речь не распознана", "IcMic", "Text2", 1.8); return; }
            string? raw = null, note = null, rich = null;
            if (polish)
            {
                var (better, fail) = await PolishAsync(text);
                if (better != null) { raw = text; text = Rich.Plain(better); rich = Rich.Has(better) ? better : null; } else note = Polisher.Explain(fail);
            }
            await PutAsync(text, true, raw, note, rich);
            Sounds.Stop();
        }
        catch (Exception e) { Paths.LogError("dictation", e); Sounds.Error(); _overlay.Message("Не получилось распознать", "IcWarn", "Danger", 3); }
        finally { _session = null; _state = State.Idle; await FreeKeysAsync(); }
    }

    async Task<(string?, PolishFail)> PolishAsync(string text)
    {
        if (!Polisher.HasKey) return (null, PolishFail.NoKey);
        using var c = _polish = new CancellationTokenSource();
        _overlay.Polishing(); _keys.Set(Hot.Escape, "Escape");
        try { return await Polisher.RunAsync(text, c.Token); }
        finally { _polish = null; await FreeKeysAsync(); }
    }

    /// raw: исходный текст, если вставляется причёсанный. note: что сказать вместо «Вставлено».
    async Task PutAsync(string text, bool remember, string? raw = null, string? note = null, string? rich = null)
    {
        var s = Settings.Current;
        if (remember) History.Add(text, Native.Describe(Native.GetForegroundWindow()).App, raw, rich);
        bool send = remember && s.AutoSend && s.Insert != InsertMode.CopyOnly;
        bool space = s.TrailingSpace && !send && s.Insert != InsertMode.CopyOnly && !text.EndsWith('\n');
        switch (await Inserter.InsertAsync(space ? text + " " : text, s.Insert, rich))
        {
            case InsertResult.Inserted when note != null:
                _overlay.Message(note, "IcInfo", "AccentHi", 3.5); break;
            case InsertResult.Inserted when send:
                await Task.Delay(120);   // программе нужно успеть принять текст
                Inserter.PressEnter(); _overlay.Message("Отправлено", "IcCheck", "Good", .9); break;
            case InsertResult.Inserted: _overlay.Message(raw != null ? "Причёсано и вставлено" : "Вставлено", raw != null ? "IcSpark" : "IcCheck", "Good", .9); break;
            case InsertResult.Copied: _overlay.Message("Скопировано в буфер", "IcCopy", "AccentHi", 1.8); break;
            case InsertResult.CopiedElevated: _overlay.Message("Окно с правами администратора. Нажмите Ctrl+V", "IcCopy", "AccentHi", 4); break;
            default: _overlay.Message("Текст сохранён в истории", "IcClock", "AccentHi", 3); break;
        }
    }

    /// Последний текст сразу в активное окно, буфер обмена остаётся прежним.
    async Task PasteLastAsync()
    {
        if (_state != State.Idle) return;
        if (History.LastText is not { } t) { _overlay.Message("Ещё нет диктовок", "IcClock", "Text2", 1.6); return; }
        _state = State.Finishing;   // второе нажатие не вклинится в ещё не законченную вставку
        try { await PutAsync(t, false, rich: History.LastRich); }
        catch (Exception e) { Paths.LogError("paste-last", e); }
        finally { _state = State.Idle; }
    }

    void CopyLast()
    {
        if (_state != State.Idle) return;
        if (History.LastText is not { } t) _overlay.Message("Ещё нет диктовок", "IcClock", "Text2", 1.6);
        else if (Inserter.Copy(t, History.LastRich)) _overlay.Message("Последний текст скопирован", "IcCopy", "AccentHi", 1.4);
        else _overlay.Message("Буфер обмена занят", "IcWarn", "Danger", 2);
    }

    // ---- окна ----
    void OpenHistory()
    {
        if (_history != null) { _history.Close(); return; }
        if (_state != State.Idle) return;
        var target = Native.GetForegroundWindow();
        _history = new HistoryWindow(); _history.Closed += (_, _) => _history = null;
        _history.Copied += () => _overlay.Message("Скопировано", "IcCopy", "AccentHi", 1.2);
        _history.Insert += async (text, rich, hwnd) =>
        {
            if (Native.IsWindow(hwnd)) Native.SetForegroundWindow(hwnd);
            await Task.Delay(120);
            await PutAsync(text, false, rich: rich);
        };
        _history.Open(target);
    }

    void OpenSettings()
    {
        if (!ModelStore.Ready) { OpenSetup(); return; }
        if (_settings == null) { _settings = new SettingsWindow(); _settings.Closed += (_, _) => _settings = null; _settings.HistoryRequested += OpenHistory; }
        _settings.Show(); if (_settings.WindowState == WindowState.Minimized) _settings.WindowState = WindowState.Normal; _settings.Activate();
    }
    void OpenSetup()
    {
        if (_setup == null) { _setup = new SetupWindow(); _setup.Closed += (_, _) => _setup = null; }
        _setup.Show(); _setup.Activate();
    }

    void ShowMenu()
    {
        var s = Settings.Current; var m = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        MenuItem Add(string t, string key, Action f, bool on = true) { var i = new MenuItem { Header = t, InputGestureText = KeyCaps.PrettyAll(key), IsEnabled = on }; i.Click += (_, _) => f(); m.Items.Add(i); return i; }
        void Line() => m.Items.Add(new Separator { Style = (Style)FindResource("MenuLine") });
        Add(_state == State.Recording ? "Закончить диктовку" : "Начать диктовку", s.DictateKey, Toggle, _state != State.Finishing);
        Line(); Add("История", s.HistoryKey, OpenHistory); Add("Скопировать последний текст", s.CopyLastKey, CopyLast, History.LastText != null);
        Line(); Add("Настройки", "", OpenSettings);
        if (Updater.Ready is { } v) Add($"Обновить до версии {v}", "", () => _ = Updater.InstallAsync("--settings"), _state == State.Idle);
        Add("Выйти", "", Shutdown);
        Native.SetForegroundWindow(_src.Handle);   // иначе меню не закроется щелчком мимо
        m.IsOpen = true;
    }

    // ---- команды из других программ ----
    void Command(string c)
    {
        switch (c)
        {
            case "--toggle": Toggle(); break;
            case "--start": if (_state == State.Idle) Start(); break;
            case "--stop": _ = StopAsync(); break;
            case "--cancel": Cancel(); break;
            case "--history": OpenHistory(); break;
            case "--paste-last": _ = PasteLastAsync(); break;
            case "--copy-last": CopyLast(); break;
            case "--settings": OpenSettings(); break;
            case "--quit": Shutdown(); break;
        }
    }

    static void Send(string cmd)
    {
        try { using var p = new NamedPipeClientStream(".", Pipe, PipeDirection.Out); p.Connect(1500); using var w = new StreamWriter(p); w.WriteLine(cmd); } catch { }
    }

    async void Listen()
    {
        while (true)
        {
            try
            {
                using var p = new NamedPipeServerStream(Pipe, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await p.WaitForConnectionAsync();
                using var r = new StreamReader(p);
                if (await r.ReadLineAsync() is { } c) Command(c);
            }
            catch (Exception e) { Paths.LogError("pipe", e); await Task.Delay(1000); }
        }
    }
}
