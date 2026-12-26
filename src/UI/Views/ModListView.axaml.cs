using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using SppModManager.Core;
using SppModManager.UI.Dialogs;
using SppModManager.Unity;

namespace SppModManager.UI.Views;

public partial class ModListView : UserControl
{
    private MainWindow _shell = null!;
    private readonly List<string> _warnings = [];

    private ModEntry? _pressed;
    private IPointer? _dragPointer;
    private Point _origin;
    private readonly DispatcherTimer _scrollTimer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private Point _position;

    public ModListView()
    {
        InitializeComponent();
        ModsList.AddHandler(PointerPressedEvent, BeginReorder, RoutingStrategies.Tunnel);
        ModsList.AddHandler(PointerMovedEvent, TrackReorder, RoutingStrategies.Tunnel);
        ModsList.AddHandler(PointerReleasedEvent, EndReorder, RoutingStrategies.Tunnel);
        ModsList.PointerCaptureLost += (_, e) =>
        {
            if (e.Source == ModsList) CancelReorder();
        };
        _scrollTimer.Tick += (_, _) =>
        {
            var viewer = ModsList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (viewer is null) return;
            if (_position.Y < 15) viewer.LineUp();
            else viewer.LineDown();
            ModsList.UpdateLayout();
            ShowTarget(_position);
        };
    }

    public void Init(MainWindow shell)
    {
        _shell = shell;
        _shell.Text.Changed += ApplyLanguage;
        ApplyLanguage();
        Rebind();
    }

    private ModEntry? SelectedMod => ModsList.SelectedItem as ModEntry;

    public void SelectMod(ModEntry entry) => Rebind(_shell.Library.Mods.FirstOrDefault(m => m.FolderName == entry.FolderName));

    public void Refresh()
    {
        var prev = SelectedMod?.FolderName;
        _shell.Library.Refresh(_shell.Store.Settings.EnabledOrder);
        Rebind(_shell.Library.Mods.FirstOrDefault(m => m.FolderName == prev));
        UpdateStatus();
    }

    public void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (_dragPointer != null)
        {
            if (e.Key == Key.Escape) CancelReorder();
            e.Handled = true;
            return;
        }
        if (!IsVisible || !IsEnabled)
            return;

        if (e.Key == Key.F5)
            Refresh();
        else if (e.Key == Key.Space && SelectedMod is not null)
        {
            Toggle(SelectedMod);
            e.Handled = true;
        }
    }

    private void ApplyLanguage()
    {
        var t = _shell.Text;
        SettingsBtn.Content = t.T("Настройки", "Settings");
        ColModHeader.Text = t.T("Мод", "Mod");
        VersionHeader.Text = t.T("Версия", "Version");
        AuthorHeader.Text = t.T("Авторы", "Authors");
        ToolTip.SetTip(ColModHeader, t.T("Перетаскивайте включённые моды. Верхний имеет приоритет.",
            "Drag enabled mods to reorder. The top mod takes priority."));
        ToolTip.SetTip(ClearBtn, t.T("Отключить все моды", "Disable all mods"));
        CtxReverse.Header = t.T("Обратный порядок загрузки", "Reverse load order");
        ApplyBtn.Content = t.T("Применить", "Apply");
        ImportBtn.Content = t.T("Импорт мода", "Import mod");
        OpenModsBtn.Content = t.T("Папка модов", "Mods folder");
        LaunchBtn.Content = t.T("Запустить игру", "Launch game");
        CtxAbout.Header = t.T("О моде", "About mod");
        CtxOpenFolder.Header = t.T("Открыть папку мода", "Open mod folder");
        CtxEdit.Header = t.T("Редактировать", "Edit");
        CtxExport.Header = t.T("Экспорт мода", "Export mod");
        CtxDelete.Header = t.T("Удалить мод", "Delete mod");
        CtxRefresh.Header = t.T("Обновить", "Refresh");
        CtxImport.Header = t.T("Импорт мода", "Import mod");
        UpdateStatus();
        RenderNotice();
    }

    private void Rebind(ModEntry? select = null)
    {
        CancelReorder();
        ModsList.ItemsSource = null;
        ModsList.ItemsSource = _shell.Library.Mods;
        if (select is not null)
        {
            ModsList.SelectedItem = select;
            ModsList.ScrollIntoView(select);
        }
        ClearBtn.IsEnabled = _shell.Library.Mods.Any(m => m.IsEnabled);
        CtxReverse.IsEnabled = _shell.Library.Mods.Count(m => m.IsEnabled) >= 2;
    }

    private void SetStatus(string text)
    {
        StatusText.Text = text;
        StatusText.IsVisible = !string.IsNullOrEmpty(text);
    }

    private void UpdateStatus()
    {
        var t = _shell.Text;
        var enabled = _shell.Library.Mods.Where(m => m.IsEnabled).Select(m => m.FolderName).ToList();
        var applied = _shell.Store.Settings.AppliedOrder;
        if (!enabled.SequenceEqual(applied, StringComparer.OrdinalIgnoreCase))
            SetStatus(t.T("Есть неприменённые изменения", "Unapplied changes"));
        else if (enabled.Count > 0)
            SetStatus(t.T("Моды применены", "Mods applied"));
        else
            SetStatus("");
    }

    private void RenderNotice()
    {
        NoticeBtn.IsVisible = _warnings.Count > 0;
        if (_warnings.Count > 0)
            NoticeBtn.Content = _shell.Text.T($"Предупреждения ({_warnings.Count})", $"Warnings ({_warnings.Count})");
    }

    private void OnOpenSettings(object? sender, RoutedEventArgs e) => _shell.ShowSettings();
    private void OnOpenImport(object? sender, RoutedEventArgs e) => _shell.OpenImport();
    private void OnRefresh(object? sender, RoutedEventArgs e) => Refresh();
    private void OnReverseOrder(object? sender, RoutedEventArgs e)
    {
        if (!_shell.Library.ReverseEnabled())
            return;
        _shell.Store.SaveEnabledOrder(_shell.Library.Mods);
        Rebind(SelectedMod);
        UpdateStatus();
    }

    private void OnContextMenuOpening(object? sender, CancelEventArgs e)
    {
        var has = SelectedMod is not null;
        CtxAbout.IsVisible = has;
        CtxOpenFolder.IsVisible = has;
        CtxEdit.IsVisible = has;
        CtxExport.IsVisible = has;
        CtxSep.IsVisible = has;
        CtxDelete.IsVisible = has;
        CtxRefresh.IsVisible = !has;
        CtxImport.IsVisible = !has;
    }

    private void OnClearAllChecks(object? sender, RoutedEventArgs e)
    {
        _shell.Library.DisableAll();
        _shell.Store.SaveEnabledOrder(_shell.Library.Mods);
        Rebind(SelectedMod);
        UpdateStatus();
    }

    private void OnToggleCheck(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.DataContext is not ModEntry mod)
            return;
        Toggle(mod);
    }

    private void Toggle(ModEntry mod)
    {
        _shell.Library.Toggle(mod);
        _shell.Store.SaveEnabledOrder(_shell.Library.Mods);
        Rebind(mod);
        UpdateStatus();
    }

    private void BeginReorder(object? sender, PointerPressedEventArgs e)
    {
        _pressed = null;
        if (e.Pointer.Type != PointerType.Mouse || !e.GetCurrentPoint(ModsList).Properties.IsLeftButtonPressed
            || e.Source is not Visual source || source.FindAncestorOfType<Button>(true) != null)
            return;
        if (source.FindAncestorOfType<ListBoxItem>(true)?.DataContext is ModEntry { IsEnabled: true } mod)
        {
            _pressed = mod;
            _origin = e.GetPosition(ModsList);
        }
    }

    private void TrackReorder(object? sender, PointerEventArgs e)
    {
        if (_pressed == null) return;
        if (!e.GetCurrentPoint(ModsList).Properties.IsLeftButtonPressed)
        {
            CancelReorder();
            return;
        }
        _position = e.GetPosition(ModsList);
        if (_dragPointer == null)
        {
            if (Math.Abs(_position.Y - _origin.Y) < 5) return;
            ModsList.SelectedItem = _pressed;
            _dragPointer = e.Pointer;
            e.Pointer.Capture(ModsList);
            ModsList.Cursor = new Cursor(StandardCursorType.SizeNorthSouth);
        }
        ShowTarget(_position);
        e.Handled = true;
    }

    private ModEntry? ShowTarget(Point point)
    {
        DropLine.IsVisible = false;
        _scrollTimer.Stop();
        if (!new Rect(ModsList.Bounds.Size).Contains(point)) return null;
        if (point.Y < 15 || point.Y > ModsList.Bounds.Height - 15) _scrollTimer.Start();
        foreach (var row in ModsList.GetRealizedContainers().OfType<ListBoxItem>())
        {
            if (row.DataContext is not ModEntry { IsEnabled: true } target || target == _pressed
                || row.TranslatePoint(default, ModsList) is not Point top
                || point.Y < top.Y || point.Y >= top.Y + row.Bounds.Height) continue;
            var below = ModsList.IndexFromContainer(row) > ModsList.SelectedIndex;
            var y = top.Y + (below ? row.Bounds.Height : 0);
            DropLine.Margin = new Thickness(0, Math.Clamp(y - 1, 0, ModsList.Bounds.Height - 3), 0, 0);
            DropLine.IsVisible = true;
            return target;
        }
        return null;
    }

    private void CancelReorder()
    {
        _scrollTimer.Stop();
        DropLine.IsVisible = false;
        _pressed = null;
        ModsList.Cursor = null;
        var pointer = _dragPointer;
        _dragPointer = null;
        if (pointer?.Captured == ModsList) pointer.Capture(null);
    }

    private void EndReorder(object? sender, PointerReleasedEventArgs e)
    {
        var mod = _pressed;
        if (_dragPointer != e.Pointer || mod == null)
        {
            _pressed = null;
            return;
        }
        var target = ShowTarget(e.GetPosition(ModsList));
        CancelReorder();
        e.Handled = true;
        if (target == null || !_shell.Library.MoveTo(mod, target)) return;
        _shell.Store.SaveEnabledOrder(_shell.Library.Mods);
        Rebind(mod);
        UpdateStatus();
    }

    private void OnModDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (SelectedMod is not null)
            OnAboutSelected(sender, e);
    }

    private async void OnApply(object? sender, RoutedEventArgs e)
    {
        var t = _shell.Text;
        var gameDir = _shell.Store.Settings.GameDirectory;
        if (!GameLauncher.IsValidGameFolder(gameDir))
        {
            SetStatus(t.T("Укажите папку с sonic_pico_park.exe.", "Choose the folder containing sonic_pico_park.exe."));
            return;
        }

        IsEnabled = false;
        SetStatus(t.T("Подготовка и применение модов…", "Preparing and applying mods…"));
        _warnings.Clear();
        RenderNotice();

        try
        {
            var mods = _shell.Library.Mods.Where(m => m.IsEnabled).ToArray();
            var conflicts = await Task.Run(() =>
            {
                GameLauncher.RequireClosed();
                var sizes = mods.Length > 0 ? TexturePatcher.ScanSizes(gameDir!) : [];
                var plan = ModPlanner.BuildPlan(mods, sizes);
                GamePatcher.Apply(gameDir!, plan);
                return plan.Conflicts;
            });
            _shell.Store.SaveAppliedOrder(mods);
            foreach (var c in conflicts)
                _warnings.Add(t.T($"Приоритет у «{c.Winner}» перед «{c.Overridden}» ({c.Asset}).",
                    $"“{c.Winner}” takes priority over “{c.Overridden}” ({c.Asset})."));
            if (mods.Length == 0)
                SetStatus(t.T("Оригинальные файлы игры восстановлены", "Original game files restored"));
            else
                UpdateStatus();
            RenderNotice();
        }
        catch (OriginalAssetsException ex)
        {
            SetStatus(t.T("Не удалось проверить оригиналы версии 1.0.2. Проверьте целостность файлов игры в Steam и повторите попытку.", ex.Message));
        }
        catch (Exception ex)
        {
            SetStatus($"{t.T("Не удалось применить моды", "Could not apply mods")}: {ex.Message}");
        }
        finally
        {
            IsEnabled = true;
        }
    }

    private void OnShowWarnings(object? sender, RoutedEventArgs e) =>
        new Window
        {
            Title = _shell.Text.T("Предупреждения о модах", "Mod warnings"),
            Width = 460,
            Height = 280,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new ScrollViewer
            {
                Margin = new Thickness(16),
                Content = new TextBlock { Text = string.Join("\n\n", _warnings), TextWrapping = TextWrapping.Wrap }
            }
        }.ShowDialog(_shell);

    private void OnOpenModsFolder(object? sender, RoutedEventArgs e) =>
        GameLauncher.OpenFolder(_shell.Library.DirectoryPath);

    private void OnLaunchGame(object? sender, RoutedEventArgs e)
    {
        var gameDir = _shell.Store.Settings.GameDirectory;
        if (!GameLauncher.IsValidGameFolder(gameDir))
        {
            SetStatus(_shell.Text.T("Укажите папку с sonic_pico_park.exe.", "Choose the folder containing sonic_pico_park.exe."));
            return;
        }

        try { GameLauncher.Launch(gameDir!); }
        catch (Exception ex) { SetStatus($"{_shell.Text.T("Не удалось запустить игру", "Could not launch the game")}: {ex.Message}"); }
    }

    private void OnAboutSelected(object? sender, RoutedEventArgs e)
    {
        if (SelectedMod is not null)
            new ModDetailsWindow(_shell.Library, SelectedMod, _shell.Text).ShowDialog(_shell);
    }

    private void OnOpenSelectedFolder(object? sender, RoutedEventArgs e)
    {
        if (SelectedMod is not null)
            GameLauncher.OpenFolder(SelectedMod.FolderPath);
    }

    private async void OnEditSelected(object? sender, RoutedEventArgs e)
    {
        if (SelectedMod is not { } mod)
            return;
        if (await new EditModWindow(_shell.Library, mod, _shell.Text).ShowDialog<bool>(_shell))
            Rebind(mod);
    }

    private async void OnExportSelected(object? sender, RoutedEventArgs e)
    {
        if (SelectedMod is not { } mod)
            return;
        var file = await _shell.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = _shell.Text.T("Экспорт мода", "Export mod"),
            SuggestedFileName = mod.FolderName + ".zip",
            DefaultExtension = "zip",
            FileTypeChoices = [new FilePickerFileType("ZIP") { Patterns = ["*.zip"] }]
        });
        if (file is null)
            return;

        try { _shell.Library.Export(mod, file.Path.LocalPath); }
        catch (Exception ex) { SetStatus($"{_shell.Text.T("Не удалось экспортировать мод", "Could not export mod")}: {ex.Message}"); }
    }

    private void OnDeleteSelected(object? sender, RoutedEventArgs e)
    {
        if (SelectedMod is not { } mod)
            return;
        try
        {
            _shell.Library.Delete(mod);
            _shell.Store.SaveEnabledOrder(_shell.Library.Mods);
            Rebind();
            UpdateStatus();
        }
        catch (Exception ex)
        {
            SetStatus($"{_shell.Text.T("Не удалось удалить мод", "Could not delete mod")}: {ex.Message}");
        }
    }
}
