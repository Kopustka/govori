using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Govori.Core;
using Govori.UI;
using NAudio.Wave;
namespace Govori;

/// Режимы без интерфейса: расшифровка файлов и снимки окон для проверки вёрстки.
static class Tools
{
    public static async Task RunAsync(App app, string[] a)
    {
        int code = 0;
        try { if (a[0] == "--transcribe") code = await Transcribe(a[1..]); else await Shots(a[1]); }
        catch (Exception e) { Paths.LogError("tool", e); code = 1; }
        app.Shutdown(code);
    }

    /// Govori.exe --transcribe a.wav b.wav [--out result.txt]
    static async Task<int> Transcribe(string[] a)
    {
        Native.AttachConsole(-1);
        int o = Array.IndexOf(a, "--out"); string? dst = o >= 0 ? a[o + 1] : null;
        using TextWriter w = dst != null ? new StreamWriter(dst, false, new UTF8Encoding(false)) : new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
        if (!ModelStore.Ready) { w.WriteLine("Модель не скачана: запустите Говори обычным способом."); return 2; }
        foreach (var f in o >= 0 ? a[..o] : a)
        {
            float[] x;
            using (var r = new WaveFileReader(f))
            {
                var s = r.ToSampleProvider(); int ch = s.WaveFormat.Channels, rate = s.WaveFormat.SampleRate;
                var all = new List<float>(); var b = new float[rate * ch]; int n;
                while ((n = s.Read(b, 0, b.Length)) > 0) for (int i = 0; i + ch <= n; i += ch) { float v = 0; for (int c = 0; c < ch; c++) v += b[i + c]; all.Add(v / ch); }
                x = rate == 16000 ? all.ToArray() : Resample(all, rate);
            }
            var t = System.Diagnostics.Stopwatch.StartNew();
            var ses = new Session(false);
            for (int i = 0; i < x.Length; i += 640) ses.Push(x[i..Math.Min(x.Length, i + 640)]);
            var text = await ses.FinishAsync();
            w.WriteLine(dst != null ? $"{f}\t{x.Length / 16000.0:0.00}\t{t.Elapsed.TotalSeconds:0.000}\t{text}" : text);
        }
        return 0;
    }

    static float[] Resample(List<float> x, int rate)
    {
        double k = rate / 16000.0; int half = Math.Max(1, (int)Math.Ceiling(k)); var y = new float[(int)(x.Count / k)];
        for (int i = 0; i < y.Length; i++)
        {
            double p = i * k, s = 0, ws = 0;
            for (int j = (int)p - half; j <= (int)p + half + 1; j++) { if (j < 0 || j >= x.Count) continue; double w = Math.Max(0, 1 - Math.Abs(j - p) / Math.Max(1, k)); s += w * x[j]; ws += w; }
            y[i] = (float)(ws > 0 ? s / ws : 0);
        }
        return y;
    }

    static async Task Shots(string dir)
    {
        Directory.CreateDirectory(dir);
        History.Demo(new()
        {
            new() { Time = DateTime.Now.AddMinutes(-4), App = "Telegram Desktop", Raw = "…", Text = "Привет! Давай созвонимся завтра после обеда. I will send you the link in the morning." },
            new() { Time = DateTime.Now.AddMinutes(-31), App = "Visual Studio Code", Text = "Нужно сделать code review и смержить pull request в main до конца дня." },
            new() { Time = DateTime.Now.AddHours(-26), App = "Google Chrome", Text = "Основная идея доклада в том, что рынок меняется быстрее, чем компании успевают перестраиваться. Поэтому дальше я покажу три примера и на каждом разберу, что именно пошло не так, а что получилось хорошо." },
            new() { Time = DateTime.Now.AddDays(-3), App = "Microsoft Word", Text = "Let's start with the introduction and then move on to the main part." },
        });
        var s = Settings.Current;
        s.Replacements = new() { new() { From = "пул реквест", To = "pull request" }, new() { From = "гитхаб", To = "GitHub" } };
        foreach (var mode in new[] { AppTheme.Light, AppTheme.Dark })
        {
            s.Theme = mode; Theme.Apply(); var p = Path.Combine(dir, mode.ToString().ToLower() + "-");
            var o = new OverlayWindow(); o.Listen(); o.DemoWave(); await Wait(500); Save(o.ShotRoot, p + "capsule.png", mode);
            o.Preview("Привет! Давай созвонимся завтра после обеда. I will send you the link in the morning, а документы пришлю сегодня вечером.", 'r'); await Wait(600); Save(o.ShotRoot, p + "capsule-text.png", mode);
            o.Process(); await Wait(400); Save(o.ShotRoot, p + "capsule-busy.png", mode);
            o.Polishing(); await Wait(200); Save(o.ShotRoot, p + "capsule-polish.png", mode);
            o.Message("Вставлено", "IcCheck", "Good", 5); await Wait(500); Save(o.ShotRoot, p + "capsule-done.png", mode);
            o.Message("Окно с правами администратора. Нажмите Ctrl+V", "IcCopy", "AccentHi", 5); await Wait(500); Save(o.ShotRoot, p + "capsule-admin.png", mode); o.Close();
            var h = new HistoryWindow(); h.Show(); await Wait(400); Save((FrameworkElement)h.Content, p + "history.png", null); h.Close();
            var w = new SettingsWindow(); w.Show();
            for (int i = 0; i < 6; i++) { w.Page(i); await Wait(350); Save((FrameworkElement)w.Content, p + "settings" + i + ".png", null); }
            w.Page(3); w.PromptShot(); await Wait(350); Save((FrameworkElement)w.Content, p + "settings-prompt.png", null);
            w.Close();
            var u = new SetupWindow(); u.Show(); await Wait(300);
            if (!ModelStore.Ready) { u.Progress(96_000_000); await Wait(200); Save((FrameworkElement)u.Content, p + "setup.png", null); u.Ready(); }
            await Wait(300); Save((FrameworkElement)u.Content, p + "ready.png", null); u.Close();
        }
    }
    static Task Wait(int ms) => Task.Delay(ms);

    static void Save(FrameworkElement e, string path, AppTheme? desk)
    {
        const double k = 2; e.UpdateLayout();
        var v = new DrawingVisual(); var r = new Rect(0, 0, e.ActualWidth, e.ActualHeight);
        using (var d = v.RenderOpen())
        {
            d.DrawRectangle(desk != null ? new LinearGradientBrush(Color.FromRgb(0x7F, 0xA6, 0xC9), Color.FromRgb(0xE6, 0xC3, 0xA6), 30) : (Brush)Application.Current.FindResource("Bg"), null, r);
            d.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = r }, null, r);
        }
        var b = new RenderTargetBitmap((int)(r.Width * k), (int)(r.Height * k), 96 * k, 96 * k, PixelFormats.Pbgra32); b.Render(v);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using var f = File.Create(path); enc.Save(f);
    }
}
