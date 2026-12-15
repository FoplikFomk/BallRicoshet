using System;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// Обёртка над PlayerController для онлайна. Think() вызывается ОДИН раз за кадр (из BattleWorld),
/// здесь же ввод отправляется сопернику. Нельзя вызывать PlayerController.Think() ещё раз из BattlePanel —
/// он сбрасывает одноразовые нажатия (Q/E/R/F), и способности перестают срабатывать.
/// </summary>
public sealed class LocalNetController : IFighterController
{
    private readonly IFighterController _inner;
    private readonly Action<string> _send;
    private float _timer;
    private bool _lastCharge, _lastAttack;
    private float _lastCd;

    public LocalNetController(IFighterController inner, Action<string> send)
    {
        _inner = inner;
        _send = send;
    }

    public FighterInput Think(BattleWorld world, Fighter self, float dt)
    {
        var input = _inner.Think(world, self, dt);

        _timer -= dt;
        bool edge = input.Ult || input.Ability1 || input.Ability2 || input.Gadget
             || input.Charge != _lastCharge || input.Attack != _lastAttack || self.AttackCd > _lastCd + 0.01f;
        _lastCharge = input.Charge;
        _lastAttack = input.Attack;
        _lastCd = self.AttackCd;
        if (edge || _timer <= 0f)
        {
            _send(NetCodec.Encode(input, self));   // нажатие способности уходит сразу, остальное ~30 раз/сек
            _timer = 1f / 30f;
        }
        return input;
    }
}