using System.Diagnostics;
using System.Threading.Channels;
using SherpaOnnx;
namespace Govori.Core;

/// Одна диктовка.
///
/// Модель хорошо пишет и по-русски, и по-английски, но если языки сменяются внутри одного куска
/// звука, может потерять вторую часть. Поэтому речь режется по коротким паузам, у каждого куска
/// определяется язык, соседние куски одного языка склеиваются в группу и распознаются целиком:
/// контекст сохраняется, а переключение языка ничего не ломает.
sealed class Session
{
    const int Rate = 16000, MaxGroup = 25 * Rate, MinLang = (int)(0.6 * Rate);

    readonly Channel<float[]> _in = Channel.CreateUnbounded<float[]>();
    readonly bool _preview;
    readonly Task<string> _loop;
    readonly CancellationTokenSource _cancel = new();

    float[] _buf = new float[Rate * 30];
    int _len, _fed;

    sealed class Group { public int Start, End; public char? Lang; public string Draft = ""; }
    Group? _cur;
    int _prevHi;
    readonly List<(int A, int B)> _speech = new();
    readonly List<string> _done = new();

    /// Черновик текста и язык последней фразы ('r' / 'e').
    public event Action<string, char?>? Preview;
    /// Когда в последний раз была слышна речь.
    public DateTime LastSpeech { get; private set; } = DateTime.UtcNow;

    public Session(bool preview) { _preview = preview; _loop = Task.Run(RunAsync); }

    public void Push(float[] chunk) => _in.Writer.TryWrite(chunk);
    public Task<string> FinishAsync() { _in.Writer.TryComplete(); return _loop; }
    public void Cancel() { _cancel.Cancel(); _in.Writer.TryComplete(); }

    async Task<string> RunAsync()
    {
        await Engine.AcquireAsync();
        try
        {
            using var vad = Engine.CreateVad();
            var win = new float[512]; float peak = 0;
            var since = Stopwatch.StartNew();
            await foreach (var chunk in _in.Reader.ReadAllAsync())
            {
                if (_cancel.IsCancellationRequested) return "";
                Append(chunk);
                while (_len - _fed >= 512)
                {
                    // Детектору речи нужен ровный уровень: на тихом микрофоне он пропускал целые фразы.
                    float top = 0;
                    for (int i = 0; i < 512; i++) top = Math.Max(top, Math.Abs(_buf[_fed + i]));
                    peak = Math.Max(top, Math.Max(0.03f, peak * 0.9985f));   // спад вдвое примерно за 15 с
                    float gain = Math.Max(1, 0.6f / peak);
                    for (int i = 0; i < 512; i++) win[i] = _buf[_fed + i] * gain;
                    vad.AcceptWaveform(win);
                    _fed += 512;
                }
                bool speech = vad.IsSpeechDetected();
                if (speech) LastSpeech = DateTime.UtcNow;
                Drain(vad);
                // Живой черновик: не чаще раза в 0,8 с и только если успеваем за речью.
                if (_preview && speech && since.ElapsedMilliseconds > 800 && _in.Reader.Count == 0)
                {
                    int from = Math.Max(_cur?.End ?? _prevHi, _len - 12 * Rate);
                    var tail = Engine.Decode(Slice(from, _len));
                    Raise(tail);
                    since.Restart();
                }
            }
            if (_cancel.IsCancellationRequested) return "";
            vad.Flush();
            Drain(vad);
            if (_cur != null) Close(_len);
            return string.Join(" ", _done.Where(t => t.Length > 0));
        }
        finally { Engine.Release(); }
    }

    void Drain(VoiceActivityDetector vad)
    {
        while (!vad.IsEmpty())
        {
            var s = vad.Front();
            int a = (int)s.Start, e = Math.Min(_len, a + s.Samples.Length);
            vad.Pop();
            OnSegment(a, e);
        }
    }

    void OnSegment(int a, int e)
    {
        _speech.Add((a, e));
        var text = Engine.Decode(Pad(Math.Max(0, a - 3200), Math.Min(_len, e + 3200)));
        char? lang = e - a < MinLang ? null : LangOf(text);
        if (_cur != null && (lang == null || _cur.Lang == null || lang == _cur.Lang) && e - _cur.Start <= MaxGroup)
        {
            _cur.End = e; _cur.Lang ??= lang; _cur.Draft = Join(_cur.Draft, text);
        }
        else
        {
            if (_cur != null) Close((_cur.End + a) / 2);
            _cur = new Group { Start = a, End = e, Lang = lang, Draft = text };
        }
        Raise("");
    }

    void Close(int hi)
    {
        var g = _cur!; _cur = null;
        // Тихие слова могли остаться за границей группы, поэтому обрезается только долгая тишина.
        int lo = g.Start - _prevHi > 6 * Rate ? g.Start - 3 * Rate : _prevHi;
        int end = hi - g.End > 6 * Rate ? g.End + 3 * Rate : hi;
        var text = DecodeFilled(lo, end, 0);
        // Иногда модель обрывает фразу после паузы. Черновик по кускам это выдаёт: он заметно длиннее.
        _done.Add(Letters(text) < Letters(g.Draft) * 0.8 ? g.Draft : text);
        _prevHi = hi;
    }

    /// Распознаёт отрезок и проверяет, нет ли дыр: мест, где речь слышна, а слов нет.
    /// Модель иногда замолкает посреди фразы или на смене языка; такие места распознаются отдельно.
    string DecodeFilled(int lo, int hi, int depth)
    {
        var tok = Engine.DecodeTokens(Slice(lo, hi));
        if (depth >= 3) return string.Concat(tok.Select(t => t.Text)).Trim();
        var parts = new System.Text.StringBuilder(); int prev = lo;
        void Hole(int a, int b)
        {
            double speech = _speech.Sum(s => Math.Max(0, Math.Min(s.B, b) - Math.Max(s.A, a))) / (double)Rate;
            if (b - a < 1.1 * Rate || speech < 0.9) return;
            // Настоящая речь даёт 8–18 букв в секунду. Если вышло гораздо меньше, это выдумка вроде «Да. Да.».
            var add = DecodeFilled(a, b, depth + 1);
            if (Letters(add) < speech * 5) add = Engine.Decode(Pad(a, b));
            if (Letters(add) >= speech * 5) parts.Append(' ').Append(add).Append(' ');
        }
        foreach (var (text, time) in tok)
        {
            int at = lo + (int)(time * Rate);
            Hole(prev, at - Rate / 20);
            parts.Append(text); prev = at + Rate / 5;
        }
        Hole(prev, hi);
        return System.Text.RegularExpressions.Regex.Replace(parts.ToString(), @"\s+(?=[.,!?;:])|(?<=\s)\s+", "").Trim();
    }

    static int Letters(string t) => t.Count(char.IsLetterOrDigit);

    void Raise(string tail)
    {
        if (!_preview && Preview == null) return;
        var t = Join(Join(string.Join(" ", _done), _cur?.Draft ?? ""), tail);
        if (t.Length > 0) Preview?.Invoke(t, LangOf(tail) ?? _cur?.Lang);
    }

    static string Join(string a, string b) => a.Length == 0 ? b : b.Length == 0 ? a : a + " " + b;

    public static char? LangOf(string t)
    {
        int r = 0, e = 0;
        foreach (char c in t) { if (c is >= 'а' and <= 'я' or >= 'А' and <= 'Я' or 'ё' or 'Ё') r++; else if (char.IsAsciiLetter(c)) e++; }
        return r + e < 4 ? null : r >= e ? 'r' : 'e';
    }

    void Append(float[] c)
    {
        if (_len + c.Length > _buf.Length) Array.Resize(ref _buf, Math.Max(_buf.Length * 2, _len + c.Length));
        Array.Copy(c, 0, _buf, _len, c.Length);
        _len += c.Length;
    }

    float[] Slice(int a, int b) => a >= b ? Array.Empty<float>() : _buf.AsSpan(a, b - a).ToArray();

    float[] Pad(int a, int b)
    {
        var x = new float[1600 + (b - a) + 3200];
        Array.Copy(_buf, a, x, 1600, b - a);
        return x;
    }
}
