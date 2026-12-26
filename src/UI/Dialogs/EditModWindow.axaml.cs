using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SppModManager.Core;

namespace SppModManager.UI.Dialogs;

public partial class EditModWindow : Window
{
    private readonly ModLibrary _library = null!;
    private readonly ModEntry _mod = null!;
    private string? _newBannerPath;

    public EditModWindow() => InitializeComponent();

    public EditModWindow(ModLibrary library, ModEntry mod, L10n text) : this()
    {
        _library = library;
        _mod = mod;

        Title = text.T("Редактировать мод", "Edit mod");
        FolderTitle.Text = mod.FolderName;
        NameLabel.Text = text.T("Название", "Name");
        AuthorLabel.Text = text.T("Автор", "Author");
        VersionLabel.Text = text.T("Версия", "Version");
        DateLabel.Text = text.T("Дата релиза", "Release date");
        PackageLabel.Text = text.T("Пакет", "Package");
        PackageBtn.Content = text.T("Обзор…", "Browse…");
        DescLabel.Text = text.T("Описание", "Description");
        BannerLabel.Text = text.T("Баннер", "Banner");
        BannerBtnText.Text = text.T("Выбрать баннер", "Choose banner");
        BannerHint.Text = text.T("Нажмите на картинку, чтобы заменить баннер", "Click the image to change the banner");
        CancelBtn.Content = text.T("Закрыть", "Close");
        SaveBtn.Content = text.T("Сохранить", "Save");

        NameBox.Text = mod.Manifest.Name ?? mod.FolderName;
        AuthorBox.Text = mod.Manifest.Author ?? "";
        VersionBox.Text = mod.Manifest.Version ?? "";
        DateBox.Text = mod.Manifest.ReleaseDate ?? "";
        PackageBox.Text = mod.Manifest.Assets ?? "";
        DescBox.Text = mod.Manifest.Description ?? "";

        ShowBanner(library.FindBannerPath(mod));
    }

    private void ShowBanner(string? path)
    {
        if (path is null || !File.Exists(path))
            return;
        try
        {
            BannerPreview.Source = new Bitmap(path);
            BannerBtnText.IsVisible = false;
            BannerHint.IsVisible = true;
        }
        catch
        {
            BannerPreview.Source = null;
        }
    }

    private async void OnChoosePackage(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("SPP package") { Patterns = ["*.spp"] }]
        });
        if (files.Count == 0)
            return;

        var selected = files[0].Path.LocalPath;
        if (Path.GetDirectoryName(selected)?.Equals(_mod.FolderPath, StringComparison.OrdinalIgnoreCase) == true)
            PackageBox.Text = Path.GetFileName(selected);
    }

    private async void OnChooseBanner(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Images") { Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp"] }
            ]
        });
        if (files.Count == 0)
            return;

        _newBannerPath = files[0].Path.LocalPath;
        ShowBanner(_newBannerPath);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnSave(object? sender, RoutedEventArgs e)
    {
        var pkg = PackageBox.Text?.Trim();
        var updated = new ModManifest
        {
            Name = NameBox.Text,
            Author = AuthorBox.Text,
            Version = VersionBox.Text,
            ReleaseDate = DateBox.Text,
            Description = DescBox.Text,
            Banner = _mod.Manifest.Banner,
            Assets = string.IsNullOrEmpty(pkg) ? null : pkg,
            Labels = _mod.Manifest.Labels,
            Extra = _mod.Manifest.Extra
        };

        _library.SaveManifest(_mod, updated, _newBannerPath);
        Close(true);
    }
}
