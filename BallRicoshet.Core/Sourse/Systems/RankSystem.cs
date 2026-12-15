using System.Collections.Generic;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;

namespace BallRicoshet.Systems;

/// <summary>Счётчик боёв по бойцам и ранг (щит) по порогам.</summary>
public static class RankSystem
{
    private static readonly int[] Steps = { 0, 10, 50, 100, 200, 300, 500, 1000, 2000, 3000, 5000, 10000 };
    private static readonly Dictionary<string, Bitmap?> Cache = new();

    public static string RankName(int matches)
    {
        int r = 0;
        foreach (var s in Steps) if (matches >= s) r = s;
        return r.ToString();
    }

    public static Bitmap? LoadShield(int matches)
    {
        string name = RankName(matches);
        if (Cache.TryGetValue(name, out var cached)) return cached;
        Bitmap? bmp = null;
        try { bmp = new Bitmap(AssetLoader.Open(new Uri($"avares://BallRicoshet/assets/ui/ranks/rank_{name}.png"))); }
        catch { }
        Cache[name] = bmp;
        return bmp;
    }

    public static int GetMatches(UserProfile? p, string fighterId)
        => p != null && p.FighterMatches.TryGetValue(fighterId, out var n) ? n : 0;

    /// <summary>Засчитывает завершённый бой. Возвращает новое число боёв этого бойца.</summary>
    public static int AddMatch(UserProfile p, string fighterId, bool won)
    {
        int n = GetMatches(p, fighterId) + 1;
        p.FighterMatches[fighterId] = n;
        p.TotalMatches++;
        if (won) p.TotalWins++;
        return n;
    }
}