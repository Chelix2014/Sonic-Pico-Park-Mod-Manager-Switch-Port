using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using SppModManager.Core;

namespace SppModManager.UI.Dialogs;

public partial class ModDetailsWindow : Window
{
    public ModDetailsWindow() => InitializeComponent();

    public ModDetailsWindow(ModLibrary library, ModEntry mod, L10n text) : this()
    {
        Title = mod.DisplayName;
        AuthorCap.Text = text.T("Автор", "Author");
        VersionCap.Text = text.T("Версия", "Version");
        DateCap.Text = text.T("Дата релиза", "Release date");
        DescCap.Text = text.T("Описание", "Description");
        CloseBtn.Content = text.T("Закрыть", "Close");

        TitleText.Text = mod.DisplayName;
        AuthorText.Text = string.IsNullOrWhiteSpace(mod.Manifest.Author) ? text.NotSpecified : mod.Manifest.Author;
        VersionText.Text = string.IsNullOrWhiteSpace(mod.Manifest.Version) ? text.NotSpecified : mod.Manifest.Version;
        DateText.Text = string.IsNullOrWhiteSpace(mod.Manifest.ReleaseDate) ? text.NotSpecified : mod.Manifest.ReleaseDate;
        DescText.Text = string.IsNullOrWhiteSpace(mod.Manifest.Description) ? text.NotSpecified : mod.Manifest.Description;

        var banner = library.FindBannerPath(mod);
        if (banner is not null)
        {
            try { BannerImage.Source = new Bitmap(banner); }
            catch { BannerImage.Source = null; }
        }
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
