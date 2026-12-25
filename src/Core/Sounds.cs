using System.IO;
using System.Media;
namespace Govori.Core;

/// Два коротких мягких сигнала, созданы в памяти.
static class Sounds
{
    static readonly SoundPlayer _start = Make(587.3, 880), _stop = Make(880, 587.3), _error = Make(330, 262);
    public static void Start() => Play(_start);
    public static void Stop() => Play(_stop);
    public static void Error() => Play(_error);

    static void Play(SoundPlayer p) { if (Settings.Current.Sounds) try { p.Play(); } catch { } }

    static SoundPlayer Make(double f1, double f2)
    {
        const int r = 44100; int n = r * 17 / 100;
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(r); w.Write(r * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(n * 2);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / r, v = 0;
            v += Math.Sin(2 * Math.PI * f1 * t) * Math.Exp(-t * 34) * Math.Min(1, t * 400);
            double u = t - 0.065;
            if (u > 0) v += Math.Sin(2 * Math.PI * f2 * u) * Math.Exp(-u * 38) * Math.Min(1, u * 400);
            w.Write((short)(v * 5200));
        }
        ms.Position = 0;
        var p = new SoundPlayer(ms); p.Load(); return p;
    }
}
