using System.IO.Compression;
using SkiaSharp;

namespace SppModManager.Core;

public static class ModPlanner
{
    public static ApplyPlan BuildPlan(
        IReadOnlyList<ModEntry> mods,
        IReadOnlyDictionary<string, (int Width, int Height)> gameTextureSizes)
    {
        var textures = new List<TexturePatch>();
        var textureOwners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var labels = new Dictionary<(string, string), string>();
        var labelOwners = new Dictionary<(string, string), string>();
        var conflicts = new List<ConflictInfo>();

        foreach (var mod in mods.Where(m => m.IsEnabled))
        {
            foreach (var (name, rawPng) in ReadModPngs(mod))
            {
                if (!gameTextureSizes.TryGetValue(name, out var expectedSize))
                    continue;

                if (textureOwners.TryGetValue(name, out var winner))
                {
                    conflicts.Add(new ConflictInfo(name + ".png", winner, mod.DisplayName));
                    continue;
                }

                var rgba = DecodePngForUnity(rawPng, expectedSize.Width, expectedSize.Height, $"{mod.DisplayName}/{name}.png");
                textures.Add(new TexturePatch(name, mod.FolderName, rgba, expectedSize.Width, expectedSize.Height));
                textureOwners[name] = mod.DisplayName;
            }

            if (mod.Manifest.Labels is null)
                continue;

            foreach (var (key, langs) in mod.Manifest.Labels)
            {
                foreach (var (lang, value) in langs)
                {
                    var field = (key, lang);
                    if (labelOwners.TryGetValue(field, out var winner))
                    {
                        if (labels[field] != value)
                            conflicts.Add(new ConflictInfo($"{key}/{lang}", winner, mod.DisplayName));
                        continue;
                    }

                    labels[field] = value;
                    labelOwners[field] = mod.DisplayName;
                }
            }
        }

        return new ApplyPlan(textures, labels, conflicts);
    }

    private static IEnumerable<(string Name, byte[] Bytes)> ReadModPngs(ModEntry mod)
    {
        var sppPath = FindPackage(mod);
        if (sppPath is not null)
        {
            using var archive = ZipFile.OpenRead(sppPath);
            foreach (var entry in archive.Entries)
            {
                if (!entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    continue;
                using var src = entry.Open();
                using var ms = new MemoryStream();
                src.CopyTo(ms);
                yield return (Path.GetFileNameWithoutExtension(entry.Name), ms.ToArray());
            }
            yield break;
        }

        foreach (var file in Directory.EnumerateFiles(mod.FolderPath, "*.png"))
            yield return (Path.GetFileNameWithoutExtension(file), File.ReadAllBytes(file));
    }

    private static string? FindPackage(ModEntry mod)
    {
        if (!string.IsNullOrWhiteSpace(mod.Manifest.Assets))
        {
            var requested = Path.Combine(mod.FolderPath, mod.Manifest.Assets!);
            return File.Exists(requested) ? requested : null;
        }

        return Directory.EnumerateFiles(mod.FolderPath, "*.spp").FirstOrDefault();
    }

    private static byte[] DecodePngForUnity(byte[] pngBytes, int expectedW, int expectedH, string label)
    {
        using var decoded = SKBitmap.Decode(pngBytes)
                            ?? throw new InvalidDataException($"Failed to decode PNG: {label}");

        if (decoded.Width != expectedW || decoded.Height != expectedH)
            throw new InvalidDataException(
                $"{label}: got {decoded.Width}x{decoded.Height}, expected {expectedW}x{expectedH}.");

        var info = new SKImageInfo(expectedW, expectedH, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var rgba = new SKBitmap(info);
        using (var canvas = new SKCanvas(rgba))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(1, -1, 0, expectedH / 2f);
            canvas.DrawBitmap(decoded, 0, 0);
        }

        return rgba.Bytes;
    }
}
