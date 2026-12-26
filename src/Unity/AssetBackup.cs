using System.Security.Cryptography;
using System.Text.RegularExpressions;
using SppModManager.Core;

namespace SppModManager.Unity;

public sealed class OriginalAssetsException : IOException
{
    public OriginalAssetsException() : base("Cannot verify original Sonic Pico Park 1.0.2 files. Verify game files in Steam before applying mods.") { }
}

public static class AssetBackup
{
    public const string BackupDirName = "SppModManager Backups";
    public const string AppliedDirName = "mods_applied";
    private const string LegacyDirName = "Sonic Pico Park Mod Manager Backups";
    private const string Resources = "resources.assets";

    // Retail Windows 1.0.2, Steam build 27222901. The .resS stream is never patched in place.
    private const string OriginalHash = "3F7DBC5E3EF3FE34072B511BD3563C098542CAD44044E05B8AD5FAD65990B727";
    private const string StreamHash = "B2383FEAA9D176DD9ADE8A1FC09098B890E705A4EF9F6BCA1100788340DC4E79";

    public static string BackupDir(string gameDir) => Path.Combine(gameDir, BackupDirName);
    public static string AppliedDir(string gameDir) => Path.Combine(gameDir, GameLauncher.DataFolderName, AppliedDirName);

    private static bool Matches(string path, string expected)
    {
        if (!File.Exists(path)) return false;
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)) == expected;
    }

    private static void CheckInstallation(string gameDir, string live)
    {
        var manifest = Path.GetFullPath(Path.Combine(gameDir, "..", "..", $"appmanifest_{GameLauncher.SteamAppId}.acf"));
        if (File.Exists(manifest) && !Regex.IsMatch(File.ReadAllText(manifest), @"""buildid""\s+""27222901""", RegexOptions.IgnoreCase))
            throw new OriginalAssetsException();
        if (!Matches(live + ".resS", StreamHash))
            throw new OriginalAssetsException();
    }

    public static string GetSourcePath(string gameDir, string assetFilePath)
    {
        var name = Path.GetFileName(assetFilePath);
        var backup = Path.Combine(BackupDir(gameDir), name + ".original");
        if (!name.Equals(Resources, StringComparison.OrdinalIgnoreCase))
            return File.Exists(backup) ? backup : assetFilePath;

        // A previous manager may have been active when the first backup was made.
        foreach (var candidate in new[] { backup, assetFilePath, Path.Combine(gameDir, LegacyDirName, name + ".original") })
            if (Matches(candidate, OriginalHash)) return candidate;
        throw new OriginalAssetsException();
    }

    private static void ValidateSource(string name, byte[] bytes)
    {
        if (name.Equals(Resources, StringComparison.OrdinalIgnoreCase))
        {
            if (Convert.ToHexString(SHA256.HashData(bytes)) != OriginalHash)
                throw new OriginalAssetsException();
        }
        else if (bytes.AsSpan().IndexOf("mods_applied/"u8) >= 0)
            throw new OriginalAssetsException();
    }

    public static void EnsureBackedUp(string gameDir, string fileName, byte[] originalBytes)
    {
        ValidateSource(fileName, originalBytes);
        var backup = Path.Combine(BackupDir(gameDir), fileName + ".original");
        if (File.Exists(backup))
        {
            if (!fileName.Equals(Resources, StringComparison.OrdinalIgnoreCase) || Matches(backup, OriginalHash))
                return;
            // Keep the rejected file outside the set of restorable *.original files.
            File.Copy(backup, backup + "." + Guid.NewGuid().ToString("N") + ".rejected");
        }
        WriteAtomic(backup, originalBytes);
    }

    public static void Restore(string gameDir, bool keepBackups)
    {
        var dataDir = Path.Combine(gameDir, GameLauncher.DataFolderName);
        var live = Path.Combine(dataDir, Resources);
        CheckInstallation(gameDir, live);
        var backupDir = BackupDir(gameDir);
        var appliedDir = AppliedDir(gameDir);
        var restore = new List<(string Target, byte[] Bytes)>();

        // Validate every source before replacing files or removing the existing streams.
        var targets = GamePatcher.EnumerateAssetFiles(gameDir).Append(live);
        if (Directory.Exists(backupDir))
            targets = targets.Concat(Directory.EnumerateFiles(backupDir, "*.assets.original")
                .Select(p => Path.Combine(dataDir, Path.GetFileNameWithoutExtension(p))));
        foreach (var target in targets.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(target);
            var source = GetSourcePath(gameDir, target);
            var bytes = File.ReadAllBytes(source);
            ValidateSource(name, bytes);
            if (source != target || File.Exists(Path.Combine(backupDir, name + ".original")))
                restore.Add((target, bytes));
        }

        foreach (var (target, bytes) in restore)
        {
            var name = Path.GetFileName(target);
            if (keepBackups) EnsureBackedUp(gameDir, name, bytes);
            WriteAtomic(target, bytes);
        }
        if (Directory.Exists(appliedDir))
            Directory.Delete(appliedDir, recursive: true);
        if (!keepBackups)
            foreach (var (target, _) in restore)
                File.Delete(Path.Combine(backupDir, Path.GetFileName(target) + ".original"));
    }

    public static void WriteAtomic(string path, byte[] data)
    {
        var dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(tmp, data);
            File.Move(tmp, path, overwrite: true);
        }
        finally { File.Delete(tmp); }
    }
}
