using System.IO.Compression;
using System.Text.Json;

namespace SppModManager.Core;

public sealed class ModLibrary
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly string[] BannerExtensions = [".png", ".jpg", ".jpeg", ".webp"];

    public string DirectoryPath { get; set; }
    private readonly List<ModEntry> _mods = [];
    public IReadOnlyList<ModEntry> Mods => _mods;

    public ModLibrary(string directoryPath)
    {
        DirectoryPath = directoryPath;
        Directory.CreateDirectory(DirectoryPath);
    }

    public void Refresh(IReadOnlyList<string> enabledOrder)
    {
        Directory.CreateDirectory(DirectoryPath);
        var enabledSet = new HashSet<string>(enabledOrder, StringComparer.OrdinalIgnoreCase);
        var byFolder = new Dictionary<string, ModEntry>(StringComparer.OrdinalIgnoreCase);

        foreach (var dir in Directory.EnumerateDirectories(DirectoryPath))
        {
            var folderName = Path.GetFileName(dir);
            byFolder[folderName] = new ModEntry
            {
                FolderName = folderName,
                FolderPath = dir,
                Manifest = ReadManifest(dir),
                IsEnabled = enabledSet.Contains(folderName)
            };
        }

        _mods.Clear();
        foreach (var name in enabledOrder)
            if (byFolder.Remove(name, out var entry))
                _mods.Add(entry);

        _mods.AddRange(byFolder.Values);
        SortMods();
    }

    public void Toggle(ModEntry mod)
    {
        mod.IsEnabled = !mod.IsEnabled;
        SortMods();
    }

    public void DisableAll()
    {
        foreach (var mod in Mods)
            mod.IsEnabled = false;
        SortMods();
    }

    public bool ReverseEnabled()
    {
        var enabled = _mods.Where(m => m.IsEnabled).ToList();
        if (enabled.Count < 2)
            return false;

        enabled.Reverse();
        var disabled = _mods.Where(m => !m.IsEnabled).ToList();
        _mods.Clear();
        _mods.AddRange(enabled);
        _mods.AddRange(disabled);
        SortMods();
        return true;
    }

    public bool MoveTo(ModEntry mod, ModEntry target)
    {
        if (!mod.IsEnabled || !target.IsEnabled || mod == target)
            return false;
        int index = _mods.IndexOf(target);
        if (index < 0 || !_mods.Remove(mod))
            return false;
        _mods.Insert(index, mod);
        return true;
    }

    private void SortMods()
    {
        // Keep the relative load order of enabled mods, including newly checked ones.
        var enabled = Mods.Where(m => m.IsEnabled).ToList();
        var disabled = Mods.Where(m => !m.IsEnabled)
            .OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(m => m.FolderName, StringComparer.OrdinalIgnoreCase).ToList();
        _mods.Clear();
        _mods.AddRange(enabled);
        _mods.AddRange(disabled);
    }

    public ModManifest ReadManifest(string folder)
    {
        var path = Path.Combine(folder, "mod.json");
        return File.Exists(path)
            ? DeserializeManifest(File.ReadAllText(path))
            : new ModManifest { Name = Path.GetFileName(folder) };
    }

    private static ModManifest DeserializeManifest(string text) =>
        JsonSerializer.Deserialize<ModManifest>(text.TrimStart('\uFEFF'), JsonOpts) ?? new ModManifest();

    public void SaveManifest(ModEntry entry, ModManifest updated, string? newBannerPath)
    {
        if (!string.IsNullOrEmpty(newBannerPath) && File.Exists(newBannerPath))
        {
            var ext = Path.GetExtension(newBannerPath).ToLowerInvariant();
            var target = Path.Combine(entry.FolderPath, "banner" + ext);
            File.Copy(newBannerPath, target, overwrite: true);
            updated.Banner = Path.GetFileName(target);
        }

        var path = Path.Combine(entry.FolderPath, "mod.json");
        File.WriteAllText(path, JsonSerializer.Serialize(updated, JsonOpts));
        entry.Manifest = updated;
        SortMods();
    }

    public ModPreview Preview(string sourcePath)
    {
        if (File.Exists(sourcePath) && Path.GetExtension(sourcePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var archive = ZipFile.OpenRead(sourcePath);
            var manifestEntry = archive.Entries.FirstOrDefault(e =>
                Path.GetFileName(e.FullName).Equals("mod.json", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("ZIP does not contain mod.json.");

            using var stream = manifestEntry.Open();
            using var reader = new StreamReader(stream);
            var manifest = DeserializeManifest(reader.ReadToEnd());
            var name = string.IsNullOrWhiteSpace(manifest.Name)
                ? Path.GetFileNameWithoutExtension(sourcePath)
                : manifest.Name!;

            byte[]? bannerBytes = null;
            var bannerCandidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(manifest.Banner))
                bannerCandidates.Add(manifest.Banner!);
            bannerCandidates.AddRange(BannerExtensions.Select(ext => "banner" + ext));

            var manifestDir = Path.GetDirectoryName(manifestEntry.FullName)?.Replace('\\', '/') ?? "";
            var bannerEntry = archive.Entries.FirstOrDefault(e =>
            {
                var entryDir = Path.GetDirectoryName(e.FullName)?.Replace('\\', '/') ?? "";
                return entryDir.Equals(manifestDir, StringComparison.OrdinalIgnoreCase)
                       && bannerCandidates.Any(c => e.Name.Equals(c, StringComparison.OrdinalIgnoreCase));
            });
            if (bannerEntry is not null)
            {
                using var bs = bannerEntry.Open();
                using var ms = new MemoryStream();
                bs.CopyTo(ms);
                bannerBytes = ms.ToArray();
            }

            return new ModPreview(name, manifest, bannerBytes);
        }

        if (Directory.Exists(sourcePath))
        {
            var manifest = ReadManifest(sourcePath);
            var name = string.IsNullOrWhiteSpace(manifest.Name)
                ? Path.GetFileName(Path.TrimEndingDirectorySeparator(sourcePath))
                : manifest.Name!;
            var bannerPath = FindBannerPath(sourcePath, manifest);
            var bannerBytes = bannerPath is not null ? File.ReadAllBytes(bannerPath) : null;
            return new ModPreview(name, manifest, bannerBytes);
        }

        throw new FileNotFoundException("Source not found.", sourcePath);
    }

    public ModEntry Import(string sourcePath, IReadOnlyList<string> enabledOrder)
    {
        Directory.CreateDirectory(DirectoryPath);
        var tempDir = Path.Combine(Path.GetTempPath(), "spp-import-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string modRoot;
            string defaultName;

            if (File.Exists(sourcePath) && Path.GetExtension(sourcePath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            {
                ZipFile.ExtractToDirectory(sourcePath, tempDir, overwriteFiles: true);
                var manifestPath = Directory.EnumerateFiles(tempDir, "mod.json", SearchOption.AllDirectories).FirstOrDefault()
                                   ?? throw new InvalidDataException("ZIP does not contain mod.json.");
                modRoot = Path.GetDirectoryName(manifestPath)!;
                defaultName = Path.GetFileNameWithoutExtension(sourcePath);
            }
            else if (Directory.Exists(sourcePath))
            {
                modRoot = sourcePath;
                defaultName = Path.GetFileName(Path.TrimEndingDirectorySeparator(sourcePath));
            }
            else
            {
                throw new FileNotFoundException("Source not found.", sourcePath);
            }

            var manifest = ReadManifest(modRoot);
            var folderName = SanitizeFolderName(string.IsNullOrWhiteSpace(manifest.Name) ? defaultName : manifest.Name!);
            var dest = Path.Combine(DirectoryPath, folderName);

            if (Path.GetFullPath(modRoot).Equals(Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Mod is already in the mods folder.");

            if (Directory.Exists(dest))
                Directory.Delete(dest, recursive: true);

            CopyDirectory(modRoot, dest);
            Refresh(enabledOrder);
            return Mods.First(m => m.FolderName.Equals(folderName, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    public void Export(ModEntry entry, string destinationZip)
    {
        if (File.Exists(destinationZip))
            File.Delete(destinationZip);
        ZipFile.CreateFromDirectory(entry.FolderPath, destinationZip, CompressionLevel.Optimal, includeBaseDirectory: true);
    }

    public void Delete(ModEntry entry)
    {
        if (Directory.Exists(entry.FolderPath))
            Directory.Delete(entry.FolderPath, recursive: true);
        _mods.Remove(entry);
        SortMods();
    }

    public string? FindBannerPath(ModEntry entry) => FindBannerPath(entry.FolderPath, entry.Manifest);

    public static string? FindBannerPath(string folderPath, ModManifest manifest)
    {
        if (!string.IsNullOrWhiteSpace(manifest.Banner))
        {
            var candidate = Path.Combine(folderPath, manifest.Banner!);
            if (File.Exists(candidate))
                return candidate;
        }

        foreach (var ext in BannerExtensions)
        {
            var candidate = Path.Combine(folderPath, "banner" + ext);
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public static string SanitizeFolderName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim(' ', '.');
        return string.IsNullOrEmpty(clean) ? "mod" : clean;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
        foreach (var dir in Directory.EnumerateDirectories(source))
            CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
    }
}
