using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Govori.Core;
namespace Govori.UI;

/// Панель в духе Spotlight: поиск сверху, управление с клавиатуры.
public partial class HistoryWindow : Window
{
    record Item(HistoryEntry E)
    {
        public string OneLine { get; } = E.Text.Replace("\n\n", " ¶ ").Replace('\n', ' ').Trim();
        public string Meta { get; } = When(E.Time) + (E.App.Length > 0 ? "  ·  " + E.App : "") + (E.Raw != null ? "  ·  причёсано" : "");
        static readonly System.Globalization.CultureInfo Ru = new("ru-RU");
        static string When(DateTime t) => (DateTime.Today - t.Date).Days switch
        { 0 => "Сегодня, " + t.ToString("HH:mm"), 1 => "Вчера, " + t.ToString("HH:mm"), _ => t.ToString(t.Year == DateTime.Today.Year ? "d MMMM, HH:mm" : "d MMMM yyyy, HH:mm", Ru) };
    }

    nint _target; bool _closing; UIElement[] _rawHint = [];
    public event Action<string, string?, nint>? Insert;
    public event Action? Copied;

    public HistoryWindow()
    {
        InitializeComponent(); Win.Setup(this, 0);
        Query.TextChanged += (_, _) => { Placeholder.Visibility = Query.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; Fill(); };
        Deactivated += (_, _) => Close2(false);
        List.MouseDoubleClick += (_, e) => { if (ItemsControl.ContainerFromElement(List, (DependencyObject)e.OriginalSource) is ListBoxItem) Use(); };
        Closing += (_, _) => _closing = true;
        foreach (var (k, t) in new[] { ("Enter", "вставить"), ("Shift+Enter", "как сказано"), ("Ctrl+C", "скопировать"), ("Delete", "удалить") })
        {
            var c = new KeyCaps { Scale = .86, Margin = new(16, 0, 6, 0) }; c.Show(k);
            var tb = new TextBlock { Text = t, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }; tb.SetResourceReference(TextBlock.ForegroundProperty, "Text2");
            Hints.Children.Add(c); Hints.Children.Add(tb);
            if (k == "Shift+Enter") { _rawHint = new UIElement[] { c, tb }; }
        }
        List.SelectionChanged += (_, _) => { foreach (var x in _rawHint) x.Visibility = List.SelectedItem is Item { E.Raw: not null } ? Visibility.Visible : Visibility.Collapsed; };
        foreach (var x in _rawHint) x.Visibility = Visibility.Collapsed;
        Fill();
    }

    public void Open(nint target)
    {
        _target = target;
        var mon = Native.MonitorFromWindow(target, 2); var mi = new Native.MONITORINFO { Size = 40 }; Native.GetMonitorInfoW(mon, ref mi);
        double k = Native.GetDpiForMonitor(mon, 0, out var dx, out _) == 0 ? dx / 96.0 : 1;
        int w = (int)(Width * k), h = (int)(Height * k);
        var hw = new WindowInteropHelper(this).EnsureHandle();
        for (int i = 0; i < 2; i++) Native.SetWindowPos(hw, -1, (mi.Work.L + mi.Work.R - w) / 2, mi.Work.T + (mi.Work.B - mi.Work.T - h) * 2 / 5, w, h, 0x10);
        Show(); Activate(); Query.Focus();
    }

    /// Возвращает фокус туда, откуда панель открыли, если её не закрыли щелчком мимо.
    void Close2(bool back = true)
    {
        if (_closing) return;
        _closing = true;
        if (back && Native.IsWindow(_target)) Native.SetForegroundWindow(_target);
        Close();
    }

    void Fill(int select = 0)
    {
        var q = Query.Text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var items = History.Items.Where(e => q.All(w => e.Text.Contains(w, StringComparison.CurrentCultureIgnoreCase))).Select(e => new Item(e)).ToList();
        List.ItemsSource = items; List.SelectedIndex = Math.Min(select, items.Count - 1);
        if (List.SelectedItem != null) List.ScrollIntoView(List.SelectedItem);
        Count.Text = items.Count == 0 ? "" : $"{items.Count} {Plural(items.Count, "запись", "записи", "записей")}";
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyTitle.Text = q.Length > 0 ? "Ничего не найдено" : "Здесь появятся ваши диктовки";
        EmptyText.Text = q.Length > 0 ? "Попробуйте другое слово" : !Settings.Current.KeepHistory ? "Сейчас история выключена в настройках"
            : Settings.Current.DictateKey.Length > 0 ? $"Нажмите {KeyCaps.PrettyAll(Settings.Current.DictateKey)} и начните говорить" : "Задайте сочетание для диктовки в настройках";
    }

    public static string Plural(int n, string a, string b, string c) => (n % 100) is >= 11 and <= 14 ? c : (n % 10) switch { 1 => a, >= 2 and <= 4 => b, _ => c };

    void Use(bool raw = false) { if (List.SelectedItem is Item i) { var t = _target; Close2(); bool said = raw && i.E.Raw != null; Insert?.Invoke(said ? i.E.Raw! : i.E.Text, said ? null : i.E.Rich, t); } }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        int n = List.Items.Count; e.Handled = true;
        switch (e.Key)
        {
            case Key.Escape: if (Query.Text.Length > 0) Query.Clear(); else Close2(); break;
            case Key.Down when n > 0: Move(1); break;
            case Key.Up when n > 0: Move(-1); break;
            case Key.PageDown when n > 0: Move(5); break;
            case Key.PageUp when n > 0: Move(-5); break;
            case Key.Enter: Use(Keyboard.Modifiers == ModifierKeys.Shift); break;
            case Key.C when Keyboard.Modifiers == ModifierKeys.Control && Query.SelectionLength == 0:
                if (List.SelectedItem is Item c && Inserter.Copy(c.E.Text, c.E.Rich)) { Close2(); Copied?.Invoke(); } break;
            case Key.Delete when Query.CaretIndex == Query.Text.Length && Query.SelectionLength == 0:
                if (List.SelectedItem is Item d) { int at = List.SelectedIndex; History.Remove(d.E); Fill(at); } break;
            default: e.Handled = false; break;
        }
        if (!e.Handled) base.OnPreviewKeyDown(e);
    }
    void Move(int by) { List.SelectedIndex = Math.Clamp(List.SelectedIndex + by, 0, List.Items.Count - 1); List.ScrollIntoView(List.SelectedItem); }
}
