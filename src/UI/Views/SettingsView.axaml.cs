using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SppModManager.Core;

namespace SppModManager.UI.Views;

public partial class SettingsView : UserControl
{
    private MainWindow _shell = null!;
    private bool _syncing;

    public SettingsView() => InitializeComponent();

    public void Init(MainWindow shell)
    {
        _shell = shell;
        _shell.Text.Changed += ApplyLanguage;
        ApplyLanguage();
        Sync();
    }

    public void Sync()
    {
        _syncing = true;
        var t = _shell.Text;
        ThemeBox.ItemsSource = new[] { t.T("Светлая", "Light"), t.T("Тёмная", "Dark") };
        ThemeBox.SelectedIndex = string.Equals(_shell.Store.Settings.Theme, "light", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
        LangBox.ItemsSource = new[] { "English", "Русский" };
        LangBox.SelectedIndex = t.IsRussian ? 1 : 0;
        GamePathBox.Text = _shell.Store.Settings.GameDirectory ?? "";
        ModsPathBox.Text = _shell.Library.DirectoryPath;
        _syncing = false;
    }

    private void ApplyLanguage()
    {
        var t = _shell.Text;
        TitleLabel.Text = t.T("Настройки", "Settings");
        BackBtn.Content = t.T("К списку модов", "Back to mods");
        ThemeLabel.Text = t.T("Тема", "Theme");
        LangLabel.Text = t.T("Язык", "Language");
        GameFolderLabel.Text = t.T("Папка игры", "Game folder");
        ModsFolderLabel.Text = t.T("Папка модов", "Mods folder");
        BrowseGameBtn.Content = t.T("Обзор…", "Browse…");
        BrowseModsBtn.Content = t.T("Обзор…", "Browse…");
    }

    private void OnBack(object? sender, RoutedEventArgs e) => _shell.ShowList();

    private void OnThemeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || ThemeBox.SelectedIndex < 0)
            return;

        var theme = ThemeBox.SelectedIndex == 0 ? "light" : "dark";
        _shell.Store.Settings.Theme = theme;
        _shell.Store.Save();
        _shell.ApplyTheme(theme);
    }

    private void OnLanguageChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncing || LangBox.SelectedIndex < 0)
            return;

        var lang = LangBox.SelectedIndex == 1 ? "ru" : "en";
        _shell.Store.Settings.Language = lang;
        _shell.Store.Save();
        _shell.Text.SetLanguage(lang);
        Sync();
    }

    private void OnGamePathCommitted(object? sender, RoutedEventArgs e)
    {
        if (GameLauncher.Normalize(GamePathBox.Text ?? "") is not { } normalized)
            return;

        _shell.Store.Settings.GameDirectory = normalized;
        _shell.Store.Save();
        GamePathBox.Text = normalized;
    }

    private void OnModsPathCommitted(object? sender, RoutedEventArgs e)
    {
        var path = (ModsPathBox.Text ?? "").Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(path))
            return;
        try { path = _shell.Store.ResolveModsDirectory(path); }
        catch (ArgumentException) { return; }
        if (!Directory.Exists(path))
            return;

        _shell.Store.SetModsDirectory(path);
        _shell.Library.DirectoryPath = path;
    }

    private async void OnBrowseGame(object? sender, RoutedEventArgs e)
    {
        var folders = await _shell.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = _shell.Text.T("Укажите папку с sonic_pico_park.exe.", "Choose the folder containing sonic_pico_park.exe."),
            AllowMultiple = false
        });
        if (folders.Count == 0)
            return;

        if (GameLauncher.Normalize(folders[0].Path.LocalPath) is { } normalized)
        {
            _shell.Store.Settings.GameDirectory = normalized;
            _shell.Store.Save();
            GamePathBox.Text = normalized;
        }
    }

    private async void OnBrowseMods(object? sender, RoutedEventArgs e)
    {
        var folders = await _shell.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = _shell.Text.T("Папка модов", "Mods folder"),
            AllowMultiple = false
        });
        if (folders.Count == 0)
            return;

        var path = folders[0].Path.LocalPath;
        _shell.Store.SetModsDirectory(path);
        _shell.Library.DirectoryPath = path;
        ModsPathBox.Text = path;
    }
}
