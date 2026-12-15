using System;

namespace BallRicoshet.UI.Battle;

/// <summary>ИИ NPC: стоит у точки, замечает ближайшего игрока, бежит, замахивается, бьёт, возвращается домой.</summary>
public sealed class NpcController : BotController
{
    private bool _returning;
    private float _wind;

    public override FighterInput Think(BattleWorld w, Fighter me, float dt)
    {
        var def = (NpcDef)me.Def;
        var input = new FighterInput { Aim = me.Pos + me.Facing * 100f };

        float homeDist = Vec2.Distance(me.Pos, me.Home);
        if (homeDist > def.LeashRange) _returning = true;
        else if (homeDist < 60f) _returning = false;

        // если NPC побили издалека — радиус внимания шире
        float aggro = me.Hp < def.MaxHp && me.NoHitTimer < 3f ? def.AggroRange * 2.2f : def.AggroRange;

        Fighter? target = null;
        if (!_returning)
        {
            float best = aggro;
            foreach (var f in w.Fighters)
            {
                if (f.IsNpc || f.IsDead || f.IsAirborne || !f.IsVisibleTo(me)) continue;
                float d = Vec2.Distance(f.Pos, me.Pos);
                if (d < best) { best = d; target = f; }
            }
        }

        if (target == null)
        {
            _wind = 0f; me.NpcWindup = 0f;
            if (homeDist > 40f) input.Move = DirectionToward(w, me, me.Home, dt);
            else if (me.NoHitTimer >= 5f && me.Hp < def.MaxHp) w.HealFighter(me, def.MaxHp * 0.2f * dt);
            return input;
        }

        input.Aim = target.Pos;
        float dist = Vec2.Distance(me.Pos, target.Pos);
        float reach = def.AttackRange + target.Radius - 8f;

        if (_wind > 0f)
        {
            _wind -= dt;
            me.NpcWindup = Math.Clamp(1f - _wind / def.Windup, 0f, 1f);
            if (dist > reach + 40f) { _wind = 0f; me.NpcWindup = 0f; }      // увернулся
            else if (_wind <= 0f) { input.Attack = true; me.NpcWindup = 0f; }
            return input;
        }

        if (dist <= reach)
        {
            if (me.AttackCd <= 0f) _wind = def.Windup;
            return input;
        }

        input.Move = DirectionToward(w, me, target.Pos, dt);
        return input;
    }
}