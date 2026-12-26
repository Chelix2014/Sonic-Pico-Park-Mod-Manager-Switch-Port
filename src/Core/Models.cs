using System.Text.Json;
using System.Text.Json.Serialization;

namespace SppModManager.Core;

public sealed class ModManifest
{
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("author")] public string? Author { get; set; }
    [JsonPropertyName("version")] public string? Version { get; set; }
    [JsonPropertyName("release_date")] public string? ReleaseDate { get; set; }
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("banner")] public string? Banner { get; set; }
    [JsonPropertyName("assets")] public string? Assets { get; set; }
    [JsonPropertyName("labels")] public Dictionary<string, Dictionary<string, string>>? Labels { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class ModEntry
{
    public required string FolderName { get; init; }
    public required string FolderPath { get; init; }
    public required ModManifest Manifest { get; set; }
    public bool IsEnabled { get; internal set; }
    public string DisplayVersion => string.IsNullOrWhiteSpace(Manifest.Version) ? "—" : Manifest.Version;
    public string DisplayAuthor => string.IsNullOrWhiteSpace(Manifest.Author) ? "—" : Manifest.Author;
    public string DisplayName => string.IsNullOrWhiteSpace(Manifest.Name) ? FolderName : Manifest.Name!;
}

public sealed class AppSettings
{
    public string? GameDirectory { get; set; }
    public string? ModsDirectory { get; set; }
    public string Theme { get; set; } = "dark";
    public string Language { get; set; } = "en";
    public List<string> EnabledOrder { get; set; } = [];
    public List<string> AppliedOrder { get; set; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed record ModPreview(string DisplayName, ModManifest Manifest, byte[]? BannerBytes);
public sealed record ConflictInfo(string Asset, string Winner, string Overridden);
public sealed record TexturePatch(string Name, string OwnerFolder, byte[] RgbaBytes, int Width, int Height);
public sealed record ApplyPlan(
    List<TexturePatch> Textures,
    Dictionary<(string Key, string Lang), string> Labels,
    List<ConflictInfo> Conflicts);
