using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Globalization;

namespace BallRicoshet.Systems;

public static class FirebaseDatabaseService
{
    private const string ProjectId = "ballricoshet";
    private const string BaseUrl = $"https://firestore.googleapis.com/v1/projects/{ProjectId}/databases/(default)/documents";

    private static readonly HttpClient _http = new HttpClient();

    public static string? IdToken { get; set; }

    public static bool Initialize()
    {
        Log("DB: init (REST)");
        if (string.IsNullOrEmpty(IdToken))
        {
            Log("DB: no idToken");
            return false;
        }
        return true;
    }

    public static async Task<UserProfile?> GetOrCreateProfileAsync(string uid)
    {
        if (string.IsNullOrEmpty(IdToken)) return null;

        try
        {
            var url = $"{BaseUrl}/users/{uid}/profile/main";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Add("Authorization", $"Bearer {IdToken}");

            var response = await _http.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                Log("DB: profile loaded");
                return ParseProfile(text, uid);
            }

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                Log("DB: creating profile");
                var profile = new UserProfile
                {
                    Uid = uid,
                    DisplayId = GenerateDisplayId(),
                    Nickname = "",
                    CreatedAt = DateTime.UtcNow,
                    LastActiveAt = DateTime.UtcNow,
                    LastLoginDate = DateTime.UtcNow,
                };
                await SaveProfileAsync(uid, profile);
                return profile;
            }

            Log($"DB: get failed {response.StatusCode}: {text}");
            return null;
        }
        catch (Exception ex)
        {
            Log("=== DB GET EXCEPTION ===");
            Log(ex.ToString());
            return null;
        }
    }

    public static async Task<bool> SaveProfileAsync(string uid, UserProfile profile)
    {
        if (string.IsNullOrEmpty(IdToken)) return false;
        try
        {
            profile.LastActiveAt = DateTime.UtcNow;
            var json = ProfileToJson(profile);
            var url = $"{BaseUrl}/users/{uid}/profile/main";

            for (int attempt = 0; attempt < 2; attempt++)
            {
                var request = new HttpRequestMessage(HttpMethod.Patch, url)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                };
                request.Headers.Add("Authorization", $"Bearer {IdToken}");

                var response = await _http.SendAsync(request);
                if (response.IsSuccessStatusCode) { Log("DB: profile saved"); return true; }

                var text = await response.Content.ReadAsStringAsync();
                if (attempt == 0 && response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                    && await FirebaseAuthService.RefreshSessionAsync())
                {
                    Log("DB: token expired, refreshed, retry");
                    continue;
                }
                Log($"DB: save failed {response.StatusCode}: {text}");
                return false;
            }
            return false;
        }
        catch (Exception ex)
        {
            Log("=== DB SAVE EXCEPTION ===");
            Log(ex.ToString());
            return false;
        }
    }
    private static string ProfileToJson(UserProfile p)
    {
        var fm = new Dictionary<string, object>();
        foreach (var kv in p.FighterMatches) fm[kv.Key] = new { integerValue = kv.Value.ToString() };

        var fields = new Dictionary<string, object>
        {
            ["uid"] = new { stringValue = p.Uid },
            ["displayId"] = new { stringValue = p.DisplayId },
            ["nickname"] = new { stringValue = p.Nickname },
            ["nicknameColor"] = new { stringValue = p.NicknameColor },
            ["title"] = new { stringValue = p.Title },
            ["iconId"] = new { stringValue = p.IconId },
            ["favoriteFighterId"] = new { stringValue = p.FavoriteFighterId },
            ["createdAt"] = new { timestampValue = Ts(p.CreatedAt) },
            ["lastActiveAt"] = new { timestampValue = Ts(p.LastActiveAt) },
            ["coins"] = new { integerValue = p.Coins.ToString() },
            ["crystals"] = new { integerValue = p.Crystals.ToString() },
            ["bestScore"] = new { integerValue = p.BestScore.ToString() },
            ["totalMatches"] = new { integerValue = p.TotalMatches.ToString() },
            ["totalWins"] = new { integerValue = p.TotalWins.ToString() },
            ["loginStreak"] = new { integerValue = p.LoginStreak.ToString() },
            ["lastLoginDate"] = new { timestampValue = Ts(p.LastLoginDate) },
            ["lastStreakClaimDate"] = new { timestampValue = Ts(p.LastStreakClaimDate) },
            ["nicknameLastChangedAt"] = new { timestampValue = Ts(p.NicknameLastChangedAt) },
            ["mmr"] = new { integerValue = p.Mmr.ToString() },
            ["bestMmr"] = new { integerValue = p.BestMmr.ToString() },
            ["bossRushBest"] = new { integerValue = p.BossRushBest.ToString() },
            ["playtimeMinutes"] = new { integerValue = p.PlaytimeMinutes.ToString() },
            ["selectedFighterId"] = new { stringValue = p.SelectedFighterId },
            ["selectedPassiveId"] = new { stringValue = p.SelectedPassiveId },
            ["selectedGadgetId"] = new { stringValue = p.SelectedGadgetId },
            ["selectedAbilityId"] = new { stringValue = p.SelectedAbilityId },
            ["fighterMatches"] = new { mapValue = new { fields = fm } },
        };
        return JsonSerializer.Serialize(new { fields });
    }

    private static UserProfile? ParseProfile(string json, string uid)
    {
        try
        {
            var doc = JsonSerializer.Deserialize<JsonElement>(json);
            var profile = new UserProfile { Uid = uid };

            if (doc.TryGetProperty("fields", out var fields))
            {
                profile.DisplayId = GetString(fields, "displayId");
                profile.Nickname = GetString(fields, "nickname");
                profile.NicknameColor = GetString(fields, "nicknameColor");
                profile.Title = GetString(fields, "title");
                profile.IconId = GetString(fields, "iconId");
                profile.FavoriteFighterId = GetString(fields, "favoriteFighterId");
                profile.Coins = GetInt(fields, "coins");
                profile.Crystals = GetInt(fields, "crystals");
                profile.BestScore = GetInt(fields, "bestScore");
                profile.TotalMatches = GetInt(fields, "totalMatches");
                profile.TotalWins = GetInt(fields, "totalWins");
                profile.LoginStreak = GetInt(fields, "loginStreak");
                profile.Mmr = GetInt(fields, "mmr");
                profile.BestMmr = GetInt(fields, "bestMmr");
                profile.BossRushBest = GetInt(fields, "bossRushBest");
                profile.PlaytimeMinutes = GetInt(fields, "playtimeMinutes");
                profile.CreatedAt = GetDate(fields, "createdAt");
                profile.LastActiveAt = GetDate(fields, "lastActiveAt");
                profile.LastLoginDate = GetDate(fields, "lastLoginDate");
                profile.LastStreakClaimDate = GetNullableDate(fields, "lastStreakClaimDate");
                profile.NicknameLastChangedAt = GetNullableDate(fields, "nicknameLastChangedAt");
                if (string.IsNullOrEmpty(profile.NicknameColor)) profile.NicknameColor = "#FFFFFF";
                if (string.IsNullOrEmpty(profile.IconId)) profile.IconId = "default";
                if (string.IsNullOrEmpty(profile.FavoriteFighterId) || profile.FavoriteFighterId == "pruzhek") profile.FavoriteFighterId = "pruzek";
                profile.SelectedFighterId = GetString(fields, "selectedFighterId");
                profile.SelectedPassiveId = GetString(fields, "selectedPassiveId");
                profile.SelectedGadgetId = GetString(fields, "selectedGadgetId");
                profile.SelectedAbilityId = GetString(fields, "selectedAbilityId");
                if (string.IsNullOrEmpty(profile.SelectedFighterId) || profile.SelectedFighterId == "pruzhek") profile.SelectedFighterId = "pruzek";
                if (string.IsNullOrEmpty(profile.SelectedPassiveId)) profile.SelectedPassiveId = "passive1";
                if (string.IsNullOrEmpty(profile.SelectedGadgetId)) profile.SelectedGadgetId = "gadget1";
                if (string.IsNullOrEmpty(profile.SelectedAbilityId)) profile.SelectedAbilityId = "ability1";
                if (fields.TryGetProperty("fighterMatches", out var fmEl) &&
                    fmEl.TryGetProperty("mapValue", out var mv) && mv.TryGetProperty("fields", out var mf))
                {
                    foreach (var prop in mf.EnumerateObject())
                        if (prop.Value.TryGetProperty("integerValue", out var iv) && int.TryParse(iv.GetString(), out var n))
                            profile.FighterMatches[prop.Name] = n;
                }
            }

            if (string.IsNullOrEmpty(profile.DisplayId))
                profile.DisplayId = GenerateDisplayId();

            return profile;
        }
        catch (Exception ex)
        {
            Log($"Parse error: {ex.Message}");
            return null;
        }
    }


    private static string GetString(JsonElement fields, string name)
    {
        if (fields.TryGetProperty(name, out var f) && f.TryGetProperty("stringValue", out var v))
            return v.GetString() ?? "";
        return "";
    }

    private static int GetInt(JsonElement fields, string name)
    {
        if (fields.TryGetProperty(name, out var f) && f.TryGetProperty("integerValue", out var v))
            return int.TryParse(v.GetString(), out var result) ? result : 0;
        return 0;
    }
    private static string Ts(DateTime? d)
    {
        if (d is null || d.Value.Year <= 1) return "0001-01-01T00:00:00Z";
        var v = d.Value.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(d.Value, DateTimeKind.Utc)
            : d.Value.ToUniversalTime();
        return v.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);
    }

    private static bool TryParseUtc(string? s, out DateTime d)
        => DateTime.TryParse(s, CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d);

    private static DateTime GetDate(JsonElement fields, string name)
    {
        if (fields.TryGetProperty(name, out var f) && f.TryGetProperty("timestampValue", out var v)
            && TryParseUtc(v.GetString(), out var r)) return r;
        return DateTime.UtcNow;
    }

    private static DateTime? GetNullableDate(JsonElement fields, string name)
    {
        if (fields.TryGetProperty(name, out var f) && f.TryGetProperty("timestampValue", out var v))
        {
            var str = v.GetString();
            if (string.IsNullOrEmpty(str) || str.StartsWith("0001")) return null;
            return TryParseUtc(str, out var r) ? r : null;
        }
        return null;
    }

    private static string GenerateDisplayId()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
        var rng = new Random();
        var result = new char[10];
        for (int i = 0; i < result.Length; i++)
            result[i] = chars[rng.Next(chars.Length)];
        return new string(result);
    }

    private static void Log(string line) => AppLog.Write(line);
}