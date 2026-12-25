using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Govori.Core;
namespace Govori.UI;

public class Row : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register("Title", typeof(string), typeof(Row), new("", (d, e) => System.Windows.Automation.AutomationProperties.SetName(d, (string)e.NewValue)));
    public static readonly DependencyProperty HintProperty = DependencyProperty.Register("Hint", typeof(string), typeof(Row), new(""));
    public static readonly DependencyProperty FirstProperty = DependencyProperty.Register("First", typeof(bool), typeof(Row), new(false));
    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Hint { get => (string)GetValue(HintProperty); set => SetValue(HintProperty, value); }
    public bool First { get => (bool)GetValue(FirstProperty); set => SetValue(FirstProperty, value); }
}

/// Клавиши сочетания в виде кнопок клавиатуры.
public class KeyCaps : StackPanel
{
    public KeyCaps() { Orientation = Orientation.Horizontal; }
    public double Scale { get; set; } = 1;

    public static string Pretty(string k) => k switch
    {
        "Space" => "Пробел", "Return" => "Enter", "Back" => "Backspace", "OemTilde" or "Oem3" => "`", "OemMinus" => "-", "OemPlus" => "=",
        "OemComma" => ",", "OemPeriod" => ".", "OemQuestion" or "Oem2" => "/", "Oem1" or "OemSemicolon" => ";", "Oem7" or "OemQuotes" => "'",
        "Oem4" or "OemOpenBrackets" => "[", "Oem6" or "OemCloseBrackets" => "]", "Oem5" or "OemPipe" => "\\",
        "Left" => "←", "Right" => "→", "Up" => "↑", "Down" => "↓", "Next" => "PgDn", "PageUp" or "Prior" => "PgUp",
        _ when k.Length == 2 && k[0] == 'D' && char.IsDigit(k[1]) => k[1..], _ => k
    };
    public static string PrettyAll(string combo) => string.Join("+", combo.Split('+').Select(Pretty));

    public void Show(string combo)
    {
        Children.Clear();
        foreach (var k in combo.Split('+', StringSplitOptions.RemoveEmptyEntries))
        {
            var t = new TextBlock { Text = Pretty(k), FontSize = 12.5 * Scale, HorizontalAlignment = HorizontalAlignment.Center };
            t.SetResourceReference(TextBlock.ForegroundProperty, "Text");
            var b = new Border { Child = t, CornerRadius = new(6 * Scale), Padding = new(8 * Scale, 3 * Scale, 8 * Scale, 4 * Scale), Margin = new(Children.Count > 0 ? 4 * Scale : 0, 0, 0, 0), MinWidth = 26 * Scale, BorderThickness = new(1, 1, 1, 2) };
            b.SetResourceReference(Border.BackgroundProperty, "Card"); b.SetResourceReference(Border.BorderBrushProperty, "Edge");
            Children.Add(b);
        }
    }
}

/// Поле записи сочетания клавиш.
public class HotkeyBox : Button
{
    readonly KeyCaps _caps = new();
    string _value = ""; bool _rec;
    public event Action<string>? Recorded;
    public static event Action<bool>? Capturing;

    public HotkeyBox() { SetResourceReference(StyleProperty, typeof(Button)); Padding = new(8, 5, 8, 6); MinWidth = 150; Content = _caps; Click += (_, _) => Begin(); LostKeyboardFocus += (_, _) => End(); }
    public string Value { get => _value; set { _value = value; Refresh(); } }

    void Refresh()
    {
        if (_value.Length == 0) Content = "Не задано";
        else { _caps.Show(_value); Content = _caps; }
    }
    void Begin() { _rec = true; Content = "Нажмите сочетание…"; Focus(); Capturing?.Invoke(true); }
    void End() { if (!_rec) return; _rec = false; Refresh(); Capturing?.Invoke(false); }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (!_rec) { base.OnPreviewKeyDown(e); return; }
        e.Handled = true;
        var k = e.Key == Key.System ? e.SystemKey : e.Key;
        if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin or Key.ImeProcessed or Key.DeadCharProcessed) return;
        var m = Keyboard.Modifiers;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) m |= ModifierKeys.Windows;
        if (m == 0 && k == Key.Escape) { End(); return; }
        if (m == 0 && k is Key.Back or Key.Delete && m == 0) { _value = ""; End(); Recorded?.Invoke(""); return; }
        // Одиночная буква отняла бы её у всех программ, поэтому без модификатора годятся только F-клавиши.
        bool fn = k is >= Key.F1 and <= Key.F24 or Key.Pause or Key.Scroll;
        if (m is 0 or ModifierKeys.Shift && !fn) { Content = "Добавьте Ctrl, Alt или Win"; return; }
        var s = (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Windows) ? "Win+" : "") + k;
        _value = s; End(); Recorded?.Invoke(s);
    }
}

/// Живая волна: каждый столбик показывает громкость за 80 мс.
public class Waveform : FrameworkElement
{
    readonly float[] _v = new float[64]; float _acc; int _n; double _phase; DateTime _last = DateTime.UtcNow;
    public bool Busy { get; set; }
    public static readonly DependencyProperty LiveBrushProperty = DependencyProperty.Register("LiveBrush", typeof(Brush), typeof(Waveform), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty QuietBrushProperty = DependencyProperty.Register("QuietBrush", typeof(Brush), typeof(Waveform), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public Brush LiveBrush { get => (Brush)GetValue(LiveBrushProperty); set => SetValue(LiveBrushProperty, value); }
    public Brush QuietBrush { get => (Brush)GetValue(QuietBrushProperty); set => SetValue(QuietBrushProperty, value); }

    public void Reset() { Array.Clear(_v); _n = 0; _acc = 0; Busy = false; InvalidateVisual(); }
    public void Push(float level)
    {
        _acc = Math.Max(_acc, level);
        if (++_n < 2) return;
        Array.Copy(_v, 0, _v, 1, _v.Length - 1); _v[0] = _acc; _acc = 0; _n = 0; _last = DateTime.UtcNow;
    }
    public void Tick() { _phase += 0.16; InvalidateVisual(); }

    protected override void OnRender(DrawingContext d)
    {
        const double pitch = 6, w = 3;
        double h = ActualHeight, mid = h / 2, shift = Busy ? 0 : Math.Min(1, (DateTime.UtcNow - _last).TotalMilliseconds / 80) * pitch;
        int count = (int)(ActualWidth / pitch);
        for (int i = 0; i < count && i < _v.Length; i++)
        {
            double x = ActualWidth - w - i * pitch - shift; if (x < 0) break;
            double v = Busy ? 0.16 + 0.3 * Math.Pow(Math.Max(0, Math.Sin(_phase + i * 0.28)), 3) : _v[i];
            double bar = Math.Max(3, v * h);
            // К левому краю волна плавно гаснет
            d.PushOpacity(Busy ? 1 : Math.Min(1, 0.15 + x / (ActualWidth * 0.35)));
            d.DrawRoundedRectangle(v > 0.14 || Busy ? LiveBrush : QuietBrush, null, new Rect(x, mid - bar / 2, w, bar), 1.5, 1.5);
            d.Pop();
        }
    }
}

static class Win
{
    /// Окно без стандартной рамки, но с системной тенью и скруглением Windows 11.
    public static void Setup(Window w, double caption)
    {
        w.WindowStyle = WindowStyle.None; w.ResizeMode = ResizeMode.CanMinimize;
        WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = caption, GlassFrameThickness = new(0, 0, 0, 1), ResizeBorderThickness = new(0), CornerRadius = new(0), UseAeroCaptionButtons = false });
        w.SourceInitialized += (_, _) => Dwm(w);
        w.SetResourceReference(Control.BackgroundProperty, "Bg"); w.SetResourceReference(Control.ForegroundProperty, "Text");
        w.SetResourceReference(Control.FontFamilyProperty, "UiFont");
        TextOptions.SetTextFormattingMode(w, TextFormattingMode.Ideal);
        w.UseLayoutRounding = true;
    }
    public static void Dwm(Window w)
    {
        var h = new WindowInteropHelper(w).Handle; int round = 2, dark = Theme.IsDark ? 1 : 0;
        Native.DwmSetWindowAttribute(h, 33, ref round, 4); Native.DwmSetWindowAttribute(h, 20, ref dark, 4);
    }
}

static class Theme
{
    public static bool IsDark { get; private set; }
    static ResourceDictionary? _cur;
    public static void Apply()
    {
        bool dark = Settings.Current.Theme switch { AppTheme.Dark => true, AppTheme.Light => false, _ => SystemDark() };
        if (_cur != null && dark == IsDark) return;
        IsDark = dark;
        var d = new ResourceDictionary { Source = new Uri($"pack://application:,,,/UI/{(dark ? "Dark" : "Light")}.xaml") };
        var m = Application.Current.Resources.MergedDictionaries;
        m.Add(d); if (_cur != null) m.Remove(_cur); _cur = d;
        foreach (Window w in Application.Current.Windows) if (new WindowInteropHelper(w).Handle != 0) Win.Dwm(w);
    }
    static bool SystemDark()
    {
        try { return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0; } catch { return false; }
    }
}
