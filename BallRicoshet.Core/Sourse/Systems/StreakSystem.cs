using System;

namespace BallRicoshet.Systems;

public static class StreakSystem
{
    private static DateTime? LastDay(UserProfile p)
        => p.LastStreakClaimDate?.ToUniversalTime().Date;

    public static bool CanClaimToday(UserProfile profile)
    {
        if (!ServerClock.IsSynced) return false;   // без серверного времени награда не выдаётся
        var last = LastDay(profile);
        return last is null || ServerClock.UtcNow.Date > last.Value;
    }

    /// <summary>Серия для показа: если пропущен день, 0.</summary>
    public static int DisplayStreak(UserProfile profile)
    {
        var last = LastDay(profile);
        if (last is null) return 0;
        int gap = (ServerClock.UtcNow.Date - last.Value).Days;
        return gap > 1 ? 0 : profile.LoginStreak;
    }

    public static (int coins, int newStreak) ClaimDaily(UserProfile profile, Random rng)
    {
        if (!CanClaimToday(profile)) return (0, profile.LoginStreak);

        var now = ServerClock.UtcNow;
        var last = LastDay(profile);

        if (last is null || (now.Date - last.Value).Days > 1) profile.LoginStreak = 1;
        else profile.LoginStreak++;

        profile.LastStreakClaimDate = now;
        profile.LastLoginDate = now;

        int coins = RollReward(rng);
        profile.Coins += coins;
        return (coins, profile.LoginStreak);
    }

    private static int RollReward(Random rng)
    {
        int roll = rng.Next(100);
        if (roll < 40) return rng.Next(5, 11);
        if (roll < 70) return rng.Next(11, 21);
        if (roll < 85) return rng.Next(21, 31);
        if (roll < 95) return rng.Next(31, 41);
        return rng.Next(41, 51);
    }
}