using System;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace BallRicoshet.Systems;

public static class UpdateChecker
{
    /// <summary>Версия этой сборки. Меняй при каждом релизе.</summary>
    public const string CurrentVersion = "0.0.3.1";

    private const string Url = "https://ballricoshet-server-1.onrender.com/version";

    public sealed record Info(string Version, string Tg, string Itch);
    public sealed record Result(bool Failed, Info? Newer);

    public static async Task<Result> CheckAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };   // Render может просыпаться
            var json = await http.GetStringAsync(Url);
            var info = JsonSerializer.Deserialize<Info>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (info == null) return new Result(true, null);

            if (Version.TryParse(info.Version, out var server) &&
                Version.TryParse(CurrentVersion, out var mine) && server > mine)
                return new Result(false, info);

            return new Result(false, null);
        }
        catch { return new Result(true, null); }
    }

    public static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}