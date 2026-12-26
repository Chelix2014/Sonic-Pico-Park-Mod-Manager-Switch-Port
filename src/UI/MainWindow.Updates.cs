using Avalonia.Controls;
using Avalonia.Interactivity;
using SppModManager.Updates;

namespace SppModManager.UI;

public partial class MainWindow
{
    private readonly GitHubUpdates _updates = new();
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _download;
    private Release? _offer;
    private bool _committing;
    private string _status = "";

    private void InitUpdates()
    {
        Text.Changed += RenderUpdates;
        Closing += (_, e) =>
        {
            if (_download == null) return;
            e.Cancel = true;
            if (!_committing) _download.Cancel();
        };
        Closed += (_, _) => _lifetime.Cancel();
        Opened += async (_, _) =>
        {
            Installer.WindowOpened();
            if (Installer.StartupResult != null)
            {
                _status = Installer.StartupResult;
                UpdateBanner.IsVisible = true;
                RenderUpdates();
                return;
            }
            await CheckUpdates();
        };
    }

    private void RenderUpdates()
    {
        var t = Text;
        var tag = _offer?.Tag;
        var message = _status switch
        {
            "invalid" => t.T("Проверка пакета не пройдена. Обновление отменено.",
                             "Package verification failed. Update cancelled."),
            "network" => t.T("Не удалось связаться с GitHub. Повторите позже.", "Cannot reach GitHub. Try again later."),
            "offer" => t.T($"Доступна версия {tag}. Моды и настройки сохранятся.",
                           $"Version {tag} is available. Mods and settings will be kept."),
            "download" => UpdateProgress.Value >= 100
                ? t.T("Проверка пакета…", "Verifying package…")
                : t.T($"Загрузка {tag} · {UpdateProgress.Value:0}%", $"Downloading {tag} · {UpdateProgress.Value:0}%"),
            "install" => t.T("Подготовка перезапуска…", "Preparing restart…"),
            "unsupported" => t.T("Нужна автономная сборка SppModManager.exe для Windows.", "Requires the Windows standalone SppModManager.exe."),
            "failed" => t.T("Установка отменена. Проверьте свободное место и права записи в папку менеджера.",
                            "Installation cancelled. Check disk space and write access to the manager folder."),
            "--updated" => t.T($"Обновлено до v{GitHubUpdates.DisplayVersion}", $"Updated to v{GitHubUpdates.DisplayVersion}"),
            "--rollback" => t.T("Обновление не удалось. Возвращена предыдущая версия.", "Update failed. Previous version restored."),
            _ => ""
        };
        UpdateMessage.Text = message;
        InstallButton.Content = t.T("Установить и перезапустить", "Install and restart");
        InstallButton.IsVisible = _status == "offer";
        DismissButton.Content = _download != null ? t.T("Отмена", "Cancel") :
            _status == "offer" ? t.T("Позже", "Later") : t.T("Закрыть", "Close");
        DismissButton.IsVisible = !_committing;
        UpdateProgress.IsVisible = _download != null;
    }

    private async Task CheckUpdates()
    {
        try
        {
            var release = await Task.Run(() => _updates.CheckAsync(_lifetime.Token));
            if (release == null || _lifetime.IsCancellationRequested) return;
            _offer = release;
            _status = "offer";
            RenderUpdates();
            UpdateBanner.IsVisible = true;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            or IOException or InvalidDataException or System.Text.Json.JsonException
            or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            // Startup checks are optional. Only a usable newer release should interrupt the user.
        }
    }

    private void DismissUpdate(object? sender, RoutedEventArgs e)
    {
        if (_download != null) _download.Cancel();
        else UpdateBanner.IsVisible = false;
    }

    private async void InstallUpdate(object? sender, RoutedEventArgs e)
    {
        if (_offer is not { } release || _download != null || !ListView.IsEnabled || _status != "offer") return;
        using var cancel = new CancellationTokenSource();
        _download = cancel;
        ContentPanel.IsEnabled = false;
        UpdateProgress.Value = 0;
        _status = "download";
        RenderUpdates();
        string? stage = null;
        var handedOff = false;
        try
        {
            stage = Installer.CreateStage();
            var progress = new Progress<int>(value =>
            {
                if (_download != cancel || _committing) return;
                UpdateProgress.Value = value;
                RenderUpdates();
            });
            var hash = await Task.Run(() => _updates.DownloadAsync(release, stage, progress, cancel.Token));
            cancel.Token.ThrowIfCancellationRequested();
            _committing = true;
            _status = "install";
            RenderUpdates();
            await Task.Run(() => Installer.HandOff(stage, hash));
            handedOff = true;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { _status = "offer"; }
        catch (InvalidDataException) { _status = "invalid"; }
        catch (NotSupportedException) { _status = "unsupported"; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException) { _status = "network"; }
        catch (Exception) { _status = "failed"; }
        finally
        {
            if (stage != null && !handedOff) Installer.Cleanup(stage);
            _download = null;
            _committing = false;
            ContentPanel.IsEnabled = true;
            RenderUpdates();
        }
        if (handedOff) Close();
    }
}
