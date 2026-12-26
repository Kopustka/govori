using System.IO;
namespace Govori.Core;

static class Paths
{
    public static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Govori");

    /// Модель лежит в ProgramData: sherpa-onnx принимает пути в ANSI-кодировке,
    /// и профиль вида C:\Users\Иван сломал бы загрузку на нерусской Windows.
    public static readonly string Shared = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Govori");

    public static string Settings => Path.Combine(Data, "settings.json");
    public static string History => Path.Combine(Data, "history.json");
    public static string Log => Path.Combine(Data, "log.txt");

    static Paths() { Directory.CreateDirectory(Data); Directory.CreateDirectory(Shared); }

    /// Запись через временный файл: при сбое питания старая версия остаётся целой.
    public static void WriteAtomic(string path, string text)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, true);
    }

    static readonly object _log = new();
    public static void LogError(string where, Exception e)
    {
        try
        {
            lock (_log)
            {
                if (File.Exists(Log) && new FileInfo(Log).Length > 512_000) File.Delete(Log);
                File.AppendAllText(Log, $"{DateTime.Now:s} {where}: {e}\n");
            }
        }
        catch { }
    }
}
