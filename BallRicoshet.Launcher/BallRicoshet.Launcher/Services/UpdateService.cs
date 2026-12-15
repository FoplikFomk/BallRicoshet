using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace BallRicoshet.Launcher.Services;

public sealed class Manifest
{
    [JsonPropertyName("version")] public string Version { get; set; } = "0.0.0";
    [JsonPropertyName("files")] public ManifestFile[] Files { get; set; } = Array.Empty<ManifestFile>();
}

public sealed class ManifestFile
{
    [JsonPropertyName("path")] public string Path { get; set; } = "";
    [JsonPropertyName("hash")] public string Hash { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("url")] public string Url { get; set; } = "";
}

public sealed class UpdateService
{
    // ⚠️ ЗАМЕНИ <user> и <repo> на свои GitHub-логин и репозиторий!
    private const string ManifestUrl =
        "https://github.com/<Foplikfomk>/<BallRicoshet>/releases/latest/download/version.json";

    private readonly HttpClient _http;
    public string RootDir { get; }
    public string GameDir { get; }
    public string GameExe => Path.Combine(GameDir, "BallRicoshet.Desktop.exe");
    private string VersionFile => Path.Combine(RootDir, "installed_version.txt");

    public UpdateService()
    {
        RootDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BallRicoshet");
        GameDir = Path.Combine(RootDir, "game");
        Directory.CreateDirectory(GameDir);
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
    }

    public string LocalVersion => File.Exists(VersionFile) ? File.ReadAllText(VersionFile).Trim() : "0.0.0";

    public async Task<Manifest?> FetchAsync(CancellationToken ct = default)
    {
        for (int i = 0; i < 2; i++)
        {
            try { return JsonSerializer.Deserialize<Manifest>(await _http.GetStringAsync(ManifestUrl, ct)); }
            catch when (i == 0) { await Task.Delay(1500, ct); }
        }
        return null;
    }

    public async Task ApplyAsync(Manifest m, IProgress<(int done, int total, string file)> progress, CancellationToken ct = default)
    {
        int done = 0, total = m.Files.Length;
        foreach (var f in m.Files)
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.Combine(GameDir, f.Path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

            if (File.Exists(dest) && await Sha256Async(dest, ct) == f.Hash)
            {
                progress.Report((++done, total, f.Path));
                continue;
            }

            var tmp = dest + ".part";
            using (var resp = await _http.GetAsync(f.Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();
                await using var src = await resp.Content.ReadAsStreamAsync(ct);
                await using var dst = File.Create(tmp);
                await src.CopyToAsync(dst, ct);
            }
            File.Move(tmp, dest, true);
            progress.Report((++done, total, f.Path));
        }
        await File.WriteAllTextAsync(VersionFile, m.Version, ct);
    }

    private static async Task<string> Sha256Async(string path, CancellationToken ct)
    {
        await using var fs = File.OpenRead(path);
        using var sha = SHA256.Create();
        return Convert.ToHexString(await sha.ComputeHashAsync(fs, ct)).ToLowerInvariant();
    }
}