using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BallRicoshet.Game;

namespace BallRicoshet.Systems;

/// <summary>Локальная копия профиля с подписью. Защищает от потери прогресса и от правки файла «в лоб».</summary>
public static class LocalProfileStore
{
    private static readonly object Gate = new();
    private static string FilePath => Path.Combine(DeviceIdentity.DataDir, "profile.dat");

    private static string Sign(string json)
        => Convert.ToHexString(HMACSHA256.HashData(DeviceIdentity.SignKey, Encoding.UTF8.GetBytes(json)));

    public static string Serialize(UserProfile p) => JsonSerializer.Serialize(p);

    public static void Save(UserProfile? p)
    {
        if (p == null) return;
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(DeviceIdentity.DataDir);
                var json = Serialize(p);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, Sign(json) + "\n" + json);
                File.Move(tmp, FilePath, true);
            }
        }
        catch { }
    }

    public static UserProfile? Load()
    {
        try
        {
            lock (Gate)
            {
                if (!File.Exists(FilePath)) return null;
                var text = File.ReadAllText(FilePath);
                int nl = text.IndexOf('\n');
                if (nl < 0) return null;
                var sig = text[..nl].Trim();
                var json = text[(nl + 1)..];
                if (!string.Equals(sig, Sign(json), StringComparison.OrdinalIgnoreCase)) return null;   // файл правили
                return JsonSerializer.Deserialize<UserProfile>(json);
            }
        }
        catch { return null; }
    }
}