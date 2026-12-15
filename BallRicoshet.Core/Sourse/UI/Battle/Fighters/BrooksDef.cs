using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using System;
using System.Collections.Generic;

namespace BallRicoshet.UI.Battle;

public sealed class BrooksDef : FighterDef
{
    public BrooksDef()
    {
        var uri = new Uri("avares://BallRicoshet/assets/fighters/brooks_top.png");
        Sprite = new Bitmap(AssetLoader.Open(uri));
    }
    public override string Id => "brooks";
    public override string DisplayName => "Brooks";
    public override string Title => "Gladiator";
    public override float MaxHp => 10500f;
    public override float Speed => 180f;
    public override float AttackRange => 90f;
    public override float UltChargeMax => 5f; // Ульта за 5 попаданий!
    public override float UltCooldown => 7f;
    public override Color BodyColor => Color.FromRgb(180, 60, 60);
    public const float BurnDps = 550f;
    private const float JumpMaxDist = 250f;   // 5 клеток
    private const float JumpTime = 0.8f;
    private const float JumpDamage = 800f;
    private const float JumpSplash = 100f;
    public override float HpRegen => 20f;
    public override AttackShape AttackType => AttackShape.Melee;
    public override float AttackWindup => 0.5f;

    public override SkillInfo Attack => new("Mace Strike", 0.6f, "Splash melee attack. 1800 damage.");
    public override SkillInfo Ability1 => new("LIVE!", 15f, "Instantly restores 3000 HP.");
    public override SkillInfo Ability2 => new("Berserk", 14f, "For 6 sec: +20% damage, +30% attack speed.");
    public override SkillInfo Gadget => new("Gladiator Jump", 13f, "Jump up to 5 cells, 800 damage on landing. Can jump over walls.");
    public override SkillInfo Ult => new("Battle Arena", 0f, "Stomp 1000 dmg, arena with walls for 10 sec.");

    public override void DoAttack(BattleWorld w, Fighter self, float angle)
    {
        float damage = 1800f;
        int step = 1;

        if (self.PassiveId == "passive2")
        {
            step = self.ComboTimer > 0 ? self.ComboCount + 1 : 1;
            if (step > 4) step = 1;
            damage *= step switch { 2 => 1.1f, 3 => 1.2f, 4 => 1.2f, _ => 1f };
        }
        if (self.BerserkTimer > 0) damage *= 1.2f;

        var hit = w.DealMeleeDamage(self, angle, AttackRange, damage);

        if (self.PassiveId == "passive2")
        {
            if (hit.Count == 0) { self.ComboCount = 0; self.ComboTimer = 0; }   // промах сбрасывает серию
            else if (step == 4)
            {
                foreach (var v in hit) if (!w.IsGhost(v)) v.StunTimer = StatusEffects.StunMax;
                self.ComboCount = 0; self.ComboTimer = 0;
            }
            else { self.ComboCount = step; self.ComboTimer = 1f; }
        }
        w.AddSlash(self.Pos + Vec2.FromAngle(angle) * (AttackRange / 2), angle,
           AttackRange + 2f * TargetRadius, "fx/brooks_attack.png", 0.25f);
        w.Burst(self.Pos + Vec2.FromAngle(angle) * (AttackRange / 2), Color.FromRgb(255, 200, 50), 8, 150f);
    }

    public override void DoUlt(BattleWorld w, Fighter self)
    {
        w.DealSplashDamage(self, self.Pos, 300f, 1000f);
        w.Fogs.Add(new FogZone { Pos = self.Pos, Radius = 300f, Life = 10f, Owner = self, IsArena = true });
        w.Burst(self.Pos, Color.FromRgb(200, 50, 50), 30, 300f);
    }

    public override void DoAbility1(BattleWorld w, Fighter self)
    {
        w.HealFighter(self, 3000f);
        w.AddText(self.Pos, "+3000 HP", Colors.Green);
        self.Hp += 0; // Для мгновенного отображения в HUD
    }

    public override void DoAbility2(BattleWorld w, Fighter self)
    {
        self.BerserkTimer = 6f;
        w.AddText(self.Pos, "BERSERK!", Colors.Orange);
    }

    public override void DoGadget(BattleWorld w, Fighter self)
    {
        var to = self.AimPos - self.Pos;
        bool hasAim = to.Length > 1f;
        var dir = hasAim ? to.Normalized : self.Facing;
        float dist = hasAim ? MathF.Min(to.Length, JumpMaxDist) : JumpMaxDist;
        dist = MathF.Max(dist, 40f);

        self.IsAirborne = true;
        self.Dash(dir, dist, JumpTime);
        w.Burst(self.Pos, Colors.White, 10, 160f);
    }
    public override void OnUpdate(BattleWorld w, Fighter self, float dt)
    {
        // приземление после прыжка
        if (self.IsAirborne && self.DashTimer <= 0f)
        {
            self.IsAirborne = false;
            w.Unstick(self);
            w.DealSplashDamage(self, self.Pos, JumpSplash, JumpDamage);
            w.Burst(self.Pos, Colors.White, 20, 240f);
        }

        // пассивка 1: стены арены поджигают
        if (self.PassiveId != "passive1") return;
        foreach (var z in w.Fogs)
        {
            if (z.Owner != self || !z.IsArena || !z.Rose) continue;
            foreach (var f in w.Fighters)
            {
                if (f.Team == self.Team || f.IsDead) continue;
                float d = Vec2.Distance(f.Pos, z.Pos);
                if (MathF.Abs(d - z.Radius) <= f.Radius + 22f)
                {
                    f.BurnTimer = StatusEffects.BurnMax;
                    f.BurnSource = self;
                }
            }
        }
    }

    public override bool DrawBody(DrawingContext ctx, Fighter f, double cx, double cy, double r)
    {
        IBrush bodyBrush = f.HitFlash > 0 ? Brushes.White : new ImmutableSolidColorBrush(BodyColor);
        ctx.DrawEllipse(bodyBrush, null, new Point(cx, cy), r, r);
        double bx = cx + f.Facing.X * r * 1.5;
        double by = cy + f.Facing.Y * r * 1.5;
        ctx.DrawLine(new Pen(Brushes.Gray, 4), new Point(cx, cy), new Point(bx, by));
        ctx.DrawEllipse(Brushes.DarkGray, null, new Point(bx, by), r * 0.4, r * 0.4);
        return true;
    }
    public override bool IsSlotActive(Fighter f, SkillSlot slot) => slot switch
    {
        SkillSlot.Ult => f.InArena,
        SkillSlot.Ability2 => f.BerserkTimer > 0,
        SkillSlot.Gadget => f.IsAirborne,
        _ => false,
    };

    public override IReadOnlyList<AimShape> GetAim(SkillSlot slot, Fighter f)
    {
        switch (slot)
        {
            case SkillSlot.Attack:
                return new[] { AimShape.CircleForward(AttackRange / 2, AttackRange / 2, Color.FromRgb(255, 200, 50)) };
            case SkillSlot.Gadget:
                return new[] { AimShape.CircleAtCursor(JumpMaxDist, JumpSplash, Colors.White) };
            case SkillSlot.Ult:
                return new[] { AimShape.CircleSelf(300f, Color.FromRgb(200, 50, 50)) };
        }
        return Array.Empty<AimShape>();
    }

    public override IFighterController CreateBot() => new BrooksBot();
}