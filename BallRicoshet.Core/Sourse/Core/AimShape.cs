using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace BallRicoshet.UI.Battle;

public enum AimKind { Beam, Circle, Sector, Bounce }

public readonly record struct AimShape(
    AimKind Kind, Color Color,
    float Range = 0, float Width = 0, float AngleOffset = 0,
    float Radius = 0, float HalfAngle = 0,
    bool AtCursor = false, float Forward = 0)
{
    public static AimShape Beam(float range, float width, Color c, float angleOffset = 0)
        => new(AimKind.Beam, c, Range: range, Width: width, AngleOffset: angleOffset);
    /// <summary>Луч, который ломается о стены по пути рикошета (как у Рико).</summary>
    public static AimShape BounceBeam(float range, float width, Color c)
        => new(AimKind.Bounce, c, Range: range, Width: width);

    /// <summary>Круг вокруг бойца.</summary>
    public static AimShape CircleSelf(float radius, Color c)
        => new(AimKind.Circle, c, Radius: radius);

    /// <summary>Круг, смещённый вперёд по направлению прицела (ближний бой).</summary>
    public static AimShape CircleForward(float forward, float radius, Color c)
        => new(AimKind.Circle, c, Radius: radius, Forward: forward);

    /// <summary>Круг в точке курсора, не дальше maxDist.</summary>
    public static AimShape CircleAtCursor(float maxDist, float radius, Color c)
        => new(AimKind.Circle, c, Range: maxDist, Radius: radius, AtCursor: true);

    public static AimShape Sector(float range, float halfAngle, Color c)
        => new(AimKind.Sector, c, Range: range, HalfAngle: halfAngle);
}

public static class AimDrawer
{
    public static void Draw(DrawingContext ctx, IReadOnlyList<AimShape> shapes, Vec2 origin, Vec2 aim, float baseAngle, BattleWorld? world = null)
    {
        foreach (var s in shapes)
        {
            var fill = new ImmutableSolidColorBrush(s.Color, 0.22);
            var pen = new ImmutablePen(new ImmutableSolidColorBrush(s.Color, 0.9), 2);
            var rot = Matrix.CreateRotation(baseAngle + s.AngleOffset) * Matrix.CreateTranslation(origin.X, origin.Y);

            switch (s.Kind)
            {
                case AimKind.Beam:
                    using (ctx.PushTransform(rot))
                        ctx.DrawRectangle(fill, pen, new Rect(0, -s.Width / 2, s.Range, s.Width));
                    break;

                case AimKind.Circle:
                    {
                        var c = new Point(origin.X, origin.Y);
                        if (s.AtCursor)
                        {
                            float dx = aim.X - origin.X, dy = aim.Y - origin.Y;
                            float len = MathF.Sqrt(dx * dx + dy * dy);
                            float k = len > s.Range && len > 0 ? s.Range / len : 1f;
                            c = new Point(origin.X + dx * k, origin.Y + dy * k);
                            ctx.DrawLine(pen, new Point(origin.X, origin.Y), c);
                        }
                        else if (s.Forward != 0)
                        {
                            c = new Point(origin.X + MathF.Cos(baseAngle) * s.Forward,
                                          origin.Y + MathF.Sin(baseAngle) * s.Forward);
                        }
                        ctx.DrawEllipse(fill, pen, c, s.Radius, s.Radius);
                        break;
                    }

                case AimKind.Sector:
                    {
                        var g = new StreamGeometry();
                        using (var gc = g.Open())
                        {
                            float h = s.HalfAngle, R = s.Range;
                            gc.BeginFigure(new Point(0, 0), true);
                            gc.LineTo(new Point(MathF.Cos(-h) * R, MathF.Sin(-h) * R));
                            gc.ArcTo(new Point(MathF.Cos(h) * R, MathF.Sin(h) * R), new Size(R, R), 0, false, SweepDirection.Clockwise);
                            gc.EndFigure(true);
                        }
                        using (ctx.PushTransform(rot))
                            ctx.DrawGeometry(fill, pen, g);
                        break;
                    }
                case AimKind.Bounce:
                    {
                        var pos = origin;
                        var d = Vec2.FromAngle(baseAngle + s.AngleOffset);
                        float left = s.Range, hw = s.Width / 2;
                        for (int i = 0; i < 8 && left > 0.5f; i++)
                        {
                            float seg = left;
                            bool flipX = false, hit = false;
                            if (world != null) hit = world.RayWalls(pos, d, left, hw, out seg, out flipX);

                            using (ctx.PushTransform(Matrix.CreateRotation(d.Angle) * Matrix.CreateTranslation(pos.X, pos.Y)))
                                ctx.DrawRectangle(fill, pen, new Rect(0, -hw, seg + hw, s.Width));
                            if (!hit) break;

                            pos = pos + d * seg;
                            left -= seg;
                            d = flipX ? new Vec2(-d.X, d.Y) : new Vec2(d.X, -d.Y);
                        }
                        break;
                    }
            }
        }
    }
}