using System;

namespace BallRicoshet.UI.Battle;

/// <summary>Лёгкий 2D-вектор (мировые координаты арены, 1 клетка = 50 единиц).</summary>
public readonly struct Vec2
{
    public readonly float X, Y;

    public Vec2(float x, float y) { X = x; Y = y; }

    public static Vec2 Zero => new(0, 0);
    public float Length => MathF.Sqrt(X * X + Y * Y);
    public float Angle => MathF.Atan2(Y, X);

    public Vec2 Normalized
    {
        get
        {
            float l = Length;
            return l > 1e-5f ? new Vec2(X / l, Y / l) : new Vec2(0, 0);
        }
    }

    public static Vec2 FromAngle(float a) => new(MathF.Cos(a), MathF.Sin(a));
    public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(float s, Vec2 a) => new(a.X * s, a.Y * s);
    public static Vec2 operator /(Vec2 a, float s) => new(a.X / s, a.Y / s);
}