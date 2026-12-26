using System.Buffers.Binary;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SppModManager.Unity;

public static class LabelPatcher
{
    public const int ClassId = 49;
    public const string CharNameAsset = "CharNameText";

    private static readonly Dictionary<string, int> LanguageIndices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ja"] = 0, ["en"] = 1, ["fr"] = 2, ["it"] = 3, ["de"] = 4,
        ["es"] = 5, ["ko"] = 6, ["zh-Hant"] = 7, ["zh-Hans"] = 8,
        ["ru"] = 9, ["pl"] = 10, ["tr"] = 11, ["pt"] = 12, ["th"] = 13
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static byte[]? PatchCharNames(byte[] original, IReadOnlyDictionary<(string Key, string Lang), string> labels)
    {
        var name = GamePatcher.ReadUnityString(original, out var hdr);
        if (name is null || hdr + 4 > original.Length)
            return null;

        var scriptLen = BinaryPrimitives.ReadInt32LittleEndian(original.AsSpan(hdr, 4));
        var jsonText = Encoding.UTF8.GetString(original, hdr + 4, scriptLen);
        var root = JsonNode.Parse(jsonText)?.AsObject();
        var items = root?["textDatas"]?.AsArray();
        if (items is null)
            return null;

        var changed = false;
        foreach (var node in items)
        {
            var id = node?["id"]?.GetValue<string>();
            var texts = node?["texts"]?.AsArray();
            if (id is null || texts is null)
                continue;

            foreach (var ((key, lang), value) in labels)
            {
                if (key == id && LanguageIndices.TryGetValue(lang, out var idx) && idx < texts.Count)
                {
                    texts[idx] = value;
                    changed = true;
                }
            }
        }

        if (!changed)
            return null;

        var newJson = Encoding.UTF8.GetBytes(root!.ToJsonString(JsonOpts));
        using var ms = new MemoryStream(hdr + 4 + newJson.Length + 4);
        ms.Write(original, 0, hdr);

        Span<byte> lenBuf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(lenBuf, newJson.Length);
        ms.Write(lenBuf);
        ms.Write(newJson);

        var pad = (4 - newJson.Length % 4) % 4;
        if (pad > 0)
            ms.Write(new byte[pad]);

        return ms.ToArray();
    }
}
