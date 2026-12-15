using System.Collections.Generic;
using Avalonia.Input;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// ”правление игрока: WASD/стрелки Ч движение, Ћ ћ (удержание) Ч атака,
/// Q Ч ульта, E Ч способность 1, R Ч способность 2, F Ч доп. способность.
/// </summary>
public sealed class PlayerController : IFighterController
{
    private readonly HashSet<Key> _keys = new();
    private bool _ult, _a1, _a2, _gadget;

    public bool AttackHeld;
    public bool UseAbility2;   // true: на E висит Ability2, R отключена
    public bool ChargeHeld;    // ѕ ћ удерживаетс€
    public Vec2 Aim;
    public SkillSlot? Preview;   // какой прицел сейчас показан
    public bool CtrlHeld => _keys.Contains(Key.LeftCtrl) || _keys.Contains(Key.RightCtrl);

    public void TogglePreview(SkillSlot s) => Preview = Preview == s ? null : s;

    public void KeyDown(Key k)
    {
        if (!_keys.Add(k)) return;   // автоповтор игнорируем

        if (k == Key.Escape) { Preview = null; return; }

        // Ctrl + клавиша: только выбор прицела, каст не происходит
        if (CtrlHeld)
        {
            switch (k)
            {
                case Key.Q: TogglePreview(SkillSlot.Ult); return;
                case Key.E: TogglePreview(UseAbility2 ? SkillSlot.Ability2 : SkillSlot.Ability1); return;
                case Key.F: TogglePreview(SkillSlot.Gadget); return;
            }
        }

        switch (k)
        {
            case Key.Q: _ult = true; break;
            case Key.E: if (UseAbility2) _a2 = true; else _a1 = true; break;
            case Key.F: _gadget = true; break;
        }
    }
    public void KeyUp(Key k) => _keys.Remove(k);
    public void ReleaseAll()
    {
        _keys.Clear();
        AttackHeld = false;
        ChargeHeld = false;
    }

    public void Reset()
    {
        ReleaseAll();
        Preview = null;
        _ult = _a1 = _a2 = _gadget = false;
    }
    public FighterInput Think(BattleWorld world, Fighter self, float dt)
    {
        float x = 0, y = 0;
        if (_keys.Contains(Key.W) || _keys.Contains(Key.Up)) y -= 1;
        if (_keys.Contains(Key.S) || _keys.Contains(Key.Down)) y += 1;
        if (_keys.Contains(Key.A) || _keys.Contains(Key.Left)) x -= 1;
        if (_keys.Contains(Key.D) || _keys.Contains(Key.Right)) x += 1;

        var input = new FighterInput
        {
            Move = new Vec2(x, y),
            Aim = Aim,
            Attack = AttackHeld,
            Charge = ChargeHeld,
            Ult = _ult && self.UltCharge >= self.Def.UltChargeMax - 0.001f && self.UltCd <= 0f,
            Ability1 = _a1 && self.Ability1Cd <= 0f,
            Ability2 = _a2 && self.Ability2Cd <= 0f,
            Gadget = _gadget && self.GadgetCd <= 0f,
        };
        _ult = _a1 = _a2 = _gadget = false;
        return input;
    }
}