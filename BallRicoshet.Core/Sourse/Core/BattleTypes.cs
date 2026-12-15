using System.Collections.Generic;
using Avalonia.Media;

namespace BallRicoshet.UI.Battle;

/// <summary>„то контроллер (игрок или бот) хочет сделать в этом кадре.</summary>
public struct FighterInput
{
    public Vec2 Move;      // направление движени€ (не об€зательно нормализованное)
    public Vec2 Aim;       // точка прицеливани€ в мировых координатах
    public bool Attack;    // удерживаетс€ атака
    public bool Ult;       // нажата ульта
    public bool Ability1;  // нажата способность 1
    public bool Ability2;  // нажата способность 2
    public bool Gadget;    // нажата доп. способность
    public bool Charge;    // ѕ ћ удерживаетс€ (зар€дка  онденсатора)
}

public interface IFighterController
{
    FighterInput Think(BattleWorld world, Fighter self, float dt);
}

public readonly record struct Wall(float X, float Y, float W, float H, bool Hard = false)
{
    public float Right => X + W;
    public float Bottom => Y + H;
}

/// <summary>ќдин залп (например 3 снар€да ѕрузека). Ќужен дл€ зар€дки ульты "все 3 попали".</summary>
public sealed class Volley
{
    public int Size = 3;
    public int Hits;
    public bool Awarded;
}

public sealed class Projectile
{
    public Fighter Owner = null!;
    public string? Sprite;             // текстура снар€да, например "fx/reiko_proj.png"
    public Vec2 Pos, Vel;
    public float Radius = 9f;
    public float Damage;
    public float RangeLeft;
    public bool Pierce;          // пробивает живые цели (стены всЄ равно останавливают)
    public Color Color;
    public Volley? Volley;
    public bool Dead;
    public bool Homing;                // м€гкое самонаведение
    public Fighter? HomingTarget;
    public float TurnRate = 2.5f;      // рад/сек, чем меньше, тем м€гче
    public bool Bounce;                // рикошетит от стен без лимита
    public float BounceDmgMul = 1f;    // множитель урона после первого рикошета
    public float StunOnHit;            // оглушение при попадании
    public float BounceGain;           // + к урону за каждый рикошет ( онденсатор)
    public int BounceGainMax = 4;
    public int BounceCount;
    public int ChainLevel;             // 0 = основной, 1-2 = цепные (÷епной зар€д)
    public float MarkOnHit;            // метка –ейко при попадании (секунды, Infinity = до смерти)
    public Fighter? OnlyTarget;        // бьЄт только эту цель (цепной отскок)
    public bool SeeThrough;            // самонаведение игнорирует кусты и невидимость
    public readonly HashSet<Fighter> AlreadyHit = new();
    public bool SpriteUpright;         // true: текстура не вращаетс€ (улыбка ѕрузека)
}

public sealed class FogZone
{
    public Vec2 Pos;
    public float Radius;
    public float Life;
    public Fighter Owner = null!;
    public bool IsArena;
    public float Age;                 // сколько существует
    public bool Rose;                 // стены арены уже выехали
    public readonly HashSet<Fighter> Inside = new();
    public readonly HashSet<Fighter> Outside = new();
    public readonly Dictionary<Fighter, float> BumpCd = new();
}

public sealed class FloatingText
{
    public Vec2 Pos;
    public string Text = "";
    public Color Color;
    public float Life, MaxLife, Size = 22f;
}

public sealed class Particle
{
    public Vec2 Pos, Vel;
    public Color Color;
    public float Life, MaxLife, Size;
}
public sealed class KillFeedEntry
{
    public string Killer = "", Victim = "";
    public int KillerTeam;
    public float Life = 5f;
}
public sealed class SlashFx
{
    public Vec2 Pos;
    public float Angle, Size, Life, MaxLife;
    public string Sprite = "";
}