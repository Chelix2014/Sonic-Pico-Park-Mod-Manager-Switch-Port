using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using SppModManager.Core;
using SppModManager.UI.Dialogs;

namespace SppModManager.UI;

public partial class MainWindow : Window
{
    public SettingsStore Store { get; }
    public ModLibrary Library { get; }
    public L10n Text { get; }

    public MainWindow()
    {
        InitializeComponent();

        var appDir = AppContext.BaseDirectory;
        Store = new SettingsStore(appDir);
        var previousGame = Store.Settings.GameDirectory;
        Store.Settings.GameDirectory = GameLauncher.Normalize(Store.Settings.GameDirectory ?? "")
                                       ?? GameLauncher.DetectSteamGame();

        Library = new ModLibrary(Store.ResolveModsDirectory(Store.Settings.ModsDirectory));
        Library.Refresh(Store.Settings.EnabledOrder);
        if (!File.Exists(Store.FilePath) || previousGame != Store.Settings.GameDirectory) Store.Save();

        Text = new L10n(Store.Settings.Language);
        ApplyTheme(Store.Settings.Theme);

        ListView.Init(this);
        SettingsView.Init(this);

        AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None);
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            var files = e.Data.GetFiles();
            if (!ContentPanel.IsEnabled || !ListView.IsEnabled || files is null)
                return;
            foreach (var item in files)
                OpenImport(item.Path.LocalPath);
        });
        KeyDown += (_, e) => { if (ContentPanel.IsEnabled) ListView.HandleKeyDown(this, e); };
        InitUpdates();
    }

    public void ApplyTheme(string theme)
    {
        if (Application.Current is null)
            return;

        var light = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase);
        Application.Current.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    public void ShowList()
    {
        if (ListView.IsVisible)
            return;
        SettingsView.IsVisible = false;
        ListView.IsVisible = true;
        ListView.Refresh();
        AnimateIn(ListView, fromX: -24);
    }

    public void ShowSettings()
    {
        if (SettingsView.IsVisible)
            return;
        SettingsView.Sync();
        ListView.IsVisible = false;
        SettingsView.IsVisible = true;
        AnimateIn(SettingsView, fromX: 28);
    }

    public async void OpenImport(string? initialPath = null)
    {
        var dialog = new ImportModWindow(Library, Store, Text, initialPath);
        if (await dialog.ShowDialog<bool>(this) && dialog.ImportedMod is { } imported)
            ListView.SelectMod(imported);
    }

    private static void AnimateIn(Control view, double fromX)
    {
        view.RenderTransform = new TranslateTransform();
        var anim = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(180),
            Easing = new CubicEaseOut(),
            Children =
            {
                new KeyFrame
                {
                    Cue = new Cue(0),
                    Setters =
                    {
                        new Setter(OpacityProperty, 0d),
                        new Setter(TranslateTransform.XProperty, fromX)
                    }
                },
                new KeyFrame
                {
                    Cue = new Cue(1),
                    Setters =
                    {
                        new Setter(OpacityProperty, 1d),
                        new Setter(TranslateTransform.XProperty, 0d)
                    }
                }
            }
        };
        _ = anim.RunAsync(view);
    }
}
