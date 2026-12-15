namespace BallRicoshet.UI.Battle;

/// <summary>Манекен: стоит или ходит вверх-вниз, не атакует.</summary>
public sealed class TrainingDummyController : IFighterController
{
    private readonly bool _moving;
    private float _t;
    public TrainingDummyController(bool moving) { _moving = moving; }

    public FighterInput Think(BattleWorld w, Fighter self, float dt)
    {
        _t += dt;
        var input = new FighterInput { Aim = self.Pos + self.Facing * 100f };
        if (_moving) input.Move = new Vec2(0, ((int)(_t / 1.5f) % 2 == 0) ? 1f : -1f);
        return input;
    }
}