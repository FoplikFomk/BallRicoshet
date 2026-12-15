using System;

namespace BallRicoshet.UI.Battle;

/// <summary>Живой боец на арене (состояние). Правила бойца лежат в FighterDef.</summary>
public sealed class Fighter
{
    public FighterDef Def { get; }
    public int Team { get; }
    public IFighterController Controller { get; }
    public string Name { get; set; }

    public Vec2 Pos;
    public Vec2 Vel;
    public Vec2 Facing = new(1, 0);

    public float Hp;
    public float UltCharge;

    // Кулдауны
    public float AttackCd, Ability1Cd, Ability2Cd, GadgetCd;

    // Универсальные статусы (их можно переиспользовать у других бойцов)
    public float StealthTimer;            // невидимость (ульта)
    public float PhaseTimer;              // проход сквозь стены
    public float SpeedBoostTimer;
    public float SpeedBoostMul = 1f;
    public bool InFog;                    // стоит в собственном тумане
    public bool InBush;
    public float StuckTime;
    public float RevealTimer;    // после атаки/попадания виден даже в кусте
    public Vec2 Home;            // точка спавна NPC
    public float NpcWindup;      // замах NPC 0..1 (для отрисовки)
    public bool IsNpc => Def is NpcDef;
    public bool PierceNext;               // следующая атака пробивает
    public bool HomingNext;               // следующая атака самонаводящаяся
    public float DashTimer;
    public Vec2 DashVel;
    public float HitFlash;
    public string PassiveId { get; set; } = "passive1";
    public string GadgetId { get; set; } = "gadget1";
    public string AbilityId { get; set; } = "ability1";   // какая способность активна на E
    public float StunTimer;              // оглушение (Брукс)
    public float BurnTimer;              // поджог (Брукс)
    public float BurnTickTimer;          // таймер тика поджога
    public float BerserkTimer;           // берсерк (Брукс)
    public float BerserkSpeedMul = 1f;   // множитель скорости атаки от берсерка
    public float BerserkDamageMul = 1f;  // множитель урона от берсерка
    public bool IsAirborne;              // в воздухе (прыжок Брукса)
    public float JumpTimer;              // время прыжка
    public Vec2 JumpTarget;              // точка приземления
    public int ComboCount;               // серия ударов Брукса
    public float ComboTimer;             // время на продолжение серии
    public Fighter? BurnSource;   // кто поджёг (для онлайн-урона)
    public bool InArena;          // стоит в собственной арене
    public Vec2 AimPos;           // куда целится (для прыжка)
    public float MarkTimer;       // метка Рейко (+Infinity = до смерти)
    public int ShotCounter;       // счётчик выстрелов Рейко
    public bool CapCharging;      // Конденсатор включён
    public bool CapPressed;       // ПКМ уже нажималась в этом режиме
    public float CapTime;         // время с нажатия F
    public bool DeathHandled;     // смерть уже засчитана
    public float DeadTime;        // сколько секунд мёртв
    public float NoHitTimer;      // сколько секунд не получал урон и не атаковал
    public float RegenTime;       // сколько секунд идёт отхил (разгон)
    public float CapAge;            // время с нажатия F (таймаут Конденсатора)
    public Vec2 KnockVel;           // отброс (стены арены Брукса)
    public float KnockTimer;
    public float HurtPredictUntil;  // до этого времени HP не прыгает вверх, пока сервер догоняет
    public float PrevHp;
    public string Id { get; set; } = ""; // Заполним при создании
    public float UltCd;
    public bool WindingUp;          // идёт замах атаки
    public float WindupTimer;       // сколько осталось до удара
    public float WindupTotal;       // сколько всего длится замах (для отрисовки)

    public Fighter(FighterDef def, int team, IFighterController controller, Vec2 pos, string? name)
    {
        Def = def;
        Team = team;
        Controller = controller;
        Pos = pos;
        Hp = def.MaxHp;
        Name = name ?? def.DisplayName;
    }

    public float Radius => Def.Radius;
    public bool IsDead => Hp <= 0f;
    public bool IsInvisible => StealthTimer > 0f || InFog;
    public bool IsPhasing => PhaseTimer > 0f;
    public float SpeedMul => SpeedBoostTimer > 0f ? SpeedBoostMul : 1f;

    public void Heal(float amount) => Hp = MathF.Min(Def.MaxHp, Hp + amount);
    public void AddUltCharge(float amount) => UltCharge = MathF.Min(Def.UltChargeMax, UltCharge + amount);

    public void Dash(Vec2 dir, float distance, float time)
    {
        DashVel = dir.Normalized * (distance / time);
        DashTimer = time;
    }

    /// <summary>Невидимого бойца видят только союзники и враги в пределах 1 клетки.</summary>
    public bool IsVisibleTo(Fighter observer)
    {
        if (observer.Team == Team) return true;
        float d = Vec2.Distance(Pos, observer.Pos) - Radius - observer.Radius;
        if (IsInvisible && d > BattleWorld.Cell) return false;                       // невидимость: 1 клетка
        if (InBush && RevealTimer <= 0f && d > BattleWorld.Cell * 2f) return false;  // куст: 2 клетки
        return true;
    }
}