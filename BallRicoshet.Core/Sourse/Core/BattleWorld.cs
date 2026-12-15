using Avalonia.Media;
using Gondwana.Drawing.Direct.Particles;
using System;
using System.Collections.Generic;
using BallRicoshet.Audio;

namespace BallRicoshet.UI.Battle;

/// <summary>Вся симуляция боя без UI: бойцы, снаряды, стены, туман, коллизии.</summary>
public sealed class BattleWorld
{
    public const float Cell = 50f;
    public const int Cols = 80;
    public const int Rows = 45;
    public const float Width = Cols * Cell;
    public const float Height = Rows * Cell;
    public const float MatchSeconds = 600f, RespawnSeconds = 3f, RegenDelay = 3f;
    public const float MoveScale = 0.85f;   // общий множитель скорости бегa всех бойцов
    public const float DamageUltGain = 0.2f;        // максимум заряда за один полученный удар
    public const float UltGainRefDamage = 1000f;    // урон, при котором заряд максимален; меньше урон, меньше заряд
    public const float NpcUltMul = 0.25f;
    public const float RegenBasePct = 0.06f, RegenMaxPct = 0.16f, RegenRamp = 3f;   // % макс. HP в сек и время разгона
    public readonly int[] Kills = new int[2];
    public float TimeLeft { get; private set; } = MatchSeconds;

    public readonly List<Fighter> Fighters = new();
    public readonly List<Projectile> Projectiles = new();
    public readonly List<FogZone> Fogs = new();
    public readonly List<Wall> Walls;
    public readonly List<Wall> Waters;          // непроходимо, пули летят
    public readonly List<Wall> Bushes;          // скрытие (логика в этапе 2)
    public readonly List<Vec2> SmallNpcSpawns;
    public readonly List<Vec2> BigNpcSpawns;
    public readonly List<FloatingText> Texts = new();
    public readonly List<Particle> Particles = new();
    public readonly List<SlashFx> Slashes = new();

    public void AddSlash(Vec2 pos, float angle, float size, string sprite, float life = 0.25f)
        => Slashes.Add(new SlashFx { Pos = pos, Angle = angle, Size = size, Sprite = sprite, Life = life, MaxLife = life });
    public readonly Random Rng = new();
    public Fighter? FindById(string id) => Fighters.FirstOrDefault(f => f.Id == id);
    public NetworkManager? Network;
    private void GainUltFromHit(Fighter victim, Fighter source)
    {
        if (victim.IsNpc || victim.IsDead || victim.Team == source.Team) return;
        if (Network != null && victim.Id != "local") return;

        victim.AddUltCharge(DamageUltGain);
    }
    public Vec2 PlayerSpawn { get; }
    public Vec2 BotSpawn { get; }
    public float Time { get; private set; }
    public bool IsOver { get; private set; }
    /// <summary>0 = победила команда игрока, 1 = бота, -1 = ничья.</summary>
    public int WinnerTeam { get; private set; } = -1;

    private readonly bool[,] _solid;

    public string MapId { get; }
    public string MapName { get; }
    public bool Training;                    // тренировка: нет таймера матча
    public BattleWorld(string? mapId = null)
    {
        MapId = mapId ?? ArenaMap.Daily().Id;
        ArenaMap.Build(MapId, out var mapName, out _solid, out var walls, out var waters, out var bushes,
            out var ps, out var bs, out var sn, out var bn);
        MapName = mapName;
        Walls = walls;
        Waters = waters;
        Bushes = bushes;
        SmallNpcSpawns = sn;
        BigNpcSpawns = bn;
        PlayerSpawn = ps;
        BotSpawn = bs;
    }
    public Fighter AddFighter(FighterDef def, int team, IFighterController controller, Vec2 pos, string? name = null)
    {
        var f = new Fighter(def, team, controller, pos, name);
        Fighters.Add(f);
        return f;
    }
    public void GainUltFromDamage(Fighter victim, float damage, Fighter? source = null, bool confirmed = false)
    {
        if (victim.IsNpc || victim.IsDead || damage <= 0f) return;
        if (source != null && source.Team == victim.Team) return;
        if (Network != null && (!confirmed || victim.Id != "local")) return;   // онлайн: только по HP от сервера
        victim.AddUltCharge(DamageUltGain * MathF.Min(1f, damage / UltGainRefDamage));
    }
    public Fighter? FindEnemy(Fighter me)
    {
        Fighter? best = null;
        float bestD = float.MaxValue;
        foreach (var f in Fighters)
        {
            if (f.Team == me.Team || f.IsDead || f.IsNpc) continue;
            float d = Vec2.Distance(f.Pos, me.Pos);
            if (d < bestD) { bestD = d; best = f; }
        }
        return best;
    }

    // ======================= UPDATE =======================

    public void Update(float dt)
    {
        if (!IsOver)
        {
            Time += dt;
            if (!Training) TimeLeft = MathF.Max(0f, TimeLeft - dt);
            for (int i = Fogs.Count - 1; i >= 0; i--)
            {
                Fogs[i].Life -= dt;
                Fogs[i].Age += dt;
                if (Fogs[i].Life <= 0) Fogs.RemoveAt(i);
            }

            foreach (var f in Fighters) UpdateFighter(f, dt);
            UpdateArenas(dt);
            SeparateFighters();
            UpdateProjectiles(dt);
            CheckWinner();
        }
        UpdateEffects(dt);
    }

    private void UpdateFighter(Fighter f, float dt)
    {
        if (f.IsDead) { f.Vel = Vec2.Zero; f.DeadTime += dt; f.WindingUp = false; return; }
        var def = f.Def;

        // Регенерация как в Доте: def.HpRegen в сек после def.RegenDelay сек без урона и без атак
        if (f.Hp < f.PrevHp - 0.01f) f.NoHitTimer = 0f; else f.NoHitTimer += dt;
        if (f.NoHitTimer >= def.RegenDelay && f.Hp < def.MaxHp)
        {
            if (def.RegenTickSeconds <= 0f)
                HealFighter(f, def.HpRegen * dt);
            else
            {
                f.RegenTime += dt;
                if (f.RegenTime >= def.RegenTickSeconds)
                {
                    f.RegenTime -= def.RegenTickSeconds;
                    HealFighter(f, def.HpRegen * def.RegenTickSeconds);
                }
            }
        }
        else f.RegenTime = 0f;
        f.PrevHp = f.Hp;

        // Обновляем таймеры
        f.AttackCd = MathF.Max(0, f.AttackCd - dt);
        f.Ability1Cd = MathF.Max(0, f.Ability1Cd - dt);
        f.Ability2Cd = MathF.Max(0, f.Ability2Cd - dt);
        f.GadgetCd = MathF.Max(0, f.GadgetCd - dt);
        f.StealthTimer = MathF.Max(0, f.StealthTimer - dt);
        f.PhaseTimer = MathF.Max(0, f.PhaseTimer - dt);
        f.SpeedBoostTimer = MathF.Max(0, f.SpeedBoostTimer - dt);
        f.HitFlash = MathF.Max(0, f.HitFlash - dt);

        // НОВЫЕ ТАЙМЕРЫ
        f.BerserkTimer = MathF.Max(0, f.BerserkTimer - dt);
        f.ComboTimer = MathF.Max(0, f.ComboTimer - dt);
        f.StunTimer = MathF.Max(0, f.StunTimer - dt);
        f.BurnTimer = MathF.Max(0, f.BurnTimer - dt);
        f.MarkTimer = MathF.Max(0, f.MarkTimer - dt);
        f.UltCd = MathF.Max(0, f.UltCd - dt);
        f.RevealTimer = MathF.Max(0, f.RevealTimer - dt);


        f.InFog = false;
        f.InBush = false;
        foreach (var b in Bushes)
            if (f.Pos.X >= b.X && f.Pos.X <= b.Right && f.Pos.Y >= b.Y && f.Pos.Y <= b.Bottom) { f.InBush = true; break; }
        f.InArena = false;
        foreach (var z in Fogs)
        {
            if (z.Owner != f || Vec2.Distance(z.Pos, f.Pos) > z.Radius) continue;
            if (z.IsArena) f.InArena = true; else f.InFog = true;
        }

        // Тик поджога: 550 урона/сек, тик раз в 0.5 сек, не стакается
        if (f.BurnTimer > 0)
        {
            f.BurnTickTimer -= dt;
            if (f.BurnTickTimer <= 0 && f.BurnSource != null)
            {
                f.BurnTickTimer += 0.5f;
                ApplyDamage(f.BurnSource, f, BrooksDef.BurnDps * 0.5f, true, false);
                if (!IsGhost(f))
                AddText(f.Pos + new Vec2(0, -f.Radius), ((int)(BrooksDef.BurnDps * 0.5f)).ToString(), Color.FromRgb(255, 140, 40), 16f);
                Burst(f.Pos, Color.FromRgb(255, 140, 40), 3, 90f);
            }
        }
        else f.BurnTickTimer = 0;

        def.OnUpdate(this, f, dt);

        // ПРОВЕРКА ОГЛУШЕНИЯ (если оглушен — не даем ввод)
        FighterInput input;
        if (f.StunTimer > 0)
        {
            input = new FighterInput(); // Пустой ввод
        }
        else
        {
            input = f.Controller.Think(this, f, dt);
        }

        f.AimPos = input.Aim;
        var aimVec = input.Aim - f.Pos;
        if (aimVec.Length > 1f) f.Facing = aimVec.Normalized;

        def.OnInput(this, f, input, dt);

        if (input.Ult && f.UltCharge >= def.UltChargeMax - 0.001f && f.UltCd <= 0f)
        {
            f.UltCharge = 0;
            f.UltCd = def.UltCooldown;
            def.DoUlt(this, f);
            GameAudio.FighterSfx(f, "ult");
            GameAudio.Voice(f, "ult", force: true);
        }
        if (input.Ability1 && f.Ability1Cd <= 0)
        {
            f.Ability1Cd = def.Ability1.Cooldown;
            def.DoAbility1(this, f);
            GameAudio.FighterSfx(f, "ability1");
        }
        if (input.Ability2 && f.Ability2Cd <= 0)
        {
            f.Ability2Cd = def.Ability2.Cooldown;
            def.DoAbility2(this, f);
            GameAudio.FighterSfx(f, "ability2");
        }
        if (input.Gadget && f.GadgetCd <= 0)
        {
            f.GadgetCd = def.Gadget.Cooldown;
            def.DoGadget(this, f);
            GameAudio.FighterSfx(f, "gadget");
        }

        // Замах: нажал, а удар срабатывает через AttackWindup сек (направление берётся в момент удара)
        if (f.WindingUp)
        {
            if (f.StunTimer > 0f || f.IsAirborne || f.CapCharging) f.WindingUp = false;   // оглушение/прыжок срывают удар
            else
            {
                f.WindupTimer -= dt;
                if (f.WindupTimer <= 0f)
                {
                    f.WindingUp = false;
                    FireAttack(f);
                }
            }
        }

        if (input.Attack && f.AttackCd <= 0 && !f.CapCharging && !f.WindingUp)
        {
            f.AttackCd = def.Attack.Cooldown * (f.BerserkTimer > 0 ? 0.7f : 1f);
            f.RevealTimer = 1f;
            f.NoHitTimer = 0f;
            float windup = def.AttackWindup * (f.BerserkTimer > 0 ? 0.7f : 1f);
            if (windup <= 0f) FireAttack(f);
            else { f.WindingUp = true; f.WindupTimer = f.WindupTotal = windup; }
        }

        Vec2 vel;
        if (f.DashTimer > 0)
        {
            f.DashTimer -= dt;
            vel = f.DashVel;
        }
        else
        {
            vel = input.Move.Normalized * (def.Speed * f.SpeedMul * MoveScale);
        }
        if (f.CapCharging) vel = vel * 0.6f;                      // Конденсатор: при зарядке бежишь медленнее
        if (f.KnockTimer > 0f)                                    // отброс стенами арены Брукса
        {
            f.KnockTimer -= dt;
            vel = vel * 0.3f + f.KnockVel;
        }
        f.Vel = vel;
        MoveFighter(f, vel * dt);
        // анти-застревание: после рывка / фазы / прыжка можно оказаться внутри воды или стены
        if (!f.IsPhasing && !f.IsAirborne && f.DashTimer <= 0f && OverlapsWalls(f.Pos, f.Radius * 0.8f))
        {
            f.StuckTime += dt;
            if (f.StuckTime > 0.2f) { f.Pos = FindFreeSpot(f.Pos, f.Radius); f.StuckTime = 0f; }
        }
        else f.StuckTime = 0f;
    }
    private const float ArenaWallHalf = 12f;      // половина толщины стены арены
    private const float ArenaRiseTime = 0.5f;     // стены выезжают
    private const float ArenaBumpDamage = 500f;
    private const float ArenaKnockSpeed = 520f;   // отброс: ~130 ед. за 0.25 сек
    private const float ArenaKnockTime = 0.25f;

    private void FireAttack(Fighter f)
    {
        f.Def.DoAttack(this, f, f.Facing.Angle);
        if (!f.IsNpc) GameAudio.FighterSfx(f, "attack");
        if (!f.IsNpc) GameAudio.Voice(f, "attack", 0.15f, 7f);
    }

    public void Unstick(Fighter f)
    {
        if (OverlapsWalls(f.Pos, f.Radius)) f.Pos = FindFreeSpot(f.Pos, f.Radius);
    }

    private bool OverlapsWalls(Vec2 p, float r)
    {
        foreach (var wl in Walls)
            if (CircleOverlapsRect(p, r, wl)) return true;
        foreach (var wl in Waters)
            if (CircleOverlapsRect(p, r, wl)) return true;
        return false;
    }
    /// <summary>Ближайшая точка без стен (кольцами вокруг p). Общая защита от застревания.</summary>
    private Vec2 FindFreeSpot(Vec2 p, float r)
    {
        var cand = new List<(float d, int cx, int cy)>();
        for (int cy = 2; cy < Rows - 2; cy++)
            for (int cx = 2; cx < Cols - 2; cx++)
            {
                if (_solid[cx, cy]) continue;
                float dx = (cx + 0.5f) * Cell - p.X, dy = (cy + 0.5f) * Cell - p.Y;
                cand.Add((dx * dx + dy * dy, cx, cy));
            }
        cand.Sort((a, b) => a.d.CompareTo(b.d));
        foreach (var c in cand)
        {
            var pos = new Vec2((c.cx + 0.5f) * Cell, (c.cy + 0.5f) * Cell);
            if (!OverlapsWalls(pos, r + 1f)) return pos;
        }
        return PlayerSpawn;
    }
    /// <summary>Луч до первой стены (с запасом pad под радиус снаряда). flipX = ударился о боковую грань.</summary>
    public bool RayWalls(Vec2 o, Vec2 d, float maxLen, float pad, out float hitT, out bool flipX)
    {
        hitT = maxLen; flipX = false;
        bool hit = false;
        foreach (var wl in Walls)
        {
            float minX = wl.X - pad, maxX = wl.Right + pad, minY = wl.Y - pad, maxY = wl.Bottom + pad;
            float tmin = 0f, tmax = hitT;
            int axis = -1;

            if (MathF.Abs(d.X) < 1e-8f) { if (o.X < minX || o.X > maxX) continue; }
            else
            {
                float a = (minX - o.X) / d.X, b = (maxX - o.X) / d.X;
                if (a > b) (a, b) = (b, a);
                if (a > tmin) { tmin = a; axis = 0; }
                if (b < tmax) tmax = b;
                if (tmin > tmax) continue;
            }
            if (MathF.Abs(d.Y) < 1e-8f) { if (o.Y < minY || o.Y > maxY) continue; }
            else
            {
                float a = (minY - o.Y) / d.Y, b = (maxY - o.Y) / d.Y;
                if (a > b) (a, b) = (b, a);
                if (a > tmin) { tmin = a; axis = 1; }
                if (b < tmax) tmax = b;
                if (tmin > tmax) continue;
            }
            if (axis < 0) continue;
            if (tmin < hitT) { hitT = tmin; flipX = axis == 0; hit = true; }
        }
        return hit;
    }

    private void UpdateArenas(float dt)
    {
        foreach (var z in Fogs)
        {
            if (!z.IsArena) continue;

            // момент выезда стен: урон и перенос внутрь тем, кто стоял на линии стены
            if (!z.Rose && z.Age >= ArenaRiseTime)
            {
                z.Rose = true;
                foreach (var f in Fighters)
                {
                    if (f.Team == z.Owner.Team || f.IsDead || f.IsAirborne || f.IsPhasing || IsGhost(f)) continue;
                    float d = Vec2.Distance(f.Pos, z.Pos);
                    if (MathF.Abs(d - z.Radius) > ArenaWallHalf + f.Radius) continue;

                    var dir = d > 0.01f ? (f.Pos - z.Pos) / d : new Vec2(1, 0);
                    ApplyDamage(z.Owner, f, ArenaBumpDamage, true);
                    AddText(f.Pos + new Vec2(0, -f.Radius - 6), ((int)ArenaBumpDamage).ToString(), Color.FromRgb(255, 140, 40));
                    f.Pos = z.Pos + dir * (z.Radius - ArenaWallHalf - f.Radius - 2f);
                    Unstick(f);
                }
            }
            if (!z.Rose) continue;

            foreach (var f in Fighters)
            {
                // позицию копии соперника задают его пакеты, двигаем только своих
                if (f.Team == z.Owner.Team || f.IsDead || IsGhost(f)) continue;

                if (f.IsAirborne || f.IsPhasing)
                {
                    z.Inside.Remove(f);
                    z.Outside.Remove(f);
                    continue;
                }

                float d = Vec2.Distance(f.Pos, z.Pos);
                if (!z.Inside.Contains(f) && !z.Outside.Contains(f))
                {
                    if (d < z.Radius) z.Inside.Add(f); else z.Outside.Add(f);
                }

                var dir = d > 0.01f ? (f.Pos - z.Pos) / d : new Vec2(1, 0);
                z.BumpCd.TryGetValue(f, out float cd);
                cd = MathF.Max(0f, cd - dt);
                z.BumpCd[f] = cd;

                bool inside = z.Inside.Contains(f);
                float limit = inside ? z.Radius - ArenaWallHalf - f.Radius : z.Radius + ArenaWallHalf + f.Radius;
                bool touching = inside ? d > limit : d < limit;
                if (!touching) continue;

                f.Pos = z.Pos + dir * limit;          // стена не пускает
                Unstick(f);
                if (cd > 0f) continue;

                // внутри арены отбрасывает к центру (с уроном), снаружи отбрасывает от арены
                f.KnockVel = (inside ? -dir : dir) * ArenaKnockSpeed;
                f.KnockTimer = ArenaKnockTime;
                if (inside)
                {
                    ApplyDamage(z.Owner, f, ArenaBumpDamage, true);
                    AddText(f.Pos + new Vec2(0, -f.Radius - 6), ((int)ArenaBumpDamage).ToString(), Color.FromRgb(255, 140, 40));
                }
                z.BumpCd[f] = 1f;
            }
        }
    }

    private void MoveFighter(Fighter f, Vec2 delta)
    {
        float len = delta.Length;
        int steps = Math.Max(1, (int)MathF.Ceiling(len / 10f));
        var step = delta / steps;
        float r = f.Radius;
        float min = 2 * Cell + r, maxX = Width - 2 * Cell - r, maxY = Height - 2 * Cell - r;

        for (int i = 0; i < steps; i++)
        {
            var p = f.Pos + step;
            p = new Vec2(Math.Clamp(p.X, min, maxX), Math.Clamp(p.Y, min, maxY));
            ResolveWalls(ref p, r, f.IsPhasing || f.IsAirborne);   // в фазе и в прыжке держат только твёрдые блоки
            f.Pos = p;
        }

        // страховка: конец ульты Прузека, прыжок Брукса и любые будущие способности
        if (!f.IsPhasing && !f.IsAirborne && OverlapsWalls(f.Pos, r - 2f))
            f.Pos = FindFreeSpot(f.Pos, r);
    }
    

    private void SeparateFighters()
    {
        for (int i = 0; i < Fighters.Count; i++)
        {
            for (int j = i + 1; j < Fighters.Count; j++)
            {
                var a = Fighters[i];
                var b = Fighters[j];
                if (a.IsDead || b.IsDead || a.IsPhasing || b.IsPhasing) continue;
                var d = b.Pos - a.Pos;
                float dist = d.Length;
                float min = a.Radius + b.Radius;
                if (dist < min && dist > 0.01f)
                {
                    var push = d / dist * ((min - dist) * 0.5f);
                    a.Pos = a.Pos - push;
                    b.Pos = b.Pos + push;
                }
            }
        }
    }

    private void UpdateProjectiles(float dt)
    {
        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            var p = Projectiles[i];
            if (p.Homing) SteerProjectile(p, dt);
            float dist = p.Vel.Length * dt;
            int steps = Math.Max(1, (int)MathF.Ceiling(dist / 8f));
            var step = p.Vel * (dt / steps);

            for (int s = 0; s < steps && !p.Dead; s++)
            {
                p.Pos = p.Pos + step;

                foreach (var wl in Walls)
                {
                    if (!CircleOverlapsRect(p.Pos, p.Radius, wl)) continue;

                    if (!p.Bounce)
                    {
                        p.Dead = true;
                        Burst(p.Pos, p.Color, 6, 120f);
                        break;
                    }

                    // рикошет: отражаем ту ось, по которой вошли в стену
                    var prev = p.Pos - step;
                    bool hx = CircleOverlapsRect(new Vec2(p.Pos.X, prev.Y), p.Radius, wl);
                    bool hy = CircleOverlapsRect(new Vec2(prev.X, p.Pos.Y), p.Radius, wl);
                    if (hx && !hy) p.Vel = new Vec2(-p.Vel.X, p.Vel.Y);
                    else if (hy && !hx) p.Vel = new Vec2(p.Vel.X, -p.Vel.Y);
                    else p.Vel = new Vec2(-p.Vel.X, -p.Vel.Y);

                    p.Pos = prev;
                    step = p.Vel * (dt / steps);
                    p.Damage *= p.BounceDmgMul;
                    p.BounceDmgMul = 1f;
                    if (p.BounceGain > 0f && p.BounceCount < p.BounceGainMax)
                    {
                        p.Damage *= 1f + p.BounceGain;
                        p.BounceCount++;
                    }
                    p.AlreadyHit.Clear();
                    Burst(p.Pos, p.Color, 4, 100f);
                    GameAudio.Sfx("sfx/bounce", p.Pos, 0.5f);
                    break;
                }
                if (p.Dead) break;

                foreach (var t in Fighters)
                {
                    if (t.IsDead || t.IsAirborne || t.Team == p.Owner.Team || p.AlreadyHit.Contains(t)) continue;
                    if (p.OnlyTarget != null && t != p.OnlyTarget) continue;
                    if (Vec2.Distance(t.Pos, p.Pos) <= t.Radius + p.Radius)
                    {
                        HitFighter(p, t);
                        if (p.Dead) break;
                    }
                }
            }

            p.RangeLeft -= dist;
            if (p.RangeLeft <= 0) p.Dead = true;
            if (p.Dead) Projectiles.RemoveAt(i);
        }
    }
    private static void SteerProjectile(Projectile p, float dt)
    {
        var t = p.HomingTarget;
        if (t == null || t.IsDead || (!p.SeeThrough && !t.IsVisibleTo(p.Owner))) return;

        float speed = p.Vel.Length;
        float cur = p.Vel.Angle;
        float want = (t.Pos - p.Pos).Angle;

        float diff = want - cur;
        while (diff > MathF.PI) diff -= MathF.PI * 2f;
        while (diff < -MathF.PI) diff += MathF.PI * 2f;

        float max = p.TurnRate * dt;
        cur += Math.Clamp(diff, -max, max);
        p.Vel = Vec2.FromAngle(cur) * speed;
    }
    private void HitFighter(Projectile p, Fighter t)
    {
        p.AlreadyHit.Add(t);

        bool ghost = IsGhost(t);
        float dmg = p.Damage * (t.MarkTimer > 0 ? 1.15f : 1f);   // метка Рейко: +15%

        if (Network == null) t.Hp -= dmg;
        else if (t.Id == "local") HurtLocal(t, dmg);
        t.RevealTimer = 1f;
        GainUltFromHit(t, p.Owner);
        if (!ghost && p.StunOnHit > 0) t.StunTimer = MathF.Max(t.StunTimer, p.StunOnHit);
        if (p.MarkOnHit > 0f) t.MarkTimer = MathF.Max(t.MarkTimer, p.MarkOnHit);

        t.HitFlash = 0.12f;
        if (!ghost) AddText(t.Pos + new Vec2(0, -t.Radius - 6), ((int)dmg).ToString(), p.Color);
        Burst(p.Pos, p.Color, 8, 200f);
        GameAudio.Sfx("sfx/hit", t.Pos, 0.7f);

        if (p.Volley != null) p.Volley.Hits++;
        float ult0 = p.Owner.UltCharge;
        p.Owner.Def.OnProjectileHit(this, p.Owner, p, t);
        if (t.IsNpc) p.Owner.UltCharge = ult0 + (p.Owner.UltCharge - ult0) * NpcUltMul;

        if (!p.Pierce) p.Dead = true;
    }
    /// <summary>Копия соперника на нашем экране. Урон и эффекты по ней решает сам соперник.</summary>
    public bool IsGhost(Fighter f) => Network != null && f.Id == "remote";

    private void HurtLocal(Fighter t, float dmg)
    {
        Network!.SendHurt(dmg);
        t.Hp = MathF.Max(1f, t.Hp - dmg);          // предсказание, смерть подтверждает только сервер
        t.HurtPredictUntil = Time + 0.6f;
    }

    // --- НОВЫЙ МЕТОД ДЛЯ ЛЕЧЕНИЯ ---
    public void HealFighter(Fighter f, float amount)
    {
        if (f.IsNpc) { f.Heal(amount); return; }
        if (Network == null)
            f.Heal(amount);                        // Офлайн бой с ботом
        else if (f.Id == "local")
            Network.QueueHeal(amount);             // Онлайн: лечение подтверждает сервер
    }
    public void ApplyDamage(Fighter source, Fighter target, float damage, bool defenderAuth = false, bool gainUlt = true)
    {
        if (target.IsAirborne) return;
        if (target.IsNpc) { target.Hp -= damage; target.RevealTimer = 1f; return; }
        if (source.IsNpc || Network == null || defenderAuth)
        {
            if (Network == null) target.Hp -= damage;
            else if (target.Id == "local") HurtLocal(target, damage);
            else return;
            if (gainUlt) GainUltFromHit(target, source);
            return;
        }
        if (source.Id == "local") Network.SendHit(damage);   // мгновенные удары решает атакующий
    }

    public void DealSplashDamage(Fighter source, Vec2 center, float radius, float damage)
    {
        foreach (var f in Fighters)
        {
            if (f.Team != source.Team && !f.IsDead && !f.IsAirborne)
            {
                if (Vec2.Distance(f.Pos, center) <= radius + f.Radius)
                {
                    ApplyDamage(source, f, damage);
                }
            }
        }
    }
    public List<Fighter> DealMeleeDamage(Fighter source, float angle, float range, float damage)
    {
        var hit = new List<Fighter>();
        var center = source.Pos + Vec2.FromAngle(angle) * (range / 2);
        foreach (var f in Fighters)
        {
            if (f.Team == source.Team || f.IsDead || f.IsAirborne) continue;
            if (Vec2.Distance(f.Pos, center) > range / 2 + f.Radius) continue;
            if (!HasLineOfSight(source.Pos, f.Pos)) continue;   // стена закрывает удар

            ApplyDamage(source, f, damage);
            source.AddUltCharge(f.IsNpc ? NpcUltMul : 1f);
            f.HitFlash = 0.12f;
            if (!IsGhost(f)) AddText(f.Pos + new Vec2(0, -f.Radius - 6), ((int)damage).ToString(), Colors.Yellow);
            hit.Add(f);
        }
        return hit;
    }
    private void CheckWinner()
    {
        foreach (var f in Fighters)
        {
            if (!f.IsDead) continue;
            if (f.IsNpc)
            {
                if (!f.DeathHandled) { f.DeathHandled = true; f.DeadTime = 0f; Burst(f.Pos, f.Def.BodyColor, 20, 240f); }
                else if (f.DeadTime >= ((NpcDef)f.Def).RespawnSeconds) RespawnNpc(f);
                continue;
            }
            if (!f.DeathHandled)
            {
                f.DeathHandled = true;
                Fogs.RemoveAll(z => z.Owner == f);   // арена и туман умершего исчезают
                f.DeadTime = 0f;
                GameAudio.Death(f, Fighters);
                if (Network == null)
                {
                    Kills[1 - f.Team]++;
                    var killer = Fighters.FirstOrDefault(x => x.Team != f.Team);
                    if (killer != null) AddKill(killer, f);
                }
            }
            if (Network == null && f.DeadTime >= RespawnSeconds) Respawn(f);
        }

        if (TimeLeft <= 0f && Network == null)
            EndMatch(Kills[0] > Kills[1] ? 0 : Kills[1] > Kills[0] ? 1 : -1);
    }

    public void EndMatch(int winnerTeam)
    {
        if (IsOver) return;
        IsOver = true;
        WinnerTeam = winnerTeam;
    }

    public void Respawn(Fighter f)
    {
        f.Hp = f.Def.MaxHp;
        f.Pos = f.Team == 0 ? PlayerSpawn : BotSpawn;
        f.Vel = Vec2.Zero;
        f.StealthTimer = f.PhaseTimer = f.SpeedBoostTimer = 0f;
        f.StunTimer = f.BurnTimer = f.BerserkTimer = f.MarkTimer = f.ComboTimer = 0f;
        f.DashTimer = 0f;
        f.DashVel = Vec2.Zero;
        f.IsAirborne = false;
        f.CapCharging = false;
        f.HomingNext = false;
        f.PierceNext = false;
        f.DeathHandled = false;
        f.DeadTime = 0f;
        f.NoHitTimer = 0f;
        f.RegenTime = 0f;
        f.PrevHp = f.Hp;
        f.KnockTimer = 0f;
        f.CapAge = 0f;
        f.HurtPredictUntil = 0f;
        f.WindingUp = false;
        foreach (var z in Fogs) { z.Inside.Remove(f); z.Outside.Remove(f); z.BumpCd.Remove(f); }   // иначе арена вернёт его обратно
        if (f.Controller is NetworkController nc) nc.ResetPosition();
        Burst(f.Pos, f.Def.BodyColor, 20, 260f);
    }
    public void SpawnNpcs()
    {
        foreach (var p in SmallNpcSpawns) AddNpc(NpcDef.SmallDef, p);
        foreach (var p in BigNpcSpawns) AddNpc(NpcDef.BigDef, p);
    }

    private void AddNpc(NpcDef def, Vec2 pos)
    {
        var f = AddFighter(def, 2, def.CreateBot(), pos);
        f.Id = "npc";
        f.Home = pos;
    }

    private void RespawnNpc(Fighter f)
    {
        f.Hp = f.Def.MaxHp;
        f.Pos = f.Home;
        f.Vel = Vec2.Zero;
        f.StunTimer = f.BurnTimer = f.MarkTimer = f.KnockTimer = 0f;
        f.DeathHandled = false;
        f.DeadTime = 0f;
        f.NoHitTimer = 0f;
        f.PrevHp = f.Hp;
        f.AttackCd = 0f;
        f.NpcWindup = 0f;
        foreach (var z in Fogs) { z.Inside.Remove(f); z.Outside.Remove(f); z.BumpCd.Remove(f); }
        Burst(f.Pos, f.Def.BodyColor, 12, 180f);
    }

    /// <summary>Можно ли пройти по прямой: стены и вода (для ботов и NPC). Пули и обзор остаются на HasLineOfSight.</summary>
    public bool HasClearPath(Vec2 a, Vec2 b, float halfWidth = 0f)
    {
        if (!HasLineOfSight(a, b, halfWidth)) return false;
        foreach (var wl in Waters)
            if (SegmentHitsRect(a, b, new Wall(wl.X - halfWidth, wl.Y - halfWidth, wl.W + 2 * halfWidth, wl.H + 2 * halfWidth)))
                return false;
        return true;
    }
    private void UpdateEffects(float dt)
    {
        for (int i = Slashes.Count - 1; i >= 0; i--)
        {
            Slashes[i].Life -= dt;
            if (Slashes[i].Life <= 0) Slashes.RemoveAt(i);
        }

        for (int i = KillFeed.Count - 1; i >= 0; i--)
        {
            KillFeed[i].Life -= dt;
            if (KillFeed[i].Life <= 0) KillFeed.RemoveAt(i);
        }
        for (int i = Particles.Count - 1; i >= 0; i--)
        {
            var p = Particles[i];
            p.Life -= dt;
            if (p.Life <= 0) { Particles.RemoveAt(i); continue; }
            p.Pos = p.Pos + p.Vel * dt;
            p.Vel = p.Vel * MathF.Max(0, 1f - 4f * dt);
        }
        for (int i = Texts.Count - 1; i >= 0; i--)
        {
            var t = Texts[i];
            t.Life -= dt;
            if (t.Life <= 0) { Texts.RemoveAt(i); continue; }
            t.Pos = t.Pos + new Vec2(0, -40f * dt);
        }
    }

    // ======================= API ДЛЯ БОЙЦОВ =======================

    public Projectile SpawnProjectile(Fighter owner, float angle, float speed, float damage, float range,
        float radius, Color color, bool pierce = false, Volley? volley = null)
    {
        var dir = Vec2.FromAngle(angle);
        // у самой стены точка вылета может оказаться внутри неё, и снаряд умирает сразу ("атака не достаёт")
        var spawn = owner.Pos + dir * (owner.Radius * 0.8f);
        if (!owner.IsPhasing)
            foreach (var wl in Walls)
                if (CircleOverlapsRect(spawn, radius, wl)) { spawn = owner.Pos; break; }
        var p = new Projectile
        {
            Owner = owner,
            Pos = spawn,
            Vel = dir * speed,
            Radius = radius,
            Damage = damage,
            RangeLeft = range,
            Pierce = pierce,
            Color = color,
            Volley = volley,
        };
        Projectiles.Add(p);
        return p;
    }

    public void Burst(Vec2 pos, Color color, int count, float speed)
    {
        if (Particles.Count > 600) return;
        for (int i = 0; i < count; i++)
        {
            float a = (float)(Rng.NextDouble() * Math.PI * 2);
            float s = speed * (0.3f + (float)Rng.NextDouble() * 0.7f);
            float life = 0.3f + (float)Rng.NextDouble() * 0.3f;
            Particles.Add(new Particle
            {
                Pos = pos,
                Vel = Vec2.FromAngle(a) * s,
                Color = color,
                Life = life,
                MaxLife = life,
                Size = 2f + (float)Rng.NextDouble() * 3f,
            });
        }
    }

    public void AddText(Vec2 pos, string text, Color color, float size = 22f)
        => Texts.Add(new FloatingText { Pos = pos, Text = text, Color = color, Life = 0.8f, MaxLife = 0.8f, Size = size });

    // ======================= ГЕОМЕТРИЯ / НАВИГАЦИЯ =======================

    public bool IsSolidCell(int cx, int cy)
        => cx < 0 || cy < 0 || cx >= Cols || cy >= Rows || _solid[cx, cy];

    public static (int, int) CellOf(Vec2 p)
        => (Math.Clamp((int)(p.X / Cell), 0, Cols - 1), Math.Clamp((int)(p.Y / Cell), 0, Rows - 1));

    private bool ResolveWalls(ref Vec2 p, float r, bool hardOnly = false)
    {
        bool any = false;
        for (int iter = 0; iter < 3; iter++)
        {
            bool moved = false;
            foreach (var wl in Walls)
            {
                if (hardOnly && !wl.Hard) continue;
                if (p.X + r < wl.X || p.X - r > wl.Right || p.Y + r < wl.Y || p.Y - r > wl.Bottom) continue;
                if (PushOut(ref p, r, wl)) moved = true;
            }
            if (!hardOnly)
                foreach (var wl in Waters)
                {
                    if (p.X + r < wl.X || p.X - r > wl.Right || p.Y + r < wl.Y || p.Y - r > wl.Bottom) continue;
                    if (PushOut(ref p, r, wl)) moved = true;
                }
            if (!moved) break;
            any = true;
        }
        return any;
    }

    private static bool PushOut(ref Vec2 p, float r, Wall w)
    {
        float cx = Math.Clamp(p.X, w.X, w.Right);
        float cy = Math.Clamp(p.Y, w.Y, w.Bottom);
        float dx = p.X - cx, dy = p.Y - cy;
        float d2 = dx * dx + dy * dy;
        if (d2 >= r * r) return false;

        if (d2 > 1e-6f)
        {
            float d = MathF.Sqrt(d2);
            float k = (r - d) / d;
            p = new Vec2(p.X + dx * k, p.Y + dy * k);
            return true;
        }

        // центр внутри стены — выталкиваем через ближайшую грань
        float l = p.X - w.X, rt = w.Right - p.X, t = p.Y - w.Y, b = w.Bottom - p.Y;
        float m = MathF.Min(MathF.Min(l, rt), MathF.Min(t, b));
        if (m == l) p = new Vec2(w.X - r, p.Y);
        else if (m == rt) p = new Vec2(w.Right + r, p.Y);
        else if (m == t) p = new Vec2(p.X, w.Y - r);
        else p = new Vec2(p.X, w.Bottom + r);
        return true;
    }

    private static bool CircleOverlapsRect(Vec2 c, float r, Wall w)
    {
        float cx = Math.Clamp(c.X, w.X, w.Right);
        float cy = Math.Clamp(c.Y, w.Y, w.Bottom);
        float dx = c.X - cx, dy = c.Y - cy;
        return dx * dx + dy * dy < r * r;
    }

    /// <summary>Есть ли прямая видимость (без стен). halfWidth — «толщина» луча.</summary>
    public bool HasLineOfSight(Vec2 a, Vec2 b, float halfWidth = 0f)
    {
        if (!SegmentClear(a, b)) return false;
        if (halfWidth <= 0f) return true;
        var d = (b - a).Normalized;
        var n = new Vec2(-d.Y, d.X) * halfWidth;
        return SegmentClear(a + n, b + n) && SegmentClear(a - n, b - n);
    }

    private bool SegmentClear(Vec2 a, Vec2 b)
    {
        foreach (var wl in Walls)
            if (SegmentHitsRect(a, b, wl)) return false;
        return true;
    }

    private static bool SegmentHitsRect(Vec2 a, Vec2 b, Wall w)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float t0 = 0f, t1 = 1f;
        if (!Clip(-dx, a.X - w.X, ref t0, ref t1)) return false;
        if (!Clip(dx, w.Right - a.X, ref t0, ref t1)) return false;
        if (!Clip(-dy, a.Y - w.Y, ref t0, ref t1)) return false;
        if (!Clip(dy, w.Bottom - a.Y, ref t0, ref t1)) return false;
        return true;
    }

    private static bool Clip(float p, float q, ref float t0, ref float t1)
    {
        if (MathF.Abs(p) < 1e-8f) return q >= 0;
        float r = q / p;
        if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
        else { if (r < t0) return false; if (r < t1) t1 = r; }
        return true;
    }

    /// <summary>Путь по клеткам (BFS, 8 направлений). Возвращает центры клеток от старта к цели.</summary>
    public List<Vec2> FindPath(Vec2 from, Vec2 to)
    {
        var result = new List<Vec2>();
        var (sx, sy) = CellOf(from);
        var (gx, gy) = CellOf(to);
        if (IsSolidCell(gx, gy)) return result;
        if (sx == gx && sy == gy) { result.Add(to); return result; }

        var prev = new int[Cols * Rows];
        Array.Fill(prev, -2);
        var queue = new Queue<int>();
        int start = sy * Cols + sx, goal = gy * Cols + gx;
        prev[start] = -1;
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            if (cur == goal) break;
            int cx = cur % Cols, cy = cur / Cols;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (IsSolidCell(nx, ny)) continue;
                    if (dx != 0 && dy != 0 && (IsSolidCell(cx + dx, cy) || IsSolidCell(cx, cy + dy))) continue;
                    int ni = ny * Cols + nx;
                    if (prev[ni] != -2) continue;
                    prev[ni] = cur;
                    queue.Enqueue(ni);
                }
            }
        }

        if (prev[goal] == -2) return result;
        for (int c = goal; c != start; c = prev[c])
            result.Add(new Vec2((c % Cols + 0.5f) * Cell, (c / Cols + 0.5f) * Cell));
        result.Reverse();
        return result;
    }
    public readonly List<KillFeedEntry> KillFeed = new();

    public void AddKill(Fighter killer, Fighter victim)
    {
        KillFeed.Add(new KillFeedEntry { Killer = killer.Name, Victim = victim.Name, KillerTeam = killer.Team });
        if (KillFeed.Count > 5) KillFeed.RemoveAt(0);
    }
}
