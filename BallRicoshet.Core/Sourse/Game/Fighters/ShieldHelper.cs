namespace BallRicoshet.Game.Fighters;

public static class ShieldHelper
{
    public static string GetShieldPath(int matches)
    {
        return matches switch
        {
            >= 10000 => "assets/ui/shields/shield_10000.png",
            >= 5000 => "assets/ui/shields/shield_5000.png",
            >= 3000 => "assets/ui/shields/shield_3000.png",
            >= 2000 => "assets/ui/shields/shield_2000.png",
            >= 1000 => "assets/ui/shields/shield_1000.png",
            >= 500 => "assets/ui/shields/shield_500.png",
            >= 300 => "assets/ui/shields/shield_300.png",
            >= 200 => "assets/ui/shields/shield_200.png",
            >= 100 => "assets/ui/shields/shield_100.png",
            >= 50 => "assets/ui/shields/shield_50.png",
            >= 10 => "assets/ui/shields/shield_10.png",
            _ => ""
        };
    }

    public static string GetBestFighterId(System.Collections.Generic.Dictionary<string, int> matches)
    {
        if (matches == null || matches.Count == 0) return "";

        string bestId = "";
        int bestCount = -1;

        foreach (var kv in matches)
        {
            if (kv.Value > bestCount)
            {
                bestCount = kv.Value;
                bestId = kv.Key;
            }
        }
        return bestId;
    }

    public static int GetBestFighterMatches(System.Collections.Generic.Dictionary<string, int> matches)
    {
        if (matches == null || matches.Count == 0) return 0;

        int best = 0;
        foreach (var kv in matches)
            if (kv.Value > best) best = kv.Value;
        return best;
    }

    public static string GetFighterDisplayName(string fighterId)
    {
        return fighterId switch
        {
            "pruzhek" => "Прузек",
            "bruks" => "Брукс",
            "reiko" => "Рейко",
            _ => "—"
        };
    }
}