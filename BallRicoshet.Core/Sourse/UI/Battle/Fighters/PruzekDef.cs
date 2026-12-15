using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;
using System.Collections.Generic;

namespace BallRicoshet.UI.Battle;

public sealed class PruzekDef : FighterDef
{
    public const float ProjectileSpeed = 1150f;
    private const float Range = 750f;
    private const float CenterDamage = 1500f;
    private const float SideDamage = 1000f;
    private const float SpreadRad = 0.24f;
    private const float HomingRange = Range + 150f;
    private static readonly Color HomingColor = Color.FromRgb(90, 255, 200);

    private const float UltDuration = 6f;
    private const float UltDashDistance = 160f;
    private const float RegenPerSec = 350f;
    public override float UltCooldown => 6f;

    private const float SpeedBoost = 1.35f;
    private const float SpeedBoostTime = 5f;
    private const float FogDuration = 4f;
    private const float FogWidthCells = 3.5f;

    private const float CenterRad = 11f;
    private const float SideRad = 9f;
    public override float HpRegen => 20f;

    private static readonly Color ProjColor = Color.FromRgb(179, 136, 255);
    private static readonly Color PierceColor = Color.FromRgb(255, 120, 220);

    public PruzekDef()
    {
        var uri = new Uri("avares://BallRicoshet/assets/fighters/pruzek_top.jpg");
        Sprite = new Bitmap(AssetLoader.Open(uri));
    }

    public override string Id => "pruzek";
    public override string DisplayName => "Pruzek";
    public override string Title => "Assassin";
    public override float MaxHp => 8000f;
    public override float Speed => 230f;
    public override float AttackRange => Range;
    public override Color BodyColor => Color.FromRgb(79, 195, 247);

    public override SkillInfo Attack => new("Smile", 1.0f, "3 projectiles: center 1500, sides 1000.");
    public override SkillInfo Ability1 => new("Speed Up", 13f, "+35% speed for 5 sec.");
    public override SkillInfo Ability2 => new("Homing", 15f, "Next attack: projectiles home in on the enemy.");
    public override SkillInfo Gadget => new("Fog / Pierce", 14f, "Selected gadget.");
    public override SkillInfo Ult => new("Invisibility", 0f, "6 sec invisibility and wall phasing.");


    public override void DoAttack(BattleWorld w, Fighter self, float angle)
    {
        var volley = new Volley { Size = 3 };
        bool pierce = self.PierceNext;
        bool homing = self.HomingNext;
        self.PierceNext = false;
        self.HomingNext = false;
        self.StealthTimer = 0f;

        Fighter? target = null;
        if (homing)
        {
            var e = w.FindEnemy(self);
            if (e != null && e.IsVisibleTo(self) && Vec2.Distance(e.Pos, self.Pos) <= HomingRange + e.Radius)
                target = e;
        }

        bool lock_ = target != null;
        var color = lock_ ? HomingColor : pierce ? PierceColor : ProjColor;
        float range = lock_ ? HomingRange : Range;

        void Shoot(float a, float dmg, float rad, string spr, bool smile)
        {
            var p = w.SpawnProjectile(self, a, ProjectileSpeed, dmg, range, rad, color, pierce, volley);
            p.Homing = lock_;
            p.HomingTarget = target;
            p.Sprite = spr;
            p.SpriteUpright = smile;   // улыбка не крутится, всегда «ртом» горизонтально
        }

        Shoot(angle, CenterDamage, CenterRad, "fx/pruzek_proj_center.png", true);
        Shoot(angle + SpreadRad, SideDamage, SideRad, "fx/pruzek_proj_side.png", false);
        Shoot(angle - SpreadRad, SideDamage, SideRad, "fx/pruzek_proj_side.png", false);
    }
    public override IReadOnlyList<AimShape> GetAim(SkillSlot slot, Fighter f)
    {
        switch (slot)
        {
            case SkillSlot.Attack:
                {
                    var c = f.PierceNext ? PierceColor : ProjColor;
                    float off = f.Radius * 0.8f;
                    return new[]
                    {
                        AimShape.Beam(off + Range + CenterRad, CenterRad * 2, c),
                        AimShape.Beam(off + Range + SideRad, SideRad * 2, c,  SpreadRad),
                        AimShape.Beam(off + Range + SideRad, SideRad * 2, c, -SpreadRad),
                    };
                }

            case SkillSlot.Ability2:
                return new[] { AimShape.CircleSelf(HomingRange, HomingColor) };

            case SkillSlot.Gadget when f.GadgetId == "gadget1":
                return new[] { AimShape.CircleSelf(BattleWorld.Cell * FogWidthCells / 2f, Color.FromRgb(180, 200, 255)) };

            case SkillSlot.Ult when f.PassiveId == "passive1":
                return new[] { AimShape.Beam(UltDashDistance, f.Radius * 2, Color.FromRgb(140, 120, 255)) };
        }

        return Array.Empty<AimShape>();
    }

    public override void DoUlt(BattleWorld w, Fighter self)
    {
        self.StealthTimer = UltDuration;
        self.PhaseTimer = UltDuration;

        // Пассивка 1: Рывок при ульте
        if (self.PassiveId == "passive1")
        {
            var dir = self.Vel.Length > 1f ? self.Vel.Normalized : self.Facing;
            self.Dash(dir, UltDashDistance, 0.15f);
        }

        w.Burst(self.Pos, Color.FromRgb(140, 120, 255), 18, 220f);
    }

    public override void DoAbility1(BattleWorld w, Fighter self)
    {
        self.SpeedBoostMul = SpeedBoost;
        self.SpeedBoostTimer = SpeedBoostTime;
        w.Burst(self.Pos, Color.FromRgb(80, 255, 140), 12, 160f);
    }

    public override void DoAbility2(BattleWorld w, Fighter self)
    {
        self.HomingNext = true;
        w.Burst(self.Pos, HomingColor, 10, 140f);
    }

    public override void DoGadget(BattleWorld w, Fighter self)
    {
        // Проверяем, какой гаджет выбран
        if (self.GadgetId == "gadget1") // Туман
        {
            w.Fogs.Add(new FogZone
            {
                Pos = self.Pos,
                Radius = BattleWorld.Cell * FogWidthCells / 2f,
                Life = FogDuration,
                Owner = self,
            });
        }
    }

    public override void OnUpdate(BattleWorld w, Fighter self, float dt)
    {
        // Пассивка 2: Лечение в невидимости
        if (self.PassiveId == "passive2" && self.IsInvisible && self.Hp < MaxHp)
        {
            w.HealFighter(self, RegenPerSec * dt);
            if (w.Rng.NextDouble() < dt * 6)
                w.Burst(self.Pos, Color.FromRgb(120, 255, 160), 1, 50f);
        }
    }

    public override void OnProjectileHit(BattleWorld w, Fighter self, Projectile p, Fighter victim)
    {
        self.AddUltCharge(1);
    }

    public override bool IsSlotActive(Fighter f, SkillSlot slot) => slot switch
    {
        SkillSlot.Ult => f.PhaseTimer > 0,
        SkillSlot.Ability1 => f.SpeedBoostTimer > 0,
        SkillSlot.Ability2 => f.HomingNext,
        SkillSlot.Gadget => f.InFog,
        _ => false,
    };

    private static readonly IBrush Body = new ImmutableSolidColorBrush(Color.FromRgb(79, 195, 247));
    private static readonly IBrush Hat = new ImmutableSolidColorBrush(Color.FromRgb(46, 26, 80));
    private static readonly IBrush HatBand = new ImmutableSolidColorBrush(Color.FromRgb(160, 90, 255));
    private static readonly IBrush White = new ImmutableSolidColorBrush(Colors.White);
    private static readonly IBrush Pupil = new ImmutableSolidColorBrush(Color.FromRgb(20, 20, 40));

    public override bool DrawBody(DrawingContext ctx, Fighter f, double cx, double cy, double r)
    {
        IBrush body = f.HitFlash > 0 ? White : Body;
        for (int i = -1; i <= 1; i++)
            ctx.DrawEllipse(body, null, new Point(cx + i * r * 0.62, cy + r * 0.8), r * 0.36, r * 0.36);
        ctx.DrawEllipse(body, null, new Point(cx, cy - 1), r, r);

        ctx.DrawRectangle(Hat, null, new Rect(cx - r * 0.55, cy - r * 1.6, r * 1.1, r * 0.95), 3, 3);
        ctx.DrawRectangle(HatBand, null, new Rect(cx - r * 0.55, cy - r * 0.95, r * 1.1, r * 0.22));
        ctx.DrawRectangle(Hat, null, new Rect(cx - r * 0.95, cy - r * 0.75, r * 1.9, r * 0.2), 3, 3);

        double ox = f.Facing.X * r * 0.12, oy = f.Facing.Y * r * 0.12;
        for (int s = -1; s <= 1; s += 2)
        {
            var c = new Point(cx + s * r * 0.38 + ox, cy + r * 0.05 + oy);
            ctx.DrawEllipse(White, null, c, r * 0.24, r * 0.28);
            ctx.DrawEllipse(Pupil, null, new Point(c.X + ox * 1.6, c.Y + oy * 1.6), r * 0.11, r * 0.13);
        }
        return true;
    }

    public override IFighterController CreateBot() => new PruzekBot();
}