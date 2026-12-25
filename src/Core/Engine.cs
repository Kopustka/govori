using SherpaOnnx;
namespace Govori.Core;

/// Держит модель в памяти только пока она нужна.
static class Engine
{
    static OfflineRecognizer? _rec;
    static readonly SemaphoreSlim _gate = new(1, 1);
    static readonly object _decode = new();
    static int _users;
    static System.Threading.Timer? _idle;

    public static bool Loaded => _rec != null;

    public static async Task AcquireAsync()
    {
        await _gate.WaitAsync();
        try
        {
            _idle?.Dispose(); _idle = null;
            _rec ??= await Task.Run(Create);
            _users++;
        }
        finally { _gate.Release(); }
    }

    public static void Release()
    {
        _gate.Wait();
        try
        {
            if (--_users > 0) return;
            int min = Settings.Current.UnloadMinutes;
            _idle?.Dispose();
            _idle = min <= 0 ? null : new System.Threading.Timer(_ => Unload(), null, TimeSpan.FromMinutes(min), Timeout.InfiniteTimeSpan);
        }
        finally { _gate.Release(); }
    }

    public static void Unload()
    {
        _gate.Wait();
        try
        {
            if (_users > 0 || _rec == null) return;
            _rec.Dispose(); _rec = null;
            _idle?.Dispose(); _idle = null;
        }
        finally { _gate.Release(); }
        GC.Collect();
        Native.EmptyWorkingSet(Native.GetCurrentProcess());
    }

    static OfflineRecognizer Create()
    {
        var c = new OfflineRecognizerConfig();
        c.ModelConfig.Transducer.Encoder = ModelStore.File("encoder.int8.onnx");
        c.ModelConfig.Transducer.Decoder = ModelStore.File("decoder.onnx");
        c.ModelConfig.Transducer.Joiner = ModelStore.File("joiner.onnx");
        c.ModelConfig.Tokens = ModelStore.File("tokens.txt");
        c.ModelConfig.ModelType = "nemo_transducer";
        // Половина ядер, но не больше четырёх: остальным программам остаётся место.
        c.ModelConfig.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
        c.ModelConfig.Debug = 0;
        return new OfflineRecognizer(c);
    }

    public static string Decode(float[] x) => string.Concat(DecodeTokens(x).Select(t => t.Text)).Trim();

    /// Кусочки слов и время каждого в секундах от начала x.
    public static List<(string Text, float Time)> DecodeTokens(float[] x)
    {
        if (x.Length < 1600) return new();
        lock (_decode)
        {
            using var s = _rec!.CreateStream();
            s.AcceptWaveform(16000, x);
            _rec.Decode(s);
            var r = s.Result;
            if (r.Tokens.Length == 0 || r.Timestamps.Length != r.Tokens.Length) return r.Text.Trim().Length == 0 ? new() : new() { (r.Text, 0) };
            return r.Tokens.Zip(r.Timestamps, (t, at) => (t.Replace('▁', ' '), at)).ToList();
        }
    }

    public static VoiceActivityDetector CreateVad()
    {
        var c = new VadModelConfig();
        c.SileroVad.Model = ModelStore.VadPath;
        c.SileroVad.Threshold = 0.35f;
        c.SileroVad.MinSilenceDuration = 0.3f;
        c.SileroVad.MinSpeechDuration = 0.15f;
        c.SileroVad.MaxSpeechDuration = 20;
        c.SileroVad.WindowSize = 512;
        c.SampleRate = 16000;
        c.NumThreads = 1;
        c.Debug = 0;
        return new VoiceActivityDetector(c, 60);
    }
}
