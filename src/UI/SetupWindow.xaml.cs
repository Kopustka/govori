using System.Windows;
using Govori.Core;
namespace Govori.UI;

/// Первый запуск: скачать модель и сразу попробовать.
public partial class SetupWindow : Window
{
    CancellationTokenSource? _ct;
    public SetupWindow()
    {
        InitializeComponent(); Win.Setup(this, 40);
        CloseBtn.Click += (_, _) => Close(); Closed += (_, _) => _ct?.Cancel();
        Go.Click += async (_, _) => { if (ModelStore.Ready) Close(); else await Download(); };
        if (ModelStore.Ready) Ready(); else Offer();
    }

    void Offer()
    {
        Head.Text = "Говорите вместо печати"; Go.Content = "Скачать модель"; Go.IsEnabled = true;
        Body.Text = $"Речь распознаётся прямо на этом компьютере. Для этого нужно один раз скачать модель, {ModelStore.TotalSize / 1_000_000} МБ. Потом интернет не понадобится.";
    }

    async Task Download()
    {
        Go.IsEnabled = false; Go.Content = "Скачивание…"; Load.Visibility = Visibility.Visible; Status.Text = "Соединение…";
        _ct = new();
        var p = new Progress<long>(Progress);
        try { await ModelStore.DownloadAsync(p, _ct.Token); Ready(); }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            Paths.LogError("download", e);
            Status.Text = e is UnauthorizedAccessException ? "Нет доступа к папке ProgramData\\Govori." : "Не получилось скачать. Проверьте интернет и повторите: загрузка продолжится с того же места.";
            Go.Content = "Повторить"; Go.IsEnabled = true;
        }
    }

    internal void Progress(long v)
    {
        double k = (double)v / ModelStore.TotalSize; Load.Visibility = Visibility.Visible;
        Bar.Width = Math.Max(6, 390 * k); Status.Text = $"{v / 1_000_000} из {ModelStore.TotalSize / 1_000_000} МБ";
    }

    internal void Ready()
    {
        Load.Visibility = Visibility.Collapsed; Try.Visibility = Visibility.Visible; Go.IsEnabled = true; Go.Content = "Готово"; Go.IsDefault = false;
        Head.Text = "Всё готово, попробуйте"; var k = Settings.Current.DictateKey; Caps.Show(k);
        Body.Text = k.Length > 0 ? "Нажмите сочетание, скажите что-нибудь по-русски или по-английски и нажмите Enter или пробел." : "Задайте сочетание для диктовки в настройках.";
        TryBox.Focus();
    }
}
