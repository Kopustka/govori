using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Govori.Core;

public enum PolishFail { None, NoKey, BadKey, Limit, TooLong, Offline, Slow, NoModel, Cancelled, Odd }

/// Причёсывание: готовый текст правит языковая модель в Groq. Звук никуда не уходит.
/// Отправка идёт только по явному действию пользователя и только с его ключом.
static class Polisher
{
    const string DefaultUrl = "https://api.groq.com/openai/v1", DefaultModel = "qwen/qwen3.8-27b";
    public const int TimeoutSec = 20;
    static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    public static readonly string DefaultPrompt = Load();
    static bool Custom => Settings.Current.PolishPrompt.Length > 0;
    /// Действующая инструкция. Пустая или совпадающая со стандартной не сохраняется.
    public static string Prompt
    {
        get => Custom ? Settings.Current.PolishPrompt : DefaultPrompt;
        set { var v = value.Replace("\r\n", "\n").Trim(); Settings.Current.PolishPrompt = v == DefaultPrompt ? "" : v; }
    }
    static string Load() { using var r = new System.IO.StreamReader(typeof(Polisher).Assembly.GetManifestResourceStream("polish-prompt.txt")!); return r.ReadToEnd().Replace("\r\n", "\n").Trim(); }

    /// Подсказка после текста: сколько примерно должно остаться и на каком языке отвечать. То же самое в tests/polish-eval/run.py.
    static string Hint(string raw)
    {
        int n = raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        var s = Custom ? "\n\nЕсли инструкция не требует другого языка:" : n < 60 ? "" : $"\n\nВ диктовке {n} слов. В готовом тексте обычно остаётся {n / 2}–{n * 9 / 10}: чем сбивчивее речь, тем меньше, но мысли и детали остаются все.";
        return English(raw) ? s + "\n\nThe dictation is in English. Write the whole answer in English, headings included. Do not translate it into Russian."
            : Latin(raw) * 5 > Cyrillic(raw) ? s + "\n\nВ диктовке смешаны русский и английский. Каждое предложение оставь на том языке, на котором оно сказано: Russian sentences stay in Russian, English sentences stay in English." : Custom ? "" : s;
    }
    static int Cyrillic(string s) => s.Count(c => c is >= 'а' and <= 'я' or >= 'А' and <= 'Я' or 'ё' or 'Ё');
    static int Latin(string s) => s.Count(char.IsAsciiLetter);
    static bool English(string s) => Cyrillic(s) * 10 < Latin(s);
    /// Ни один из языков диктовки не должен пропасть: это значило бы, что модель перевела текст.
    static bool Kept(int was, int now) => was < 20 || now * 4 >= was;

    // ---- ключ ----
    public static bool HasKey => Settings.Current.PolishKey.Length > 0;

    /// Ключ шифрует сама Windows (DPAPI): расшифровать его может только эта учётная запись.
    public static string Key
    {
        get
        {
            if (!HasKey) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Settings.Current.PolishKey), null, DataProtectionScope.CurrentUser)); }
            catch (Exception e) { Paths.LogError("polish-key", e); return ""; }
        }
        set
        {
            Settings.Current.PolishKey = value.Length == 0 ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));
            Settings.Current.Save();
        }
    }

    static Uri Url(string path)
    {
        var s = Settings.Current.PolishUrl.Trim().TrimEnd('/');
        var u = new Uri((s.Length > 0 ? s : DefaultUrl) + path);
        // Ключ нельзя отправлять открытым текстом никуда, кроме своего компьютера.
        if (u.Scheme != "https" && !u.IsLoopback) throw new InvalidOperationException("PolishUrl: нужен https");
        return u;
    }

    static HttpRequestMessage Request(HttpMethod m, string path, string key) => new(m, Url(path)) { Headers = { Authorization = new AuthenticationHeaderValue("Bearer", key) } };

    static PolishFail Fail(HttpStatusCode c) => (int)c switch { 401 or 403 => PolishFail.BadKey, 429 => PolishFail.Limit, 413 => PolishFail.TooLong, >= 500 => PolishFail.Offline, _ => PolishFail.Odd };

    /// Бесплатная проверка: список моделей не тратит лимит на тексты.
    public static async Task<PolishFail> CheckAsync(string key)
    {
        // Заголовок принимает только обычные символы; русская буква в ключе означает, что скопировали не то.
        if (key.Any(c => c is <= ' ' or > '~')) return PolishFail.BadKey;
        try
        {
            using var t = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var q = Request(HttpMethod.Get, "/models", key); using var r = await Http.SendAsync(q, t.Token);
            return r.IsSuccessStatusCode ? PolishFail.None : Fail(r.StatusCode);
        }
        catch (Exception e) { Paths.LogError("polish-check", e); return PolishFail.Offline; }
    }

    // ---- правка ----
    public static async Task<(string? Text, PolishFail Fail)> RunAsync(string raw, CancellationToken cancel)
    {
        var key = Key;
        if (key.Length == 0) return (null, PolishFail.NoKey);
        using var t = CancellationTokenSource.CreateLinkedTokenSource(cancel); t.CancelAfter(TimeSpan.FromSeconds(TimeoutSec));
        try
        {
            using var q = Request(HttpMethod.Post, "/chat/completions", key);
            var body = new Dictionary<string, object>
            {
                ["model"] = Settings.Current.PolishModel.Length > 0 ? Settings.Current.PolishModel : DefaultModel,
                ["messages"] = new object[] { new { role = "system", content = Prompt }, new { role = "user", content = "<диктовка>\n" + raw + "\n</диктовка>" + Hint(raw) } },
                // Запас на ответ входит в минутный лимит Groq, поэтому он считается от длины текста.
                ["max_completion_tokens"] = Math.Min(Custom ? raw.Length / 2 + 1500 : raw.Length / 3 + 400, 16000),
                ["temperature"] = 0.2,
            };
            if (body["model"] is string m && m.Contains("gpt-oss")) { body["reasoning_effort"] = "low"; body["include_reasoning"] = false; body["max_completion_tokens"] = Math.Min(raw.Length / 2 + 1400, 16000); }
            else if (body["model"] is string w && w.Contains("qwen")) body["reasoning_effort"] = "none";   // без размышлений: быстрее и дешевле, качество то же
            q.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
            using var r = await Http.SendAsync(q, t.Token);
            if (!r.IsSuccessStatusCode)
            {
                Paths.LogError("polish", new HttpRequestException($"ответ {(int)r.StatusCode}"));   // без тела: в нём может быть сам текст
                // Модель в Groq предварительная, её могут убрать.
                bool gone = (int)r.StatusCode == 404 || (int)r.StatusCode == 400 && (await r.Content.ReadAsStringAsync(t.Token)).Contains("model_decommissioned");
                return (null, gone ? PolishFail.NoModel : Fail(r.StatusCode));
            }
            using var d = JsonDocument.Parse(await r.Content.ReadAsStringAsync(t.Token));
            var c = d.RootElement.GetProperty("choices")[0];
            var text = Clean(c.GetProperty("message").GetProperty("content").GetString() ?? "");
            bool cut = c.TryGetProperty("finish_reason", out var f) && f.GetString() == "length";
            return cut || !Sane(raw, text) ? (null, PolishFail.Odd) : (text, PolishFail.None);
        }
        catch (OperationCanceledException) { return (null, cancel.IsCancellationRequested ? PolishFail.Cancelled : PolishFail.Slow); }
        catch (HttpRequestException e) { Paths.LogError("polish", e); return (null, PolishFail.Offline); }
        catch (Exception e) { Paths.LogError("polish", e); return (null, PolishFail.Odd); }
    }

    static string Clean(string s)
    {
        s = s.Replace("\r\n", "\n").Replace("<диктовка>", "").Replace("</диктовка>", "").Trim();
        if (s.StartsWith("```") && s.EndsWith("```") && s.Length > 6) { int n = s.IndexOf('\n'); s = s[(n < 0 ? 3 : n + 1)..^3].Trim(); }
        // Один подзаголовок на весь текст ничего не делит.
        if (s.StartsWith("## ") && s.Split('\n').Count(l => l.StartsWith("## ")) == 1 && s.IndexOf('\n') is > 0 and var e) s = s[e..].Trim();
        return s;
    }

    /// Редактор сокращает. Если текст заметно вырос, почти исчез или сменил язык, это не правка.
    /// Со своей инструкцией это может быть и нужно: например, перевод.
    static bool Sane(string raw, string text) => text.Length > 0 && (Custom || English(raw) == English(text) && Kept(Cyrillic(raw), Cyrillic(text)) && Kept(Latin(raw), Latin(text)) && text.Length <= raw.Length * 1.4 + 80 && (raw.Length < 400 || text.Length >= raw.Length * 0.08));

    public static string Explain(PolishFail f) => f switch
    {
        PolishFail.NoKey => "Вставлено как есть. Добавьте ключ Groq в настройках",
        PolishFail.BadKey => "Вставлено как есть: ключ Groq не подошёл",
        PolishFail.Limit => "Вставлено как есть: лимит Groq исчерпан",
        PolishFail.TooLong => "Вставлено как есть: текст слишком длинный",
        PolishFail.Offline => "Вставлено как есть: нет связи с Groq",
        PolishFail.NoModel => "Вставлено как есть: Groq убрал эту модель, обновите «Говори»",
        PolishFail.Slow => "Вставлено как есть: Groq долго не отвечал",
        PolishFail.Cancelled => "Вставлено как есть",
        _ => "Вставлено как есть: правка не удалась",
    };
}
