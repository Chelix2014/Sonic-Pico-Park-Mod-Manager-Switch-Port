using System.Text.Json;

namespace SppModManager.Core;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string FilePath { get; }
    public AppSettings Settings { get; }

    public SettingsStore(string appDir)
    {
        FilePath = Path.GetFullPath(Path.Combine(appDir, "settings.json"));
        Settings = Load();
    }

    public string ResolveModsDirectory(string? path) =>
        Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? "mods" : path, Path.GetDirectoryName(FilePath)!);

    public void SetModsDirectory(string path)
    {
        var relative = Path.GetRelativePath(Path.GetDirectoryName(FilePath)!, path);
        Settings.ModsDirectory = relative == "mods" ? null :
            relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar) ? path : relative;
        Save();
    }

    private AppSettings Load()
    {
        if (!File.Exists(FilePath))
            return new AppSettings();

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOpts) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(Settings, JsonOpts));
        File.Move(tmp, FilePath, overwrite: true);
    }

    public void SaveEnabledOrder(IEnumerable<ModEntry> mods)
    {
        Settings.EnabledOrder = mods.Where(m => m.IsEnabled).Select(m => m.FolderName).ToList();
        Save();
    }

    public void SaveAppliedOrder(IEnumerable<ModEntry> mods)
    {
        var order = mods.Where(m => m.IsEnabled).Select(m => m.FolderName).ToList();
        Settings.EnabledOrder = [.. order];
        Settings.AppliedOrder = order;
        Save();
    }
}
