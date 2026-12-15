using System;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// Бот Прузека. Использует всю механику:
/// ульту (бегство при низком HP / обход стены), туман + лечение, ускорение (сближение/побег),
/// «Насквозь» перед выстрелом. В невидимости при низком HP лечится и не стреляет.
/// </summary>
public sealed class PruzekBot : BotController
{
	private const float Reaction = 0.25f;      // задержка реакции после появления цели
	private float _aimError;
	private float _decisionTimer;

	public override FighterInput Think(BattleWorld w, Fighter me, float dt)
	{
		var input = new FighterInput { Aim = me.Pos + me.Facing * 100f };
		var enemy = w.FindEnemy(me);
		if (enemy == null) return input;

		bool sees = Perceive(me, enemy, dt);
		var known = LastKnown;
		float hp = me.Hp / me.Def.MaxHp;
		float distKnown = Vec2.Distance(me.Pos, known);
		float dist = Vec2.Distance(me.Pos, enemy.Pos);
		bool los = sees && w.HasLineOfSight(me.Pos, enemy.Pos, 8f);
		bool stealth = me.IsInvisible;
		bool healing = stealth && hp < 0.8f;   // прячемся и лечимся

		input.Aim = sees ? enemy.Pos : known;

		// ---------- Решения о способностях (раз в 0.15 сек) ----------
		_decisionTimer -= dt;
		if (_decisionTimer <= 0 && Memory > 0)
		{
			_decisionTimer = 0.15f;

			if (me.UltCharge >= me.Def.UltChargeMax - 0.01f)
			{
				bool escape = hp < 0.45f && distKnown < 600f;
				bool flank = sees && !los && distKnown > 200f && distKnown < 650f;   // враг за стеной
				if (escape || flank) input.Ult = true;
			}

			if (me.GadgetCd <= 0 && !stealth && hp < 0.55f && los && distKnown < 600f)
				input.Gadget = true;

            if (me.AbilityId == "ability1" && me.Ability1Cd <= 0 && me.SpeedBoostTimer <= 0 &&
    (distKnown > 650f || (hp < 0.4f && distKnown < 450f)))
				input.Ability1 = true;

            if (me.AbilityId == "ability2" && me.Ability2Cd <= 0 && !me.HomingNext && los && distKnown < 700f &&
    me.AttackCd < 0.4f && Rng.NextDouble() < 0.5)
				input.Ability2 = true;
		}

		// ---------- Движение ----------
		Vec2 move;
		bool ghostRush = me.IsPhasing && !healing && !(los && distKnown < 420f);

		if (Memory <= 0)
		{
			move = WanderDirection(w, me, dt);                     // потеряли врага — ищем
		}
		else if (healing)
		{
			move = me.InFog && !me.IsPhasing && distKnown > 130f
				? Vec2.Zero                                        // стоим в тумане и лечимся
				: Flee(w, me, known);
		}
		else if (ghostRush)
		{
			move = (known - me.Pos).Normalized;                    // идём сквозь стены на врага
		}
		else if (!los)
		{
			move = DirectionToward(w, me, known, dt);              // обходим стены
		}
		else
		{
			move = Strafe(w, me, known, dt, 320f, 560f);           // бой: дистанция + стрейф
		}
		input.Move = move;

		// ---------- Стрельба ----------
		if (me.AttackCd > 0) _aimError = ((float)Rng.NextDouble() * 2f - 1f) * 0.07f;

		bool canShoot = los && dist <= me.Def.AttackRange * 0.95f && SeenTime >= Reaction && !healing;
		if (canShoot)
		{
			input.Attack = true;
			input.Aim = LeadAim(me, enemy, PruzekDef.ProjectileSpeed, _aimError);
		}

		return input;
	}
}