using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace BallRicoshet.Systems;

public static class FirebaseAuthService
{
    private const string ApiKey = "AIzaSyD5EDgbmFb_3cDNFtii_fLpO8EddSGCty8";

    private static readonly HttpClient _http = new HttpClient();
    private static string TokenPath
    {
        get
        {
            try { Directory.CreateDirectory(DeviceIdentity.DataDir); } catch { }
            return Path.Combine(DeviceIdentity.DataDir, "firebase_token.txt");
        }
    }
    private static string LegacyTokenPath => Path.Combine(AppContext.BaseDirectory, "firebase_token.txt");

    private static string _idToken = "";
    private static string _refreshToken = "";
    private static string _uid = "";

    public static string? CurrentUserId => string.IsNullOrEmpty(_uid) ? null : _uid;
    public static string CurrentIdToken => _idToken;

    public static async Task<bool> SignInAnonymouslyAsync()
    {
        try
        {
            var tokenPath = TokenPath;
            string saved = "";
            if (File.Exists(tokenPath)) saved = File.ReadAllText(tokenPath).Trim();
            else if (File.Exists(LegacyTokenPath)) saved = File.ReadAllText(LegacyTokenPath).Trim();   // миграция

            if (!string.IsNullOrEmpty(saved))
            {
                Log("Auth: restoring");
                if (await TryRefreshAsync(saved))
                {
                    Log($"Auth: RESTORED uid={_uid}");
                    FirebaseDatabaseService.IdToken = _idToken;
                    SaveToken(tokenPath, _refreshToken);
                    return true;
                }
            }

            Log("Auth: new anon");
            if (await CreateAnonymousAsync())
            {
                Log($"Auth: NEW uid={_uid}");
                FirebaseDatabaseService.IdToken = _idToken;
                SaveToken(tokenPath, _refreshToken);
                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            Log("=== Auth EXCEPTION ===");
            Log(ex.ToString());
            return false;
        }
    }
    public static async Task<bool> RefreshSessionAsync()
    {
        if (string.IsNullOrEmpty(_refreshToken)) return false;
        if (!await TryRefreshAsync(_refreshToken)) return false;
        FirebaseDatabaseService.IdToken = _idToken;
        SaveToken(TokenPath, _refreshToken);
        return true;
    }
    // Привязка email к текущему анонимному аккаунту
    public static async Task<(bool ok, string error)> LinkEmailAsync(string email, string password)
    {
        try
        {
            Log($"Auth: link email {email}");
            if (string.IsNullOrEmpty(_idToken))
                return (false, "Не авторизован");

            var url = $"https://identitytoolkit.googleapis.com/v1/accounts:update?key={ApiKey}";
            var body = new
            {
                idToken = _idToken,
                email = email,
                password = password,
                returnSecureToken = true
            };
            var json = JsonSerializer.Serialize(body);

            var response = await _http.PostAsync(url,
                new StringContent(json, Encoding.UTF8, "application/json"));

            var text = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Log($"Auth link failed: {text}");
                return (false, ParseFirebaseError(text));
            }

            var result = JsonSerializer.Deserialize<AuthResponse>(text);
            if (result?.IdToken is not null)
            {
                _idToken = result.IdToken;
                _refreshToken = result.RefreshToken ?? _refreshToken;
                FirebaseDatabaseService.IdToken = _idToken;
                SaveToken(TokenPath, _refreshToken);
            }

            Log("Auth: email linked successfully");
            return (true, "");
        }
        catch (Exception ex)
        {
            Log($"Auth link exception: {ex.Message}");
            return (false, ex.Message);
        }
    }

    // Вход по email (переключение на существующий аккаунт)
    public static async Task<(bool ok, string error)> SignInWithEmailAsync(string email, string password)
    {
        try
        {
            Log($"Auth: sign in email {email}");

            var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={ApiKey}";
            var body = new
            {
                email = email,
                password = password,
                returnSecureToken = true
            };
            var json = JsonSerializer.Serialize(body);

            var response = await _http.PostAsync(url,
                new StringContent(json, Encoding.UTF8, "application/json"));

            var text = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Log($"Auth sign in failed: {text}");
                return (false, ParseFirebaseError(text));
            }

            var result = JsonSerializer.Deserialize<AuthResponse>(text);
            if (result is null)
                return (false, "Ошибка ответа");

            _idToken = result.IdToken ?? "";
            _refreshToken = result.RefreshToken ?? "";
            _uid = result.LocalId ?? "";
            FirebaseDatabaseService.IdToken = _idToken;

            SaveToken(TokenPath, _refreshToken);

            Log($"Auth: signed in uid={_uid}");
            return (true, "");
        }
        catch (Exception ex)
        {
            Log($"Auth sign in exception: {ex.Message}");
            return (false, ex.Message);
        }
    }

    private static string ParseFirebaseError(string json)
    {
        try
        {
            var doc = JsonSerializer.Deserialize<JsonElement>(json);
            if (doc.TryGetProperty("error", out var err) &&
                err.TryGetProperty("message", out var msg))
            {
                var m = msg.GetString() ?? "";
                return m switch
                {
                    "EMAIL_EXISTS" => "Эта почта уже привязана",
                    "EMAIL_NOT_FOUND" => "Аккаунт с такой почтой не найден",
                    "INVALID_PASSWORD" => "Неверный пароль",
                    "INVALID_EMAIL" => "Неверный email",
                    "WEAK_PASSWORD" => "Слишком простой пароль",
                    "CREDENTIAL_TOO_OLD_LOGIN_AGAIN" => "Перезайдите в аккаунт",
                    _ => m
                };
            }
        }
        catch { }
        return "Ошибка";
    }

    private static async Task<bool> CreateAnonymousAsync()
    {
        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signUp?key={ApiKey}";
        var body = new { returnSecureToken = true };
        var json = JsonSerializer.Serialize(body);

        var response = await _http.PostAsync(url,
            new StringContent(json, Encoding.UTF8, "application/json"));

        var text = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            Log($"Auth signUp failed: {text}");
            return false;
        }

        var result = JsonSerializer.Deserialize<AuthResponse>(text);
        if (result is null) return false;

        _idToken = result.IdToken ?? "";
        _refreshToken = result.RefreshToken ?? "";
        _uid = result.LocalId ?? "";
        return true;
    }

    private static async Task<bool> TryRefreshAsync(string refreshToken)
    {
        try
        {
            var url = $"https://securetoken.googleapis.com/v1/token?key={ApiKey}";
            var body = $"grant_type=refresh_token&refresh_token={Uri.EscapeDataString(refreshToken)}";

            var response = await _http.PostAsync(url,
                new StringContent(body, Encoding.UTF8, "application/x-www-form-urlencoded"));

            var text = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Log($"Auth refresh failed: {text}");
                return false;
            }

            var result = JsonSerializer.Deserialize<RefreshResponse>(text);
            if (result is null) return false;

            _idToken = result.IdToken ?? "";
            _refreshToken = result.RefreshToken ?? "";
            _uid = result.UserId ?? "";
            return true;
        }
        catch (Exception ex)
        {
            Log($"Auth refresh exception: {ex.Message}");
            return false;
        }
    }

    private static void SaveToken(string path, string token)
    {
        try { File.WriteAllText(path, token); }
        catch { }
    }

    private static void Log(string line) => AppLog.Write(line);

    private sealed class AuthResponse
    {
        [JsonPropertyName("idToken")] public string? IdToken { get; set; }
        [JsonPropertyName("refreshToken")] public string? RefreshToken { get; set; }
        [JsonPropertyName("localId")] public string? LocalId { get; set; }
    }

    private sealed class RefreshResponse
    {
        [JsonPropertyName("id_token")] public string? IdToken { get; set; }
        [JsonPropertyName("refresh_token")] public string? RefreshToken { get; set; }
        [JsonPropertyName("user_id")] public string? UserId { get; set; }
    }
}