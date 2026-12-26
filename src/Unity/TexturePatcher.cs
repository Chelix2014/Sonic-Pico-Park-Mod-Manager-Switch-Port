using System.Buffers.Binary;
using System.Text;
using AssetsTools.NET;
using SppModManager.Core;

namespace SppModManager.Unity;

public static class TexturePatcher
{
    public const int ClassId = 28;

    public static Dictionary<string, (int Width, int Height)> ScanSizes(string gameDir)
    {
        var result = new Dictionary<string, (int, int)>(StringComparer.OrdinalIgnoreCase);

        foreach (var assetFilePath in GamePatcher.EnumerateAssetFiles(gameDir))
        {
            var rawBytes = File.ReadAllBytes(AssetBackup.GetSourcePath(gameDir, assetFilePath));
            var assetsFile = new AssetsFile();
            using var reader = new AssetsFileReader(new MemoryStream(rawBytes, writable: false));
            assetsFile.Read(reader);

            foreach (var info in assetsFile.AssetInfos)
            {
                if (info.TypeId != ClassId)
                    continue;

                var start = (int)info.GetAbsoluteByteOffset(assetsFile);
                var payload = rawBytes.AsSpan(start, (int)info.ByteSize);
                var name = GamePatcher.ReadUnityString(payload, out var hdr);
                if (name is null || hdr + 12 > payload.Length)
                    continue;

                var width = BinaryPrimitives.ReadInt32LittleEndian(payload.Slice(hdr + 4, 4));
                var height = BinaryPrimitives.ReadInt32LittleEndian(payload.Slice(hdr + 8, 4));
                if (width > 0 && height > 0)
                    result.TryAdd(name, (width, height));
            }
        }

        return result;
    }

    public static byte[] RedirectToStream(
        byte[] original,
        string name,
        TexturePatch patch,
        string assetFileName,
        IDictionary<string, MemoryStream> streams)
    {
        var suffix = assetFileName.Equals("resources.assets", StringComparison.OrdinalIgnoreCase)
            ? ""
            : "__" + Path.GetFileNameWithoutExtension(assetFileName);
        var safeOwner = ModLibrary.SanitizeFolderName(patch.OwnerFolder);
        var relStream = $"{safeOwner}/{safeOwner}{suffix}.resS";

        if (!streams.TryGetValue(relStream, out var stream))
            streams[relStream] = stream = new MemoryStream();

        var pad = (int)((16 - stream.Length % 16) % 16);
        if (pad > 0)
            stream.Write(new byte[pad]);

        var streamOffset = (ulong)stream.Position;
        stream.Write(patch.RgbaBytes);

        return PatchObject(original, name, patch.Width, patch.Height,
            patch.RgbaBytes.Length, streamOffset, $"mods_applied/{relStream}");
    }

    private static byte[] PatchObject(
        byte[] original,
        string name,
        int width,
        int height,
        int dataLength,
        ulong streamOffset,
        string streamPath)
    {
        var hdr = GamePatcher.Align4(4 + Encoding.UTF8.GetByteCount(name));
        var tailOffset = FindStreamDataStart(original);
        if (tailOffset < 0)
            throw new InvalidDataException($"Could not locate m_StreamData in texture '{name}'.");

        var pathBytes = Encoding.UTF8.GetBytes(streamPath);
        using var ms = new MemoryStream(tailOffset + 16 + pathBytes.Length + 4);
        ms.Write(original, 0, tailOffset);

        Span<byte> buf = stackalloc byte[12];
        BinaryPrimitives.WriteUInt64LittleEndian(buf, streamOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(buf[8..], (uint)dataLength);
        ms.Write(buf);

        BinaryPrimitives.WriteInt32LittleEndian(buf, pathBytes.Length);
        ms.Write(buf[..4]);
        ms.Write(pathBytes);
        var pad = (4 - pathBytes.Length % 4) % 4;
        if (pad > 0)
            ms.Write(new byte[pad]);

        var result = ms.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(hdr + 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(hdr + 8), height);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(hdr + 12), dataLength);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(hdr + 16), 0);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(hdr + 20), 4);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(hdr + 24), 1);
        return result;
    }

    private static int FindStreamDataStart(byte[] obj)
    {
        var marker = Encoding.ASCII.GetString(obj).LastIndexOf(".resS", StringComparison.OrdinalIgnoreCase);
        if (marker < 0)
            return -1;

        var start = marker;
        while (start > 0 && obj[start - 1] >= 0x20 && obj[start - 1] < 0x7F)
            start--;

        return start >= 16 ? start - 16 : -1;
    }
}
