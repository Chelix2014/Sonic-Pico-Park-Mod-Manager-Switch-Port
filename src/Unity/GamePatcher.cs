using System.Buffers.Binary;
using System.Text;
using AssetsTools.NET;
using SppModManager.Core;

namespace SppModManager.Unity;

public static class GamePatcher
{
    public static void Apply(string gameDir, ApplyPlan plan)
    {
        AssetBackup.Restore(gameDir, keepBackups: true);

        if (plan.Textures.Count == 0 && plan.Labels.Count == 0)
            return;

        Directory.CreateDirectory(AssetBackup.BackupDir(gameDir));
        Directory.CreateDirectory(AssetBackup.AppliedDir(gameDir));

        var texturesByName = plan.Textures.ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
        var streams = new Dictionary<string, MemoryStream>(StringComparer.OrdinalIgnoreCase);

        foreach (var assetFilePath in EnumerateAssetFiles(gameDir))
        {
            var fileName = Path.GetFileName(assetFilePath);
            var rawBytes = File.ReadAllBytes(AssetBackup.GetSourcePath(gameDir, assetFilePath));

            var assetsFile = new AssetsFile();
            using var reader = new AssetsFileReader(new MemoryStream(rawBytes, writable: false));
            assetsFile.Read(reader);

            var touched = false;

            foreach (var info in assetsFile.AssetInfos)
            {
                if (info.TypeId != TexturePatcher.ClassId && info.TypeId != LabelPatcher.ClassId)
                    continue;

                var start = (int)info.GetAbsoluteByteOffset(assetsFile);
                var payload = rawBytes.AsSpan(start, (int)info.ByteSize);
                var name = ReadUnityString(payload, out _);
                if (name is null)
                    continue;

                if (info.TypeId == TexturePatcher.ClassId && texturesByName.TryGetValue(name, out var patch))
                {
                    info.SetNewData(TexturePatcher.RedirectToStream(payload.ToArray(), name, patch, fileName, streams));
                    touched = true;
                }
                else if (info.TypeId == LabelPatcher.ClassId
                         && plan.Labels.Count > 0
                         && name.Equals(LabelPatcher.CharNameAsset, StringComparison.Ordinal))
                {
                    var updated = LabelPatcher.PatchCharNames(payload.ToArray(), plan.Labels);
                    if (updated is not null)
                    {
                        info.SetNewData(updated);
                        touched = true;
                    }
                }
            }

            if (!touched)
                continue;

            AssetBackup.EnsureBackedUp(gameDir, fileName, rawBytes);

            using var outStream = new MemoryStream();
            using (var writer = new AssetsFileWriter(outStream))
                assetsFile.Write(writer, 0);

            AssetBackup.WriteAtomic(assetFilePath, outStream.ToArray());
        }

        var appliedDir = AssetBackup.AppliedDir(gameDir);
        foreach (var (relPath, ms) in streams)
        {
            var fullPath = Path.Combine(appliedDir, relPath.Replace('/', Path.DirectorySeparatorChar));
            AssetBackup.WriteAtomic(fullPath, ms.ToArray());
        }
    }

    public static void RestoreOriginal(string gameDir) => AssetBackup.Restore(gameDir, keepBackups: false);

    public static IEnumerable<string> EnumerateAssetFiles(string gameDir) =>
        Directory.EnumerateFiles(Path.Combine(gameDir, GameLauncher.DataFolderName), "*.assets", SearchOption.TopDirectoryOnly)
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);

    public static string? ReadUnityString(ReadOnlySpan<byte> data, out int alignedEnd)
    {
        alignedEnd = 0;
        if (data.Length < 4)
            return null;

        var len = BinaryPrimitives.ReadInt32LittleEndian(data);
        if (len < 0 || len > 256 || 4 + len > data.Length)
            return null;

        alignedEnd = Align4(4 + len);
        return Encoding.UTF8.GetString(data.Slice(4, len));
    }

    public static int Align4(int n) => (n + 3) & ~3;
}
