using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
namespace Govori.Core;

/// GigaAM v4 RU-EN (MIT): одна модель на оба языка, сама ставит пунктуацию.
static class ModelStore
{
    const string Base = "https://huggingface.co/csukuangfj/sherpa-onnx-nemo-transducer-punct-giga-am-v4-ru-en-2026-11-28/resolve/963201ca6ea635f0c37efa8b1d1ab62f9b47cdb1/";
    static readonly (string Name, long Size, string Sha)[] Files =
    {
        ("tokens.txt", 9982, "4af4f59269ff664ea6a55838b12fa0cb5e07bd5e019202b4d38b3fbc9275e923"),
        ("joiner.onnx", 2712927, "5dd00da87105cefba92ee239a04d6e1fdb8b22c3e8240223aa435da732828aee"),
        ("decoder.onnx", 4600143, "af4b2b18119edd8886f7f1707e425fdf6d33b04fecee10694946c097b75073d2"),
        ("encoder.int8.onnx", 240077125, "fb46dc31e87e4984dae9a2505dceb2cb9bf7b45dc12992dd09425dc0a773ce9d"),
    };

    public static string Dir => Path.Combine(Paths.Shared, "gigaam-v4-ru-en");
    public static string File(string n) => Path.Combine(Dir, n);
    public static long TotalSize => Files.Sum(f => f.Size);
    public static bool Ready => Files.All(f => new FileInfo(File(f.Name)) is { Exists: true } i && i.Length == f.Size);

    public static string VadPath
    {
        get
        {
            var p = Path.Combine(Paths.Shared, "silero_vad.onnx");
            using var s = typeof(ModelStore).Assembly.GetManifestResourceStream("silero_vad.onnx")!;
            if (!System.IO.File.Exists(p) || new FileInfo(p).Length != s.Length)
            {
                using var o = System.IO.File.Create(p);
                s.CopyTo(o);
            }
            return p;
        }
    }

    /// Докачивает с места обрыва и сверяет SHA-256 каждого файла.
    public static async Task DownloadAsync(IProgress<long> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(Dir);
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        long before = 0;
        foreach (var f in Files)
        {
            var dst = File(f.Name);
            if (!(System.IO.File.Exists(dst) && new FileInfo(dst).Length == f.Size))
                await FetchAsync(http, f.Name, f.Size, f.Sha, dst, before, progress, ct);
            before += f.Size;
            progress.Report(before);
        }
    }

    static async Task FetchAsync(HttpClient http, string name, long size, string sha, string dst, long before, IProgress<long> progress, CancellationToken ct)
    {
        var part = dst + ".part";
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                long have = System.IO.File.Exists(part) ? new FileInfo(part).Length : 0;
                if (have > size) { System.IO.File.Delete(part); have = 0; }
                if (have < size)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, Base + name);
                    if (have > 0) req.Headers.Range = new(have, null);
                    using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                    res.EnsureSuccessStatusCode();
                    bool append = res.StatusCode == System.Net.HttpStatusCode.PartialContent;
                    if (!append) have = 0;
                    await using var net = await res.Content.ReadAsStreamAsync(ct);
                    await using var o = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write);
                    var buf = new byte[1 << 17];
                    while (true)
                    {
                        // Зависшее соединение обрываем через 30 с, дальше сработает докачка.
                        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        stall.CancelAfter(30_000);
                        int n;
                        try { n = await net.ReadAsync(buf, stall.Token); }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new IOException("Соединение зависло"); }
                        if (n == 0) break;
                        await o.WriteAsync(buf.AsMemory(0, n), ct);
                        have += n;
                        progress.Report(before + have);
                    }
                }
                string got;
                await using (var s = System.IO.File.OpenRead(part)) got = Convert.ToHexStringLower(await SHA256.HashDataAsync(s, ct));
                if (got != sha)
                {
                    if (have >= size) System.IO.File.Delete(part);
                    throw new IOException("Файл скачался не полностью");
                }
                System.IO.File.Move(part, dst, true);
                return;
            }
            catch (Exception e) when (e is HttpRequestException or IOException && attempt < 4 && !ct.IsCancellationRequested)
            {
                await Task.Delay(1500 * (attempt + 1), ct);
            }
        }
    }
}
