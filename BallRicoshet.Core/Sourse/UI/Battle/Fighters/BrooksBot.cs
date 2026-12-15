using System;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// Бот Брукса: танк-ближник. Сближается, жмёт серию ударов, берсерк при контакте,
/// ульта когда враг рядом, хил на низком HP, прыжок для сокращения дистанции.
/// </summary>
public sealed class BrooksBot : BotController
{
    private const float Reaction = 0.55f;      // было 0.2: бот медленнее начинает бить
    private float _decisionTimer;
    private float _attackTime, _rest;

    public override FighterInput Think(BattleWorld w, Fighter me, float dt)
    {
        var input = new FighterInput { Aim = me.Pos + me.Facing * 100f };
        var enemy = w.FindEnemy(me);
        if (enemy == null) return input;

        bool sees = Perceive(me, enemy, dt);
        var known = LastKnown;
        float hp = me.Hp / me.Def.MaxHp;
        float dist = Vec2.Distance(me.Pos, enemy.Pos);
        float distKnown = Vec2.Distance(me.Pos, known);
        bool los = sees && w.HasLineOfSight(me.Pos, enemy.Pos, 8f);
        float reach = me.Def.AttackRange + enemy.Radius - 8f;      // фактическая дальность удара
        bool has1 = me.AbilityId == "ability1";
        bool healReady = (has1 && me.Ability1Cd <= 0) || (me.GadgetId == "gadget2" && me.GadgetCd <= 0);
        bool desperate = hp < 0.25f && !healReady;

        // прицел с небольшим упреждением
        input.Aim = sees ? enemy.Pos + enemy.Vel * 0.08f : known;

        // ---------- Способности (раз в 0.15 сек) ----------
        _decisionTimer -= dt;
        if (_decisionTimer <= 0 && Memory > 0)
        {
            _decisionTimer = 0.35f;

            // хил: не тратим впустую, когда потеряно меньше 3000 HP
            if (has1 && me.Ability1Cd <= 0 && hp < 0.55f) input.Ability1 = true;
            if (me.GadgetId == "gadget2" && me.GadgetCd <= 0 && hp < 0.45f) input.Gadget = true;

            // прыжок: сократить дистанцию (до 250 пикс.)
            if (me.GadgetId == "gadget1" && me.GadgetCd <= 0 && los && !desperate &&
                dist > 170f && dist < 320f)
                input.Gadget = true;

            // берсерк: в контакте и когда есть что бить
            if (!has1 && me.Ability2Cd <= 0 && me.BerserkTimer <= 0 && los && dist < reach + 40f && hp > 0.2f)
                input.Ability2 = true;

            // ульта: враг в радиусе арены (300), лучше вплотную
            if (me.UltCharge >= me.Def.UltChargeMax - 0.01f && sees && dist < 150f)
                input.Ult = true;
        }

        // ---------- Движение ----------
        Vec2 move;
        if (Memory <= 0)
            move = WanderDirection(w, me, dt);
        else if (desperate)
            move = Flee(w, me, known);                       // хил в КД и мало HP — отступаем
        else if (!los)
            move = DirectionToward(w, me, known, dt);        // обходим стены
        else if (dist > reach * 0.8f)
            move = (known - me.Pos).Normalized;              // давим в упор
        else
        {
            // в контакте: лёгкий боковой шаг, чтобы цель не уходила из удара
            var diff = enemy.Pos - me.Pos;
            float a = MathF.Atan2(diff.Y, diff.X) + MathF.PI / 2f;
            move = Vec2.FromAngle(a) * 0.35f + diff.Normalized * 0.65f;
        }
        input.Move = move;

        // ---------- Атака ----------
        // удар только когда цель реально в зоне; серия сбрасывается промахом, поэтому не машем впустую
        if (_rest > 0) _rest -= dt;
        if (_rest <= 0 && los && dist <= reach && SeenTime >= Reaction)
        {
            input.Attack = true;
            _attackTime += dt;
            if (_attackTime > 1.4f) { _attackTime = 0; _rest = 0.9f; }   // пауза после серии
        }

        return input;
    }
}