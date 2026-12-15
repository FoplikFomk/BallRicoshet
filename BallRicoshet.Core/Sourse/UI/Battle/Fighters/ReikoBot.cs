using System;

namespace BallRicoshet.UI.Battle;

/// <summary>Бот Рейко: стрелок. Держит дистанцию, метит цель, использует выбранную способность и Конденсатор.</summary>
public sealed class ReikoBot : BotController
{
    private const float Reaction = 0.25f;
    private const float ShotSpeed = 1500f;
    private float _aimError, _decisionTimer, _chargeLeft;

    public override FighterInput Think(BattleWorld w, Fighter me, float dt)
    {
        var input = new FighterInput { Aim = me.Pos + me.Facing * 100f };
        var enemy = w.FindEnemy(me);
        if (enemy == null) return input;

        bool sees = Perceive(me, enemy, dt);
        var known = LastKnown;
        float dist = Vec2.Distance(me.Pos, enemy.Pos);
        float distKnown = Vec2.Distance(me.Pos, known);
        bool los = sees && w.HasLineOfSight(me.Pos, enemy.Pos, 8f);
        float range = me.Def.AttackRange;

        input.Aim = sees ? enemy.Pos : known;

        // ---------- Конденсатор: держим ПКМ, потом отпускаем ----------
        if (me.CapCharging)
        {
            if (_chargeLeft > 0f) { _chargeLeft -= dt; input.Charge = true; }
            if (sees) input.Aim = LeadAim(me, enemy, ShotSpeed, 0f);
        }
        else _chargeLeft = 0f;

        // ---------- Способности (раз в 0.15 сек) ----------
        _decisionTimer -= dt;
        if (_decisionTimer <= 0 && Memory > 0 && !me.CapCharging)
        {
            _decisionTimer = 0.15f;

            if (me.UltCharge >= me.Def.UltChargeMax - 0.01f && sees && enemy.MarkTimer <= 0f)
                input.Ult = true;

            if (me.AbilityId == "ability1" && me.Ability1Cd <= 0 && los && dist < range + 100f && enemy.MarkTimer <= 0f)
                input.Ability1 = true;

            if (me.AbilityId == "ability2" && me.Ability2Cd <= 0 && !me.HomingNext && los &&
                dist < range && me.AttackCd < 0.4f && Rng.NextDouble() < 0.5)
                input.Ability2 = true;

            if (me.GadgetCd <= 0 && los && dist > 300f && dist < 700f)
            {
                input.Gadget = true;
                _chargeLeft = 1.2f + (float)Rng.NextDouble() * 2f;
            }
        }

        // ---------- Движение ----------
        Vec2 move;
        if (Memory <= 0) move = WanderDirection(w, me, dt);
        else if (!los) move = DirectionToward(w, me, known, dt);
        else move = Strafe(w, me, known, dt, 350f, 600f);
        input.Move = move;

        // ---------- Стрельба ----------
        if (me.AttackCd > 0) _aimError = ((float)Rng.NextDouble() * 2f - 1f) * 0.06f;

        bool canShoot = los && dist <= range * 0.95f && SeenTime >= Reaction && !me.CapCharging;
        if (canShoot)
        {
            input.Attack = true;
            input.Aim = LeadAim(me, enemy, ShotSpeed, _aimError);
        }
        return input;
    }
}