using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Govori.Core;
namespace Govori.UI;

/// Капсула диктовки. Никогда не забирает фокус у программы, в которую идёт ввод.
public partial class OverlayWindow : Window
{
    readonly DispatcherTimer _tick = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    readonly DispatcherTimer _hide = new();
    DateTime _started; int _gen; nint _h;
    public event Action? Cancelled, Done, Polish;

    static bool Motion => SystemParameters.ClientAreaAnimation;
    static readonly IEasingFunction Out = new ExponentialEase { Exponent = 6, EasingMode = EasingMode.EaseOut };

    public OverlayWindow()
    {
        InitializeComponent();
        _tick.Tick += (_, _) => { Wave.Tick(); if (!Wave.Busy) SetClock(DateTime.UtcNow - _started); };
        _hide.Tick += (_, _) => { _hide.Stop(); Dismiss(); };
        CancelBtn.Click += (_, _) => Cancelled?.Invoke();
        PolishBtn.Click += (_, _) => Polish?.Invoke();
        DoneBtn.Click += (_, _) => Done?.Invoke();
        SourceInitialized += (_, _) =>
        {
            _h = new WindowInteropHelper(this).Handle;
            // NOACTIVATE | TOOLWINDOW: не перехватывать ввод и не показываться в Alt+Tab
            Native.SetWindowLongPtr(_h, -20, Native.GetWindowLongPtr(_h, -20) | 0x08000000 | 0x80);
            HwndSource.FromHwnd(_h).AddHook((nint h, int m, nint w, nint l, ref bool handled) => { if (m == 0x21) { handled = true; return 3; } return 0; });
        };
    }

    void SetClock(TimeSpan t) => Clock.Text = $"{(int)t.TotalMinutes}:{t.Seconds:00}";

    public void Listen()
    {
        _gen++; _hide.Stop(); _started = DateTime.UtcNow; SetClock(TimeSpan.Zero);
        Draft.Text = ""; LangText.Text = "";
        TextHost.BeginAnimation(HeightProperty, null); TextHost.Height = 0;
        Root.BeginAnimation(WidthProperty, null); Root.Width = 336;
        Live.Visibility = Visibility.Visible; Note.Visibility = Visibility.Collapsed; Live.Opacity = 1;
        CancelBtn.IsEnabled = DoneBtn.IsEnabled = PolishBtn.IsEnabled = true;
        Wave.Reset(); Appear(); _tick.Start();
    }

    public void Level(float v) { if (!Wave.Busy) Wave.Push(v); }

    public void Preview(string text, char? lang)
    {
        if (lang != null) LangText.Text = lang == 'r' ? "RU" : "EN";
        Draft.Text = text;
        Draft.Measure(new Size(460 - 46, double.PositiveInfinity));
        double h = Math.Min(3, Math.Max(1, Math.Round(Draft.DesiredSize.Height / 21))) * 21 + 14;
        Go(Root, WidthProperty, 460, 320); Go(TextHost, HeightProperty, h, 320);
    }

    public void Process() { Wave.Busy = true; DoneBtn.IsEnabled = PolishBtn.IsEnabled = CancelBtn.IsEnabled = false; }

    /// Текст готов и правится в сети. Крестик и Esc вставят его как есть.
    public void Polishing() { LangText.Text = ""; Clock.Text = "Причёсываю…"; CancelBtn.IsEnabled = true; }

    public void Message(string text, string icon, string brush, double seconds)
    {
        _gen++; _tick.Stop();
        Live.Visibility = Visibility.Collapsed; Note.Visibility = Visibility.Visible;
        NoteIcon.Data = (Geometry)FindResource(icon); NoteIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, brush);
        NoteText.Text = text;
        Note.Measure(new Size(double.PositiveInfinity, 48));
        Go(TextHost, HeightProperty, 0, 240); Go(Root, WidthProperty, Math.Clamp(Note.DesiredSize.Width + 26, 150, 500), 280);
        Appear();
        _hide.Interval = TimeSpan.FromSeconds(seconds); _hide.Start();
    }

    void Appear()
    {
        if (!IsVisible) Show();
        Place();
        Go(Root, OpacityProperty, 1, 160);
        Go(Sc, ScaleTransform.ScaleXProperty, 1, 300); Go(Sc, ScaleTransform.ScaleYProperty, 1, 300); Go(Tr, TranslateTransform.YProperty, 0, 300);
    }

    public void Dismiss()
    {
        int g = ++_gen; _tick.Stop();
        Go(Sc, ScaleTransform.ScaleXProperty, .94, 180); Go(Sc, ScaleTransform.ScaleYProperty, .94, 180); Go(Tr, TranslateTransform.YProperty, _top ? -10 : 10, 180);
        var a = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
        a.Completed += (_, _) => { if (g == _gen) Hide(); };
        Root.BeginAnimation(OpacityProperty, a);
    }

    /// Анимация всегда стартует с текущего значения, поэтому её можно прервать в любой момент.
    static void Go(IAnimatable o, DependencyProperty p, double to, int ms)
    {
        if (!Motion && p != OpacityProperty) ms = 1;
        o.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Out });
    }

    bool _top;
    void Place()
    {
        var fg = Native.GetForegroundWindow();
        var mon = Native.MonitorFromWindow(fg, 2);
        var mi = new Native.MONITORINFO { Size = 40 }; Native.GetMonitorInfoW(mon, ref mi);
        double k = Native.GetDpiForMonitor(mon, 0, out var dx, out _) == 0 ? dx / 96.0 : 1;
        int w = (int)(Width * k), h = (int)(Height * k), x = (mi.Work.L + mi.Work.R - w) / 2, y = mi.Work.B - h;
        _top = false;
        var place = Settings.Current.Place;
        if (place == OverlayPlace.Top) { _top = true; y = mi.Work.T; }
        else if (place == OverlayPlace.Caret && Caret(fg) is { } c)
        {
            x = Math.Clamp(c.X - w / 2, mi.Work.L, Math.Max(mi.Work.L, mi.Work.R - w));
            _top = c.Bottom + h < mi.Work.B;
            y = _top ? c.Bottom - (int)(10 * k) : c.Top - h + (int)(20 * k);
        }
        Root.VerticalAlignment = _top ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        Root.RenderTransformOrigin = new(.5, _top ? 0 : 1);
        // Второй вызов нужен, если первый перенёс окно на экран с другим масштабом.
        for (int i = 0; i < 2; i++) Native.SetWindowPos(_h, -1, x, y, w, h, 0x10);
    }

    static (int X, int Top, int Bottom)? Caret(nint fg)
    {
        var g = new Native.GUITHREADINFO(); g.Size = System.Runtime.InteropServices.Marshal.SizeOf(g);
        if (!Native.GetGUIThreadInfo(Native.GetWindowThreadProcessId(fg, out _), ref g) || g.Caret == 0) return null;
        var a = new Native.POINT { X = g.CaretRect.L, Y = g.CaretRect.T }; var b = new Native.POINT { X = g.CaretRect.L, Y = g.CaretRect.B };
        Native.ClientToScreen(g.Caret, ref a); Native.ClientToScreen(g.Caret, ref b);
        return b.Y <= a.Y ? null : (a.X, a.Y, b.Y);
    }

    internal FrameworkElement ShotRoot => (FrameworkElement)Content;
    internal void DemoWave() { var r = new Random(4); for (int i = 0; i < 128; i++) Wave.Push((float)Math.Abs(Math.Sin(i / 9.0) * (.35 + .6 * r.NextDouble()))); }
}
