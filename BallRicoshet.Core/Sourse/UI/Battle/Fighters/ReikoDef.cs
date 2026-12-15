using System;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BallRicoshet.Audio;
using System.Collections.Generic;

namespace BallRicoshet.UI.Battle;

public sealed class ReikoDef : FighterDef
{
    private const float Range = 1000f;
    private const float ProjSpeed = 1400f;
    private const float Damage = 1700f;
    private const float StrongDamage = 2400f;
    private const float StunTime = 0.5f;
    private const int HitsForStrong = 3;          // после 2 попаданий следующий выстрел усиленный
    private const float UltDamage = 1400f;
    private const float UltRange = 850f;
    private const float UltSpeed = 2200f;
    private const float QuickMarkTime = 5f;
    private const float HomingExtraRange = 300f;
    private const float HomingTurn = 5f;

    // Цепной отскок (основа атаки)
    private const float ChainDamageMul = 0.75f;      // -25% за каждый отскок
    private const float ChainSpeedMul = 0.55f;       // после попадания сфера медленнее
    private const float ChainRange = Range * 0.5f;   // радиус поиска следующей цели
    private const int ChainMax = 2;
    private const float ChainUltGain = 0.5f;         // заряд ульты за попадание отскоком

    // Конденсатор
    private const float CapMax = 3f;            // секунд зарядки до максимума
    private const float CapTimeout = 6f;          // если ПКМ не нажали
    private const float CapDmgBonus = 1.4f;       // +140% урона при полном заряде

    private static readonly Color ShotColor = Color.FromRgb(90, 210, 255);
    private static readonly Color StrongColor = Color.FromRgb(255, 240, 90);
    private static readonly Color CapColor = Color.FromRgb(200, 245, 255);
    private const float ShotRad = 13f, StrongRad = 16f, CapRadBonus = 8f, UltRad = 16f;

    public ReikoDef()
    {
        var uri = new Uri("avares://BallRicoshet/assets/fighters/reiko_top.png");
        if (AssetLoader.Exists(uri)) Sprite = new Bitmap(AssetLoader.Open(uri));
    }

    public override string Id => "reiko";
    public override string DisplayName => "Reiko";
    public override string Title => "Shooter";
    public override float MaxHp => 7500f;
    public override float Speed => 225f;
    public override float AttackRange => 700f;
    public override float UltChargeMax => 6f;
    public override float UltCooldown => 10f;
    public override Color BodyColor => Color.FromRgb(255, 215, 60);
    public override float HpRegen => 20f;

    public override SkillInfo Attack => new("Shock Therapy", 0.8f, "Ricochet shot. After a hit the orb jumps to the nearest enemy (2 jumps, -25% damage each).");
    public override SkillInfo Ability1 => new("Quick Mark", 15f, "Marks nearest visible enemy for 5 sec (+15% damage).");
    public override SkillInfo Ability2 => new("No Escape", 10f, "Next shot homes in, +6 cells range.");
    public override SkillInfo Gadget => new("Capacitor", 18f, "F, hold RMB to charge (slow), release: stronger shot.");
    public override SkillInfo Ult => new("Target", 0f, "Aimed bolt: 1300 dmg + mark until death.");

    public override void DoAttack(BattleWorld w, Fighter self, float angle) => Fire(w, self, angle, 0f);

    private void Fire(BattleWorld w, Fighter self, float angle, float charge)
    {
        bool strong = charge <= 0f && self.PassiveId == "passive2" && self.ShotCounter >= HitsForStrong;

        bool homing = self.HomingNext;
        self.HomingNext = false;
        Fighter? target = null;
        if (homing)
        {
            var e = w.FindEnemy(self);
            if (e != null && e.IsVisibleTo(self)) target = e;
        }

        float dmg = (strong ? StrongDamage : Damage) * (1f + CapDmgBonus * charge);
        float speed = ProjSpeed * (1f + 0.5f * charge);
        float range = (Range + (target != null ? HomingExtraRange : 0f)) * (1f + 0.5f * charge);
        float rad = (strong ? StrongRad : ShotRad) + CapRadBonus * charge;
        bool pierce = charge >= 0.9f;
        var color = strong ? StrongColor : charge > 0f ? CapColor : ShotColor;

        var p = w.SpawnProjectile(self, angle, speed, dmg, range, rad, color, pierce);
        p.Bounce = true;
        p.Sprite = strong ? "fx/reiko_proj_strong.png" : "fx/reiko_proj.png";
        p.BounceDmgMul = self.PassiveId == "passive1" ? 1.1f : 1f;
        p.BounceGain = 0.15f * charge;      // +15% за рикошет при полном заряде
        p.BounceGainMax = 4;
        if (strong) p.StunOnHit = StunTime;
        if (target != null)
        {
            p.Homing = true;
            p.HomingTarget = target;
            p.TurnRate = HomingTurn;
        }
    }

    // Ульта: снаряд с прицелом, метка вешается только при попадании
    public override void DoUlt(BattleWorld w, Fighter self)
    {
        var p = w.SpawnProjectile(self, self.Facing.Angle, UltSpeed, UltDamage, UltRange, UltRad, StrongColor);
        p.MarkOnHit = float.PositiveInfinity;
        p.Sprite = "fx/reiko_ult.png";
        w.Burst(self.Pos, StrongColor, 12, 180f);
    }

    public override void DoAbility1(BattleWorld w, Fighter self)
    {
        var e = w.FindEnemy(self);
        if (e == null || !e.IsVisibleTo(self) || Vec2.Distance(e.Pos, self.Pos) > AttackRange + 100f
            || !w.HasLineOfSight(self.Pos, e.Pos))
        {
            self.Ability1Cd = 0f;   // цели нет: кулдаун не тратим
            return;
        }
        e.MarkTimer = MathF.Max(e.MarkTimer, QuickMarkTime);
        w.Burst(e.Pos, StrongColor, 10, 160f);
    }

    public override void DoAbility2(BattleWorld w, Fighter self)
    {
        self.HomingNext = true;
        w.Burst(self.Pos, ShotColor, 10, 140f);
    }

    // ---------- Конденсатор ----------
    public override void DoGadget(BattleWorld w, Fighter self)
    {
        self.CapCharging = true;
        self.CapTime = 0f;
        self.CapAge = 0f;
        self.CapPressed = false;
        w.Burst(self.Pos, CapColor, 8, 140f);
    }

    private static void CancelCharge(Fighter f)
    {
        f.CapCharging = false;
        f.CapTime = 0f;
        f.CapAge = 0f;
        f.CapPressed = false;
    }

    public override void OnInput(BattleWorld w, Fighter self, FighterInput input, float dt)
    {
        if (!self.CapCharging) return;
        if (self.StunTimer > 0) { CancelCharge(self); return; }

        self.CapAge += dt;
        if (input.Charge)
        {
            self.CapPressed = true;
            self.CapTime = MathF.Min(CapMax, self.CapTime + dt);   // заряд растёт, пока держишь ПКМ
            return;
        }

        if (self.CapPressed)   // ПКМ отпустили: выстрел
        {
            float charge = MathF.Max(0.1f, self.CapTime / CapMax);
            CancelCharge(self);
            self.AttackCd = Attack.Cooldown;
            self.NoHitTimer = 0f;
            Fire(w, self, self.Facing.Angle, charge);
            GameAudio.FighterSfx(self, "gadget_fire");
            w.Burst(self.Pos, CapColor, 6 + (int)(10 * charge), 200f);
        }
        else if (self.CapAge > CapTimeout) CancelCharge(self);
    }

    // ---------- Попадания: счётчик усиленного выстрела и Цепной заряд ----------
    public override void OnProjectileHit(BattleWorld w, Fighter self, Projectile p, Fighter victim)
    {
        if (p.MarkOnHit > 0f) return;   // ульта в счётчики и цепь не идёт

        if (p.ChainLevel == 0)
        {
            self.AddUltCharge(1);
            if (self.PassiveId == "passive2")             // пассивка: каждое 3-е попадание оглушает
            {
                if (p.StunOnHit > 0f) self.ShotCounter = 0;
                else self.ShotCounter++;
            }
        }
        else self.AddUltCharge(ChainUltGain);

        if (p.ChainLevel >= ChainMax) return;

        Fighter? next = null;
        float best = ChainRange;
        foreach (var f in w.Fighters)
        {
            if (f.Team == self.Team || f.IsDead || f.IsAirborne || p.AlreadyHit.Contains(f)) continue;
            float d = Vec2.Distance(f.Pos, victim.Pos);
            if (d > best || !w.HasLineOfSight(victim.Pos, f.Pos)) continue;   // стена рвёт отскок
            best = d; next = f;
        }
        if (next == null) return;

        // летит прямо в точку, где цель стояла в момент попадания (без наведения)
        var dir = (next.Pos - victim.Pos).Normalized;
        float reach = Vec2.Distance(next.Pos, victim.Pos);
        var c = w.SpawnProjectile(self, dir.Angle, ProjSpeed * ChainSpeedMul, p.Damage * ChainDamageMul,
            reach + 120f, MathF.Max(6f, p.Radius * 0.8f), p.Color);
        c.Pos = victim.Pos;
        c.ChainLevel = p.ChainLevel + 1;
        c.Sprite = p.Sprite;
        foreach (var h in p.AlreadyHit) c.AlreadyHit.Add(h);   // никого не бьёт дважды
        w.Burst(victim.Pos, p.Color, 6, 160f);
    }

    public override bool IsSlotActive(Fighter f, SkillSlot slot) => slot switch
    {
        SkillSlot.Attack => f.PassiveId == "passive2" && f.ShotCounter >= HitsForStrong,
        SkillSlot.Ability2 => f.HomingNext,
        SkillSlot.Gadget => f.CapCharging,
        _ => false,
    };

    public override bool DrawBody(DrawingContext ctx, Fighter f, double cx, double cy, double r)
    {
        IBrush body = f.HitFlash > 0 ? Brushes.White : new SolidColorBrush(BodyColor);
        ctx.DrawEllipse(body, new Pen(new SolidColorBrush(Color.FromRgb(90, 210, 255)), 3), new Point(cx, cy), r, r);
        double bx = cx + f.Facing.X * r * 1.4, by = cy + f.Facing.Y * r * 1.4;
        ctx.DrawLine(new Pen(Brushes.DimGray, 5), new Point(cx, cy), new Point(bx, by));
        return true;
    }
    public override IReadOnlyList<AimShape> GetAim(SkillSlot slot, Fighter f)
    {
        float off = f.Radius * 0.8f;
        bool strong = f.PassiveId == "passive2" && f.ShotCounter >= HitsForStrong;
        float rad = strong ? StrongRad : ShotRad;
        switch (slot)
        {
            case SkillSlot.Attack:
                return new[] { AimShape.BounceBeam(off + Range, rad * 2, ShotColor) };
            case SkillSlot.Ability2:
                return new[] { AimShape.BounceBeam(off + Range + HomingExtraRange, rad * 2, ShotColor) };
            case SkillSlot.Gadget:
                return new[] { AimShape.BounceBeam(off + Range * 1.5f, (ShotRad + CapRadBonus) * 2, CapColor) };
            case SkillSlot.Ult:
                return new[] { AimShape.Beam(off + UltRange + UltRad, UltRad * 2, StrongColor) };
        }
        return Array.Empty<AimShape>();
    }
    public override IFighterController CreateBot() => new ReikoBot();
}