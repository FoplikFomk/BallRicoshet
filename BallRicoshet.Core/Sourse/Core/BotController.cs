using System;
using System.Collections.Generic;

namespace BallRicoshet.UI.Battle;

/// <summary>Базовый бот: восприятие, навигация по карте, стрейф, упреждение. Тактика — в наследниках.</summary>
public abstract class BotController : IFighterController
{
    protected readonly Random Rng = new();

    protected Vec2 LastKnown;      // где в последний раз видели врага
    protected float Memory;        // сколько ещё секунд бот "помнит" врага
    protected float SeenTime;      // сколько секунд подряд враг виден (реакция)
    protected float StrafeDir = 1f;
    protected float StrafeTimer;

    private List<Vec2> _path = new();
    private float _pathTimer;
    private Vec2 _wander;
    private bool _hasWander;

    public abstract FighterInput Think(BattleWorld w, Fighter me, float dt);

    /// <summary>Обновляет память о враге. Возвращает true, если враг сейчас виден.</summary>
    protected bool Perceive(Fighter me, Fighter enemy, float dt)
    {
        if (enemy.IsVisibleTo(me))
        {
            LastKnown = enemy.Pos;
            Memory = 2.5f;
            SeenTime += dt;
            return true;
        }
        Memory = MathF.Max(0, Memory - dt);
        SeenTime = 0;
        return false;
    }

    /// <summary>Направление к цели: напрямую, если путь свободен, иначе по клеточному пути в обход стен.</summary>
    protected Vec2 DirectionToward(BattleWorld w, Fighter me, Vec2 goal, float dt)
    {
        float hw = me.Radius * 0.9f;
        if (w.HasClearPath(me.Pos, goal, hw))
        {
            _path.Clear();
            return (goal - me.Pos).Normalized;
        }

        _pathTimer -= dt;
        if (_pathTimer <= 0 || _path.Count == 0)
        {
            _path = w.FindPath(me.Pos, goal);
            _pathTimer = 0.3f;
        }

        for (int i = _path.Count - 1; i >= 0; i--)
            if (w.HasClearPath(me.Pos, _path[i], hw))
                return (_path[i] - me.Pos).Normalized;

        return _path.Count > 0 ? (_path[0] - me.Pos).Normalized : Vec2.Zero;
    }

    /// <summary>Поиск врага: бродим по случайным точкам карты.</summary>
    protected Vec2 WanderDirection(BattleWorld w, Fighter me, float dt)
    {
        if (!_hasWander || Vec2.Distance(me.Pos, _wander) < 50f)
        {
            for (int tries = 0; tries < 30; tries++)
            {
                int cx = Rng.Next(1, BattleWorld.Cols - 1);
                int cy = Rng.Next(1, BattleWorld.Rows - 1);
                if (w.IsSolidCell(cx, cy)) continue;
                _wander = new Vec2((cx + 0.5f) * BattleWorld.Cell, (cy + 0.5f) * BattleWorld.Cell);
                _hasWander = true;
                break;
            }
        }
        return DirectionToward(w, me, _wander, dt);
    }

    /// <summary>Убегать от точки, обходя стены.</summary>
    protected Vec2 Flee(BattleWorld w, Fighter me, Vec2 from)
    {
        var away = (me.Pos - from).Normalized;
        if (me.IsPhasing || w.HasClearPath(me.Pos, me.Pos + away * 90f, me.Radius)) return away;

        var side = new Vec2(-away.Y, away.X) * StrafeDir;
        if (w.HasClearPath(me.Pos, me.Pos + side * 90f, me.Radius)) return (away * 0.3f + side).Normalized;

        StrafeDir = -StrafeDir;
        return -side;
    }

    /// <summary>Держим дистанцию и бегаем боком вокруг цели.</summary>
    protected Vec2 Strafe(BattleWorld w, Fighter me, Vec2 around, float dt, float nearDist, float farDist)
    {
        StrafeTimer -= dt;
        if (StrafeTimer <= 0)
        {
            StrafeDir = Rng.Next(2) == 0 ? 1f : -1f;
            StrafeTimer = 0.7f + (float)Rng.NextDouble();
        }

        float dist = Vec2.Distance(me.Pos, around);
        var to = (around - me.Pos).Normalized;
        var perp = new Vec2(-to.Y, to.X) * StrafeDir;
        if (!me.IsPhasing && !w.HasClearPath(me.Pos, me.Pos + perp * 80f, me.Radius))
        {
            StrafeDir = -StrafeDir;
            perp = -perp;
        }

        float radial = dist > farDist ? 1f : dist < nearDist ? -1f : 0f;
        return (to * radial + perp * 0.9f).Normalized;
    }

    /// <summary>Точка прицеливания с упреждением и небольшой ошибкой.</summary>
    protected static Vec2 LeadAim(Fighter me, Fighter enemy, float projectileSpeed, float errorRad)
    {
        float dist = Vec2.Distance(me.Pos, enemy.Pos);
        var predicted = enemy.Pos + enemy.Vel * (dist / projectileSpeed) * 0.8f;
        float ang = (predicted - me.Pos).Angle + errorRad;
        return me.Pos + Vec2.FromAngle(ang) * MathF.Max(dist, 50f);
    }
}