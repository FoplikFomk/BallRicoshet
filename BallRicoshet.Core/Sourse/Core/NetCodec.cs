using System.Globalization;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// Компактный текстовый формат пакета ввода (без JSON, без символа ':' — его использует протокол RELAY).
/// Формат: I,moveX,moveY,aimX,aimY,flags,posX,posY
/// flags: 1=атака, 2=ульта, 4=способность1, 8=способность2, 16=гаджет
/// </summary>
public static class NetCodec
{
    public const string Prefix = "I,";

    private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Encode(in FighterInput i, Fighter self)
    {
        int flags = (i.Attack ? 1 : 0) | (i.Ult ? 2 : 0) | (i.Ability1 ? 4 : 0) | (i.Ability2 ? 8 : 0) | (i.Gadget ? 16 : 0) | (i.Charge ? 32 : 0);
        return $"{Prefix}{F(i.Move.X)},{F(i.Move.Y)},{F(i.Aim.X)},{F(i.Aim.Y)},{flags},{F(self.Pos.X)},{F(self.Pos.Y)}";
    }

    public static bool TryDecode(string s, out FighterInput input, out Vec2 pos)
    {
        input = default;
        pos = Vec2.Zero;
        if (!s.StartsWith(Prefix)) return false;

        var p = s.Substring(Prefix.Length).Split(',');
        if (p.Length < 7) return false;

        var f = new float[7];
        for (int k = 0; k < 7; k++)
            if (!float.TryParse(p[k], NumberStyles.Float, CultureInfo.InvariantCulture, out f[k])) return false;

        int flags = (int)f[4];
        input = new FighterInput
        {
            Move = new Vec2(f[0], f[1]),
            Aim = new Vec2(f[2], f[3]),
            Attack = (flags & 1) != 0,
            Ult = (flags & 2) != 0,
            Ability1 = (flags & 4) != 0,
            Ability2 = (flags & 8) != 0,
            Gadget = (flags & 16) != 0,
            Charge = (flags & 32) != 0,
        };
        pos = new Vec2(f[5], f[6]);
        return true;
    }
}