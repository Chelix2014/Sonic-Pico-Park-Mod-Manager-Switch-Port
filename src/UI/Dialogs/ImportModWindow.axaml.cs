using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SppModManager.Core;

namespace SppModManager.UI.Dialogs;

public partial class ImportModWindow : Window
{
    private readonly ModLibrary _library = null!;
    private readonly SettingsStore _store = null!;
    private readonly L10n _text = null!;
    private string? _pendingPath;

    public ModEntry? ImportedMod { get; private set; }

    public ImportModWindow() => InitializeComponent();

    public ImportModWindow(ModLibrary library, SettingsStore store, L10n text, string? initialPath = null) : this()
    {
        _library = library;
        _store = store;
        _text = text;

        Title = text.T("Импорт мода", "Import mod");
        ZipBtn.Content = text.T("Архив ZIP", "ZIP archive");
        FolderBtn.Content = text.T("Папка", "Folder");
        HintText.Text = text.T("Выберите архив ZIP или папку мода.", "Choose a ZIP archive or a mod folder.");
        AuthorCap.Text = text.T("Автор", "Author");
        VersionCap.Text = text.T("Версия", "Version");
        DateCap.Text = text.T("Дата релиза", "Release date");
        CancelBtn.Content = text.T("Закрыть", "Close");
        ConfirmBtn.Content = text.T("Импортировать", "Import");

        if (initialPath is not null)
            PreviewPath(initialPath);
    }

    private void PreviewPath(string path)
    {
        try
        {
            var preview = _library.Preview(path);
            _pendingPath = path;
            NameText.Text = preview.DisplayName;
            AuthorText.Text = string.IsNullOrWhiteSpace(preview.Manifest.Author) ? _text.NotSpecified : preview.Manifest.Author;
            VersionText.Text = string.IsNullOrWhiteSpace(preview.Manifest.Version) ? _text.NotSpecified : preview.Manifest.Version;
            DateText.Text = string.IsNullOrWhiteSpace(preview.Manifest.ReleaseDate) ? _text.NotSpecified : preview.Manifest.ReleaseDate;
            DescText.Text = string.IsNullOrWhiteSpace(preview.Manifest.Description) ? _text.NotSpecified : preview.Manifest.Description;
            BannerImage.Source = preview.BannerBytes is not null
                ? new Bitmap(new MemoryStream(preview.BannerBytes))
                : null;
            BannerImage.IsVisible = BannerImage.Source is not null;

            HintText.IsVisible = false;
            PreviewCard.IsVisible = true;
            ConfirmBtn.IsEnabled = true;
        }
        catch (Exception ex)
        {
            _pendingPath = null;
            PreviewCard.IsVisible = false;
            ConfirmBtn.IsEnabled = false;
            HintText.IsVisible = true;
            HintText.Text = $"{_text.T("Не удалось импортировать мод", "Could not import mod")}: {ex.Message}";
        }
    }

    private async void OnPickZip(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = _text.T("Архив ZIP", "ZIP archive"),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("ZIP") { Patterns = ["*.zip"] }]
        });
        if (files.Count > 0)
            PreviewPath(files[0].Path.LocalPath);
    }

    private async void OnPickFolder(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = _text.T("Папка", "Folder"),
            AllowMultiple = false
        });
        if (folders.Count > 0)
            PreviewPath(folders[0].Path.LocalPath);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void OnConfirm(object? sender, RoutedEventArgs e)
    {
        if (_pendingPath is null)
            return;

        try
        {
            ImportedMod = _library.Import(_pendingPath, _store.Settings.EnabledOrder);
            Close(true);
        }
        catch (Exception ex)
        {
            PreviewCard.IsVisible = false;
            ConfirmBtn.IsEnabled = false;
            HintText.IsVisible = true;
            HintText.Text = $"{_text.T("Не удалось импортировать мод", "Could not import mod")}: {ex.Message}";
        }
    }
}
