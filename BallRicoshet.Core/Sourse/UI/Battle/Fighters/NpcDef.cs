using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace BallRicoshet.UI.Battle;

public sealed class NpcDef : FighterDef
{
    public static readonly NpcDef SmallDef = new(false);
    public static readonly NpcDef BigDef = new(true);

    private readonly bool _big;
    private NpcDef(bool big) { _big = big; }

    public override string Id => _big ? "npc_big" : "npc_small";
    public override string DisplayName => _big ? "√олем" : " рип";
    public override string Title => "NPC";
    public override float MaxHp => _big ? 12000f : 3000f;
    public override float Speed => _big ? 130f : 190f;
    public override float Radius => _big ? 36f : 20f;
    public override float AttackRange => _big ? 100f : 62f;
    public override Color BodyColor => _big ? Color.FromRgb(170, 80, 200) : Color.FromRgb(230, 150, 60);

    public float Damage => _big ? 1800f : 700f;
    public float Cooldown => _big ? 2.0f : 1.1f;
    public float Windup => _big ? 0.5f : 0.25f;          // замах перед ударом (видно красный круг)
    public float AggroRange => _big ? 380f : 420f;
    public float LeashRange => _big ? 650f : 700f;       // дальше от точки спавна не уходит
    public float RespawnSeconds => _big ? 60f : 25f;

    public override SkillInfo Attack => new("”дар", Cooldown, "");
    public override SkillInfo Ability1 => new("", 0f, "");
    public override SkillInfo Ability2 => new("", 0f, "");
    public override SkillInfo Gadget => new("", 0f, "");
    public override SkillInfo Ult => new("", 0f, "");

    public override float AttackWindup => 0f;           // у NPC свой замах в NpcController
    public override float HpRegen => _big ? 40f : 20f;  // HP в сек, но лечит пачкой раз в 4 сек
    public override float RegenDelay => 5f;             // 5 сек без бо€
    public override float RegenTickSeconds => 4f;       // редко: малый +80, голем +160

    public override void DoAttack(BattleWorld w, Fighter self, float angle)
    {
        w.DealMeleeDamage(self, angle, AttackRange, Damage);
        w.Burst(self.Pos + Vec2.FromAngle(angle) * (AttackRange / 2), BodyColor, 6, 130f);
    }
    public override void DoUlt(BattleWorld w, Fighter self) { }
    public override void DoAbility1(BattleWorld w, Fighter self) { }
    public override void DoAbility2(BattleWorld w, Fighter self) { }
    public override void DoGadget(BattleWorld w, Fighter self) { }

    public override bool DrawBody(DrawingContext ctx, Fighter f, double cx, double cy, double r)
    {
        if (f.NpcWindup > 0f)   // телеграф удара
        {
            double ar = AttackRange / 2 + 8;
            var c = new Point(cx + f.Facing.X * AttackRange / 2, cy + f.Facing.Y * AttackRange / 2);
            ctx.DrawEllipse(new ImmutableSolidColorBrush(Color.FromArgb((byte)(40 + 110 * f.NpcWindup), 255, 60, 40)),
                null, c, ar, ar);
        }

        IBrush body = f.HitFlash > 0 ? Brushes.White : new ImmutableSolidColorBrush(BodyColor);
        ctx.DrawEllipse(body, new Pen(Brushes.Black, 2), new Point(cx, cy), r, r);

        if (_big)
            for (int s = -1; s <= 1; s += 2)
                ctx.DrawLine(new Pen(Brushes.Gray, 4), new Point(cx + s * r * 0.6, cy - r * 0.7), new Point(cx + s * r * 0.85, cy - r * 1.2));

        double ox = f.Facing.X * r * 0.15, oy = f.Facing.Y * r * 0.15;
        for (int s = -1; s <= 1; s += 2)
        {
            var e = new Point(cx + s * r * 0.36 + ox, cy - r * 0.1 + oy);
            ctx.DrawEllipse(Brushes.White, null, e, r * 0.22, r * 0.22);
            ctx.DrawEllipse(Brushes.Black, null, new Point(e.X + ox * 0.8, e.Y + oy * 0.8), r * 0.1, r * 0.1);
        }
        return true;
    }

    public override IFighterController CreateBot() => new NpcController();
}