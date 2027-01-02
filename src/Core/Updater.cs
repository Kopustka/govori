using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
namespace Govori.Core;

/// Обновления с GitHub: проверить, скачать, сверить SHA-256, поставить и открыться снова.
/// Ставит тот же патч, что и вручную. Если библиотеки изменились и патч не подходит, полный установщик.
static class Updater
{
    /// Только для проверок (tests/update.sh): свой сервер и короткие паузы.
    static readonly string? Test = Environment.GetEnvironmentVariable("GOVORI_UPDATE_URL");
    static readonly string Api = Test ?? "https://api.github.com/repos/Kopustka/govori/releases/latest";
    static readonly string Files = Test ?? "https://github.com/Kopustka/govori/releases/download/";
    public static readonly TimeSpan Tick = TimeSpan.FromSeconds(Test == null ? 30 : 1);
    static readonly TimeSpan Every = TimeSpan.FromHours(6), Away = TimeSpan.FromSeconds(Test == null ? 120 : 4);

    record Asset(string Name, string Url, string Sha);
    static Asset? _patch, _setup; static string? _file; static DateTime _next = DateTime.UtcNow + Tick; static bool _busy;

    public static Version Current { get; } = new(typeof(Updater).Assembly.GetName().Version!.ToString(3));
    public static Version? Ready { get; private set; }
    public static string Status { get; private set; } = "Ещё не проверялись";
    public static event Action? Changed;
    static void Say(string s) { Status = s; Changed?.Invoke(); }

    static string Folder => Path.Combine(Paths.Data, "update");
    /// Копию, запущенную не из папки установки, установщик не обновит.
    static bool Installed => string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Govori"), StringComparison.OrdinalIgnoreCase);

    /// Вызывается по таймеру. free: программа ничем не занята и её окна закрыты.
    public static async Task TickAsync(bool free)
    {
        if (!Settings.Current.AutoUpdate || _busy || !Installed) return;
        if (Ready == null && DateTime.UtcNow >= _next) await CheckAsync();
        // Неудачную версию сами второй раз не ставим, иначе программа перезапускалась бы по кругу.
        else if (Ready != null && free && Idle() >= Away && Settings.Current.UpdateTried != Ready.ToString()) await InstallAsync("--updated");
    }

    public static async Task CheckAsync()
    {
        if (_busy) return;
        if (!Installed) { Say("Эта копия запущена не из папки установки, поэтому сама не обновится"); return; }
        _busy = true; _next = DateTime.UtcNow + Every; Say("Проверяю…");
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) }; http.DefaultRequestHeaders.UserAgent.ParseAdd("Govori");
            using var d = JsonDocument.Parse(await http.GetStringAsync(Api));
            var v = new Version(d.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v'));
            if (v <= Current) { Ready = null; try { Directory.Delete(Folder, true); } catch (IOException) { } Say("Установлена последняя версия"); return; }
            var all = d.RootElement.GetProperty("assets").EnumerateArray().Select(a => new Asset(a.GetProperty("name").GetString()!, a.GetProperty("browser_download_url").GetString()!,
                a.TryGetProperty("digest", out var s) ? s.GetString() ?? "" : "")).ToList();
            _patch = all.Find(a => a.Name == $"Govori-Patch-{v}.exe"); _setup = all.Find(a => a.Name == "Govori-Setup.exe");
            if ((_patch ?? _setup) is not { } best) { Say("Установлена последняя версия"); return; }   // релиз ещё выкладывается
            Say($"Скачиваю версию {v}…");
            _file = await LoadAsync(http, best); Ready = v;
            Say(Settings.Current.AutoUpdate && Settings.Current.UpdateTried != v.ToString() ? $"Версия {v} скачана и установится сама, когда вы отойдёте от компьютера" : $"Версия {v} скачана");
        }
        catch (Exception e) { Paths.LogError("update", e); Say(e is InvalidDataException ? "Файл обновления повреждён, попробую позже" : "Не удалось проверить: нет связи с GitHub"); }
        finally { _busy = false; }
    }

    static async Task<string> LoadAsync(HttpClient http, Asset a)
    {
        if (!a.Url.StartsWith(Files, StringComparison.Ordinal)) throw new InvalidDataException("чужой адрес файла");
        if (!a.Sha.StartsWith("sha256:")) throw new InvalidDataException("нет контрольной суммы");
        Directory.CreateDirectory(Folder); var dst = Path.Combine(Folder, a.Name); var tmp = dst + ".part";
        if (File.Exists(dst) && await HashAsync(dst) == a.Sha[7..]) return dst;
        using (var r = await http.GetAsync(a.Url, HttpCompletionOption.ResponseHeadersRead))
        {
            r.EnsureSuccessStatusCode();
            using var f = File.Create(tmp); await r.Content.CopyToAsync(f);
        }
        if (await HashAsync(tmp) != a.Sha[7..]) { File.Delete(tmp); throw new InvalidDataException("файл обновления повреждён"); }
        File.Move(tmp, dst, true);
        return dst;
    }
    static async Task<string> HashAsync(string p) { using var f = File.OpenRead(p); return Convert.ToHexStringLower(await SHA256.HashDataAsync(f)); }

    /// reopen: с какой командой открыться после обновления. При успехе установщик закроет эту программу раньше, чем метод вернётся.
    public static async Task InstallAsync(string reopen)
    {
        if (_busy || Ready == null || _file == null) return;
        _busy = true;
        try
        {
            Settings.Current.UpdateTried = Ready.ToString(); Settings.Current.Save();
            Say($"Устанавливаю версию {Ready}…");
            int code = await RunAsync(_file, reopen);
            if (code != 0 && _setup != null && !_file.EndsWith(_setup.Name))
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
                _file = await LoadAsync(http, _setup); code = await RunAsync(_file, reopen);
            }
            throw new InvalidOperationException($"установщик закончил с кодом {code}");
        }
        catch (Exception e) { Paths.LogError("update", e); Say($"Версия {Ready} не установилась. Попробуйте ещё раз"); }
        finally { _busy = false; }
    }
    static async Task<int> RunAsync(string file, string reopen)
    {
        using var p = Process.Start(new ProcessStartInfo(file, $"/S /UPDATE={reopen}") { UseShellExecute = false })!;
        await p.WaitForExitAsync(); return p.ExitCode;
    }

    struct LASTINPUTINFO { public uint Size, Time; }
    [DllImport("user32")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);
    static TimeSpan Idle()
    {
        var i = new LASTINPUTINFO { Size = 8 };
        return GetLastInputInfo(ref i) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - i.Time)) : TimeSpan.Zero;
    }
}
