using Avalonia.Media;
using Avalonia.Media.Imaging;
using System.Collections.Generic;

namespace BallRicoshet.UI.Battle;

public enum SkillSlot { Attack, Ability1, Ability2, Gadget, Ult }

// ДОБАВЛЕНО: Типы атак (для разных бойцов)
public enum AttackShape { Projectile, Melee, Area, Cone }

public sealed record SkillInfo(string Name, float Cooldown, string Description);

public abstract class FighterDef
{
    // ---- Статы ----
    public abstract string Id { get; }
    public abstract string DisplayName { get; }
    public abstract string Title { get; }
    public abstract float MaxHp { get; }
    public abstract float Speed { get; }
    public virtual float Radius => 22f;
    public abstract float AttackRange { get; }
    public virtual float UltChargeMax => 7f;
    public virtual float UltCooldown => 6f;
    public abstract Color BodyColor { get; }

    // ---- АТАКА ----
    public virtual AttackShape AttackType => AttackShape.Projectile; // По умолчанию пуля
    public virtual float AttackCooldown => 1.0f; // Базовый КД атаки
                                                 /// <summary>«Стандартный» радиус цели. По нему рисуются зоны прицела, чтобы совпадали с реальным уроном.</summary>
    public const float TargetRadius = 22f;

    /// <summary>Замах: через сколько секунд после нажатия срабатывает атака.</summary>
    public virtual float AttackWindup => 0.1f;

    /// <summary>Регенерация (Дота): HP в секунду, через RegenDelay секунд без урона и без атак.</summary>
    public virtual float HpRegen => 15f;
    public virtual float RegenDelay => 3f;
    /// <summary>0 = лечит плавно каждый кадр. Больше 0 = лечит пачкой раз в N секунд (для NPC).</summary>
    public virtual float RegenTickSeconds => 0f;

    public virtual IReadOnlyList<AimShape> GetAim(SkillSlot slot, Fighter f) => Array.Empty<AimShape>();

    /// <summary>Спрайт (необязательно)</summary>
    public Bitmap? Sprite { get; set; }

    // ---- Описание способностей (для HUD) ----
    public abstract SkillInfo Attack { get; }
    public abstract SkillInfo Ability1 { get; }
    public abstract SkillInfo Ability2 { get; }
    public abstract SkillInfo Gadget { get; }
    public abstract SkillInfo Ult { get; }

    // ---- Механика (ядро) ----
    public abstract void DoAttack(BattleWorld w, Fighter self, float angle);
    public abstract void DoUlt(BattleWorld w, Fighter self);
    public abstract void DoAbility1(BattleWorld w, Fighter self);
    public abstract void DoAbility2(BattleWorld w, Fighter self);
    public abstract void DoGadget(BattleWorld w, Fighter self);

    // ---- Пассивки и эффекты ----
    public virtual void OnUpdate(BattleWorld w, Fighter self, float dt) { }

    /// <summary>Вызывается после получения ввода, до обработки способностей.</summary>
    public virtual void OnInput(BattleWorld w, Fighter self, FighterInput input, float dt) { }

    // ДОБАВЛЕНО: Система статусов (яд, замедление, оглушение)
    // Теперь любой боец может вешать эффекты на других
    public virtual void OnHit(BattleWorld w, Fighter attacker, Fighter victim) { }

    public virtual void OnProjectileHit(BattleWorld w, Fighter self, Projectile p, Fighter victim)
    {
        self.AddUltCharge(1); // По умолчанию дает заряд ульты
        OnHit(w, self, victim); // Вызываем эффект при попадании
    }

    public virtual bool IsSlotActive(Fighter f, SkillSlot slot) => false;
    public virtual bool DrawBody(DrawingContext ctx, Fighter f, double cx, double cy, double r) => false;

    // ---- Бот ----
    public abstract IFighterController CreateBot();
}