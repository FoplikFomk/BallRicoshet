using System;
using System.Collections.Generic;

namespace BallRicoshet.Systems;

public sealed class UserProfile
{
    public string Uid { get; set; } = "";
    public string DisplayId { get; set; } = "";
    public string Nickname { get; set; } = "";
    public string NicknameColor { get; set; } = "#FFFFFF";
    public string Title { get; set; } = "";                  // "“ест-јккаунт" Ч только дл€ теб€
    public string IconId { get; set; } = "default";          // базова€ иконка профил€
    public string FavoriteFighterId { get; set; } = "pruzek"; // любимый боец
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastActiveAt { get; set; } = DateTime.UtcNow;
    public int Coins { get; set; } = 0;
    public int Crystals { get; set; } = 0;
    public int BestScore { get; set; } = 0;
    public int TotalMatches { get; set; } = 0;
    public int TotalWins { get; set; } = 0;
    public int LoginStreak { get; set; } = 0;
    public DateTime LastLoginDate { get; set; } = DateTime.UtcNow;
    public DateTime? LastStreakClaimDate { get; set; }       // когда последний раз забирал ежедневку
    public DateTime? NicknameLastChangedAt { get; set; }     // когда мен€л ник (1 раз в мес€ц)
    public int Mmr { get; set; } = 0;
    public int BestMmr { get; set; } = 0;
    public int BossRushBest { get; set; } = 0;
    public int PlaytimeMinutes { get; set; } = 0;
    public string SelectedFighterId { get; set; } = "pruzek";
    public string SelectedPassiveId { get; set; } = "passive1";
    public string SelectedGadgetId { get; set; } = "gadget1";
    public string SelectedAbilityId { get; set; } = "ability1";   // ability1 или ability2, работает на E
    public Dictionary<string, int> FighterMatches { get; set; } = new();
}