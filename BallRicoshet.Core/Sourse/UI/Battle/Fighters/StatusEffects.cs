using Avalonia.Media;
using System.Collections.Generic;

namespace BallRicoshet.UI.Battle;

public enum StatusKind { Buff, Debuff }

/// <summary>Max = 0 → у статуса нет таймера (полоска не рисуется).</summary>
public readonly record struct StatusView(string Id, string Glyph, string Name, Color Color,
                                         float Left, float Max, StatusKind Kind);

public static class StatusEffects
{
    public const float StunMax = 0.4f, BurnMax = 3f, BerserkMax = 6f,
                       SpeedMax = 5f, StealthMax = 8f, ComboMax = 1f;

    /// <summary>Собирает активные статусы по таймерам бойца. mine = союзник наблюдателя.</summary>
    public static void Collect(Fighter f, List<StatusView> o, bool mine)
    {
        // дебаффы
        if (f.StunTimer > 0)
            o.Add(new("stun", "О", "Оглушение", Color.FromRgb(255, 225, 80), f.StunTimer, StunMax, StatusKind.Debuff));
        if (f.BurnTimer > 0)
            o.Add(new("burn", "Г", "Поджог", Color.FromRgb(255, 130, 40), f.BurnTimer, BurnMax, StatusKind.Debuff));
        if (f.MarkTimer > 0)
        {
            bool inf = float.IsInfinity(f.MarkTimer);
            o.Add(new("mark", "М", "Метка", Color.FromRgb(255, 230, 60),
                inf ? 0 : f.MarkTimer, inf ? 0 : 5f, StatusKind.Debuff));
        }

        // баффы
        if (f.BerserkTimer > 0)
            o.Add(new("berserk", "Б", "Берсерк", Color.FromRgb(255, 80, 70), f.BerserkTimer, BerserkMax, StatusKind.Buff));
        if (f.SpeedBoostTimer > 0)
            o.Add(new("speed", "У", "Ускорение", Color.FromRgb(90, 255, 150), f.SpeedBoostTimer, SpeedMax, StatusKind.Buff));
        if (f.StealthTimer > 0 && mine)
            o.Add(new("stealth", "Н", "Невидимость", Color.FromRgb(170, 150, 255), f.StealthTimer, StealthMax, StatusKind.Buff));
        if (f.PierceNext)
            o.Add(new("pierce", "»", "Насквозь", Color.FromRgb(255, 120, 220), 0, 0, StatusKind.Buff));
        if (f.InFog && mine)
            o.Add(new("fog", "Т", "Туман", Color.FromRgb(200, 190, 255), 0, 0, StatusKind.Buff));
        if (f.ComboCount > 0 && f.ComboTimer > 0)
            o.Add(new("combo", f.ComboCount.ToString(), "Серия", Color.FromRgb(227, 179, 65), f.ComboTimer, ComboMax, StatusKind.Buff));
    }
}