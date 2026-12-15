using System;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// Управляет СОПЕРНИКОМ по пакетам сервера (NetCodec): движение, прицел, удержание атаки,
/// одноразовые нажатия способностей (защёлкиваются до ближайшего Think) и позиция.
/// HP соперника сюда не входит — его присылает сервер.
/// </summary>
public sealed class NetworkController : IFighterController
{
    private readonly object _lock = new();
    private FighterInput _held;
    private bool _ult, _a1, _a2, _gadget;
    private Vec2 _remotePos;
    private bool _hasPos;

    /// <summary>Вызывается из сетевого потока.</summary>
    public void OnPacket(string payload)
    {
        if (!NetCodec.TryDecode(payload, out var input, out var pos)) return;
        lock (_lock)
        {
            _held = input;
            _remotePos = pos;
            _hasPos = true;
            if (input.Ult) _ult = true;
            if (input.Ability1) _a1 = true;
            if (input.Ability2) _a2 = true;
            if (input.Gadget) _gadget = true;
        }
    }
    /// <summary>После возрождения забываем старую позицию и ввод соперника.</summary>
    public void ResetPosition()
    {
        lock (_lock)
        {
            _hasPos = false;
            _held = default;
            _ult = _a1 = _a2 = _gadget = false;
        }
    }
    public FighterInput Think(BattleWorld world, Fighter self, float dt)
    {
        FighterInput result;
        Vec2 target;
        bool hasPos;
        lock (_lock)
        {
            result = _held;
            result.Ult = _ult;
            result.Ability1 = _a1;
            result.Ability2 = _a2;
            result.Gadget = _gadget;
            _ult = _a1 = _a2 = _gadget = false;
            target = _remotePos;
            hasPos = _hasPos;
        }

        // Соперник уже решил, что способность сработала — доверяем ему и снимаем локальные ограничения
        if (result.Ult) { self.UltCharge = self.Def.UltChargeMax; self.UltCd = 0f; }
        if (result.Ability1) self.Ability1Cd = 0;
        if (result.Ability2) self.Ability2Cd = 0;
        if (result.Gadget) self.GadgetCd = 0;

        if (hasPos)
        {
            var diff = target - self.Pos;
            float d = diff.Length;
            if (d > 150f) self.Pos = target;
            else if (d > 2f) self.Pos = self.Pos + diff * MathF.Min(1f, 12f * dt);
        }
        return result;
    }
}