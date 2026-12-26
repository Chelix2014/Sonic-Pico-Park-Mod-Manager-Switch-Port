using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SppModManager.Updates;

internal record Release(string Tag, Version Version, long AssetId, long Size, string Digest);
internal sealed class GitHubUpdates
{
    internal const string Repository = "SmileyWorld/Sonic-Pico-Park-Mod-Manager";
    private const string Api = "https://api.github.com/repos/" + Repository + "/releases/";
    private const int MaxBytes = 256 * 1024 * 1024;
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 2 * 1024 * 1024
    };
    private readonly HttpClient _client;
    public GitHubUpdates(HttpClient? client = null) => _client = client ?? Client;

    public static Version Current => typeof(GitHubUpdates).Assembly.GetName().Version!;
    public static string DisplayVersion => Current.ToString(Current.Revision > 0 ? 4 : Current.Build > 0 ? 3 : 2);

    private async Task<HttpResponseMessage> GetAsync(Uri uri, bool asset, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.ParseAdd("SppModManager/" + DisplayVersion);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(
            asset ? "application/octet-stream" : "application/vnd.github+json"));
        return await _client.SendAsync(request,
            asset ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead, token);
    }

    public async Task<Release?> CheckAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        using var response = await GetAsync(new Uri(Api + "latest"), false, timeout.Token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token));
        return Parse(json.RootElement, Current);
    }

    internal static Release? Parse(JsonElement root, Version current)
    {
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"\Av[0-9]+(?:\.[0-9]+){1,3}\z") || !Version.TryParse(tag[1..], out var v))
            throw new InvalidDataException();
        var version = new Version(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
        if (version <= current) return null;
        var filename = $"Sonic-Pico-Park-Mod-Manager-{tag}-win-x64.zip";
        var assets = root.GetProperty("assets").EnumerateArray()
            .Where(a => a.GetProperty("name").GetString() == filename).ToList();
        if (assets.Count != 1) throw new InvalidDataException();
        var asset = assets[0];
        var id = asset.GetProperty("id").GetInt64();
        var size = asset.GetProperty("size").GetInt64();
        var digest = asset.GetProperty("digest").GetString() ?? "";
        if (id <= 0 || size is <= 0 or > MaxBytes || asset.GetProperty("state").GetString() != "uploaded"
            || !Regex.IsMatch(digest, @"\Asha256:[a-fA-F0-9]{64}\z")) throw new InvalidDataException();
        return new Release(tag, version, id, size, digest[7..]);
    }

    private async Task<HttpResponseMessage> OpenAsset(Release release, CancellationToken token)
    {
        var uri = new Uri(Api + "assets/" + release.AssetId);
        for (int i = 0; i < 4; i++)
        {
            var response = await GetAsync(uri, true, token);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)
                    || response.Headers.Location is not { IsAbsoluteUri: true } next
                    || next.Scheme != "https" || next.Port != 443 || next.UserInfo.Length != 0
                    || next.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com"))
                    throw new HttpRequestException();
                uri = next;
            }
        }
        throw new HttpRequestException();
    }

    public async Task<string> DownloadAsync(Release release, string stage, IProgress<int> progress, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        token = timeout.Token;
        using var response = await OpenAsset(release, token);
        if (response.Content.Headers.ContentLength is long length && length != release.Size)
            throw new InvalidDataException();
        await using var input = await response.Content.ReadAsStreamAsync(token);
        await using var zip = new FileStream(Path.Combine(stage, "download.zip"), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        await CopyLimited(input, zip, release.Size, progress, token);
        zip.Position = 0;
        var hash = await SHA256.HashDataAsync(zip, token);
        if (!Convert.ToHexString(hash).Equals(release.Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException();
        zip.Position = 0;
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read, true);
        if (archive.Entries.Count != 1 || archive.Entries[0].FullName != Installer.ExeName
            || archive.Entries[0].Length is <= 0 or > MaxBytes) throw new InvalidDataException();
        var entry = archive.Entries[0];
        var path = Path.Combine(stage, Installer.ExeName);
        await using (var source = entry.Open())
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            await CopyLimited(source, output, entry.Length, null, token);
        var info = FileVersionInfo.GetVersionInfo(path);
        if (info.OriginalFilename != "SppModManager.dll" || info.ProductName != "SppModManager"
            || !Version.TryParse(info.FileVersion, out var version) || version != release.Version || version <= Current)
            throw new InvalidDataException();
        await using var exe = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(exe, token));
    }

    private static async Task CopyLimited(Stream input, Stream output, long size, IProgress<int>? progress, CancellationToken token)
    {
        var buffer = new byte[81920];
        long total = 0;
        int previous = -1;
        int read;
        while ((read = await input.ReadAsync(buffer, token)) > 0)
        {
            total += read;
            if (total > size) throw new InvalidDataException();
            await output.WriteAsync(buffer.AsMemory(0, read), token);
            var percent = (int)(100 * total / size);
            if (percent != previous) progress?.Report(percent);
            previous = percent;
        }
        if (total != size) throw new InvalidDataException();
    }
}
