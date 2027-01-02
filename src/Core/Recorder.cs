using NAudio.Wave;
namespace Govori.Core;

/// Микрофон: 16 кГц моно, пересчёт частоты делает сама Windows.
sealed class Recorder : IDisposable
{
    WaveInEvent? _in;
    public event Action<float[], float>? Chunk;
    public event Action<Exception>? Failed;

    public static List<string> Devices()
    {
        var l = new List<string>();
        for (int i = 0; i < WaveInEvent.DeviceCount; i++) l.Add(WaveInEvent.GetCapabilities(i).ProductName);
        return l;
    }

    public void Start(string device)
    {
        int n = string.IsNullOrEmpty(device) ? -1 : Devices().IndexOf(device);   // -1: системный по умолчанию
        if (WaveInEvent.DeviceCount == 0) throw new InvalidOperationException("no-mic");
        // 25 буферов это секунда запаса: на занятом компьютере слова не теряются, а задержка остаётся 40 мс.
        var w = _in = new WaveInEvent { DeviceNumber = n, WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 40, NumberOfBuffers = 25 };
        _in.DataAvailable += (_, e) =>
        {
            var x = new float[e.BytesRecorded / 2];
            double sum = 0;
            for (int i = 0; i < x.Length; i++) { x[i] = BitConverter.ToInt16(e.Buffer, i * 2) / 32768f; sum += x[i] * x[i]; }
            if (x.Length == 0) return;
            // Громкость в децибелах, приведённая к 0..1: шёпот виден, крик не упирается в край.
            float db = 20 * MathF.Log10(MathF.Sqrt((float)(sum / x.Length)) + 1e-6f);
            Chunk?.Invoke(x, Math.Clamp((db + 52) / 40, 0, 1));
        };
        _in.RecordingStopped += (_, e) =>
        {
            // Освобождать можно только здесь: до этого поток записи ещё работает с буферами.
            bool active = _in == w;
            if (active) _in = null;
            w.Dispose();
            if (active) Failed?.Invoke(e.Exception ?? new InvalidOperationException("Запись прервалась"));
        };
        _in.StartRecording();
    }

    public void Dispose()
    {
        var w = _in; _in = null;
        if (w == null) return;
        try { w.StopRecording(); } catch { w.Dispose(); }
    }
}
