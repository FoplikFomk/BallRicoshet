using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;

namespace BallRicoshet.UI.Battle;

public sealed class ArenaView : Control
{
    public BattleWorld? World { get; set; }
    public Fighter? Viewer { get; set; }

    public SkillSlot? PreviewSlot { get; set; }

    private double _scale = 1, _ox, _oy;

    private static readonly Dictionary<uint, IBrush> BrushCache = new();
    private static readonly Typeface Face = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

    private static readonly Color AllyColor = Color.FromRgb(90, 200, 255);
    private static readonly Color EnemyColor = Color.FromRgb(255, 90, 100);
    private static readonly Color Gold = Color.FromRgb(227, 179, 65);
    private static readonly Color NpcColor = Color.FromRgb(230, 170, 60);
    private readonly List<StatusView> _st = new();

    public ArenaView()
    {
        PointerMoved += (_, e) => { _mouse = e.GetPosition(this); _hasMouse = true; };
        PointerPressed += (_, e) => { _mouse = e.GetPosition(this); _hasMouse = true; };
        Focusable = true;
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.None);
    }

    // ---------- Координаты ----------

    private const double ViewWidth = 2300;   // сколько мира по ширине видно на экране
    private Rect _view;

    private void UpdateTransform()
    {
        double w = Math.Max(1, Bounds.Width), h = Math.Max(1, Bounds.Height);
        _scale = w / ViewWidth;
        double vw = ViewWidth, vh = h / _scale;

        double cx = BattleWorld.Width / 2, cy = BattleWorld.Height / 2;
        if (Viewer != null) { cx = Viewer.Pos.X; cy = Viewer.Pos.Y; }
        cx = ClampCam(cx, vw, BattleWorld.Width);
        cy = ClampCam(cy, vh, BattleWorld.Height);

        _ox = w / 2 - cx * _scale;
        _oy = h / 2 - cy * _scale;
        _view = new Rect(cx - vw / 2, cy - vh / 2, vw, vh);
    }

    private static double ClampCam(double c, double view, double world)
        => view >= world ? world / 2 : Math.Clamp(c, view / 2, world - view / 2);

    public Vec2 ScreenToWorld(Point p)
    {
        UpdateTransform();
        return new Vec2((float)((p.X - _ox) / _scale), (float)((p.Y - _oy) / _scale));
    }

    // ---------- Хелперы ----------

    private static IBrush Br(Color c)
    {
        uint k = ((uint)c.A << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
        if (!BrushCache.TryGetValue(k, out var b))
        {
            b = new ImmutableSolidColorBrush(c);
            BrushCache[k] = b;
        }
        return b;
    }

    private static Point P(Vec2 v) => new(v.X, v.Y);

    private static void DrawTextC(DrawingContext ctx, string s, double size, Color c, double x, double y)
    {
        var ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, Br(c));
        ctx.DrawText(ft, new Point(x - ft.Width / 2, y - ft.Height / 2));
    }

    // ---------- Render ----------

    public override void Render(DrawingContext ctx)
    {
        // Фон на весь контрол (нужен и для получения мыши)
        ctx.DrawRectangle(Br(Color.FromRgb(8, 10, 15)), null, new Rect(Bounds.Size));

        var w = World;
        if (w == null) return;
        UpdateTransform();

        using (ctx.PushTransform(Matrix.CreateScale(_scale, _scale) * Matrix.CreateTranslation(_ox, _oy)))
        {
            DrawFloor(ctx);
            DrawWaters(ctx, w);
            DrawFogs(ctx, w);
            DrawWalls(ctx, w);
            DrawProjectiles(ctx, w);
            DrawSlashes(ctx, w);
            foreach (var f in w.Fighters) DrawFighter(ctx, w, f);
            DrawBushes(ctx, w);
            DrawParticles(ctx, w);
            DrawTexts(ctx, w);
            DrawAim(ctx);
        }
        DrawKillFeed(ctx, w);
    }    /// <summary>Заливает прямоугольник текстурой по клеткам (рисуются только видимые).</summary>
    private void DrawTiled(DrawingContext ctx, Bitmap tex, double x, double y, double w, double h)
    {
        double c = BattleWorld.Cell;
        int x0 = Math.Max((int)Math.Floor(x / c), (int)Math.Floor(_view.X / c));
        int x1 = Math.Min((int)Math.Ceiling((x + w) / c), (int)Math.Ceiling(_view.Right / c));
        int y0 = Math.Max((int)Math.Floor(y / c), (int)Math.Floor(_view.Y / c));
        int y1 = Math.Min((int)Math.Ceiling((y + h) / c), (int)Math.Ceiling(_view.Bottom / c));
        var src = new Rect(0, 0, tex.Size.Width, tex.Size.Height);
        for (int cy = y0; cy < y1; cy++)
            for (int cx = x0; cx < x1; cx++)
                ctx.DrawImage(tex, src, new Rect(cx * c, cy * c, c, c));
    }

    private static void DrawCentered(DrawingContext ctx, Bitmap tex, Vec2 pos, double size)
        => ctx.DrawImage(tex, new Rect(0, 0, tex.Size.Width, tex.Size.Height),
                         new Rect(pos.X - size / 2, pos.Y - size / 2, size, size));

    private void DrawSlashes(DrawingContext ctx, BattleWorld w)
    {
        foreach (var s in w.Slashes)
        {
            float k = Math.Clamp(s.Life / s.MaxLife, 0f, 1f);
            var tex = Tex.Get(s.Sprite);
            if (tex == null)
            {
                ctx.DrawEllipse(Br(Color.FromArgb((byte)(120 * k), 255, 200, 50)), null, P(s.Pos), s.Size / 2, s.Size / 2);
                continue;
            }
            using (ctx.PushOpacity(k))
            using (ctx.PushTransform(Matrix.CreateRotation(s.Angle) * Matrix.CreateTranslation(s.Pos.X, s.Pos.Y)))
                ctx.DrawImage(tex, new Rect(0, 0, tex.Size.Width, tex.Size.Height),
                              new Rect(-s.Size / 2, -s.Size / 2, s.Size, s.Size));
        }
    }
    private void DrawKillFeed(DrawingContext ctx, BattleWorld w)
    {
        double y = 52, right = Bounds.Width - 16;
        foreach (var k in w.KillFeed)
        {
            float a = Math.Clamp(k.Life / 0.5f, 0f, 1f);
            bool mine = Viewer != null && k.KillerTeam == Viewer.Team;
            var col = mine ? AllyColor : EnemyColor;
            var ft = new FormattedText($"{k.Killer} убил {k.Victim}", CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, Face, 18, Br(Color.FromArgb((byte)(255 * a), col.R, col.G, col.B)));
            ctx.DrawRectangle(Br(Color.FromArgb((byte)(170 * a), 10, 12, 18)), null,
                new Rect(right - ft.Width - 16, y, ft.Width + 16, ft.Height + 8), 6, 6);
            ctx.DrawText(ft, new Point(right - ft.Width - 8, y + 4));
            y += ft.Height + 14;
        }
    }
    private void DrawFloor(DrawingContext ctx)
    {
        var floorTex = Tex.Get("tiles/floor.png");
        if (floorTex != null)
        {
            DrawTiled(ctx, floorTex, 0, 0, BattleWorld.Width, BattleWorld.Height);
            return;
        }
        ctx.DrawRectangle(Br(Color.FromRgb(18, 22, 31)), null, new Rect(0, 0, BattleWorld.Width, BattleWorld.Height));
        var pen = new Pen(Br(Color.FromArgb(22, 255, 255, 255)), 1);
        int x0 = Math.Max(1, (int)(_view.X / BattleWorld.Cell)), x1 = Math.Min(BattleWorld.Cols - 1, (int)(_view.Right / BattleWorld.Cell) + 1);
        int y0 = Math.Max(1, (int)(_view.Y / BattleWorld.Cell)), y1 = Math.Min(BattleWorld.Rows - 1, (int)(_view.Bottom / BattleWorld.Cell) + 1);
        for (int x = x0; x <= x1; x++)
            ctx.DrawLine(pen, new Point(x * BattleWorld.Cell, _view.Y), new Point(x * BattleWorld.Cell, _view.Bottom));
        for (int y = y0; y <= y1; y++)
            ctx.DrawLine(pen, new Point(_view.X, y * BattleWorld.Cell), new Point(_view.Right, y * BattleWorld.Cell));
    }

    private void DrawWalls(DrawingContext ctx, BattleWorld w)
    {
        bool ghost = Viewer != null && Viewer.IsPhasing;
        var wallTex = Tex.Get("tiles/wall.png");
        var hardTex = Tex.Get("tiles/hard.png") ?? wallTex;
        using (ctx.PushOpacity(ghost ? 0.55 : 1.0))
        {
            var fill = Br(Color.FromRgb(42, 49, 67));
            var fillHard = Br(Color.FromRgb(28, 32, 45));
            var top = Br(Color.FromRgb(62, 72, 98));
            var edge = new Pen(Br(Color.FromRgb(22, 26, 38)), 1.5);
            foreach (var wl in w.Walls)
            {
                if (wl.X > _view.Right || wl.Right < _view.X || wl.Y > _view.Bottom || wl.Bottom < _view.Y) continue;
                var tex = wl.Hard ? hardTex : wallTex;
                if (tex != null)
                {
                    DrawTiled(ctx, tex, wl.X, wl.Y, wl.W, wl.H);
                    continue;
                }
                ctx.DrawRectangle(wl.Hard ? fillHard : fill, edge, new Rect(wl.X, wl.Y, wl.W, wl.H));
                ctx.DrawRectangle(top, null, new Rect(wl.X + 2, wl.Y + 2, wl.W - 4, 5));
            }
        }
    }
    private bool InView(Wall r)
    => !(r.X > _view.Right || r.Right < _view.X || r.Y > _view.Bottom || r.Bottom < _view.Y);

    private void DrawWaters(DrawingContext ctx, BattleWorld w)
    {
        var waterTex = Tex.Get("tiles/water.png");
        var fill = Br(Color.FromRgb(30, 90, 160));
        var wave = new Pen(Br(Color.FromArgb(70, 170, 220, 255)), 2);
        foreach (var wl in w.Waters)
        {
            if (!InView(wl)) continue;
            if (waterTex != null)
            {
                DrawTiled(ctx, waterTex, wl.X, wl.Y, wl.W, wl.H);
                continue;
            }
            ctx.DrawRectangle(fill, null, new Rect(wl.X, wl.Y, wl.W, wl.H));
            int row = 0;
            for (double yy = wl.Y + 14; yy < wl.Bottom - 4; yy += 28, row++)
            {
                double off = Math.Sin(w.Time * 1.5 + row * 1.3 + wl.X * 0.01) * 10;
                double x0 = Math.Max(wl.X + 6, wl.X + 6 + off), x1 = Math.Min(wl.Right - 6, wl.Right - 6 + off);
                if (x1 > x0) ctx.DrawLine(wave, new Point(x0, yy), new Point(x1, yy));
            }
        }
    }

    private void DrawBushes(DrawingContext ctx, BattleWorld w)
    {
        var grassTex = Tex.Get("tiles/grass.png");
        foreach (var b in w.Bushes)
        {
            if (!InView(b)) continue;
            bool inside = Viewer != null && !Viewer.IsDead
                && Viewer.Pos.X >= b.X && Viewer.Pos.X <= b.Right && Viewer.Pos.Y >= b.Y && Viewer.Pos.Y <= b.Bottom;
            using (ctx.PushOpacity(inside ? 0.4 : 0.85))
            {
                if (grassTex != null)
                {
                    DrawTiled(ctx, grassTex, b.X, b.Y, b.W, b.H);
                    continue;
                }
                ctx.DrawRectangle(Br(Color.FromRgb(38, 120, 58)), null, new Rect(b.X, b.Y, b.W, b.H), 8, 8);
                var dot = Br(Color.FromRgb(70, 170, 85));
                for (double yy = b.Y + 12; yy < b.Bottom; yy += 25)
                    for (double xx = b.X + 12; xx < b.Right; xx += 25)
                        ctx.DrawEllipse(dot, null, new Point(xx, yy), 7, 7);
            }
        }
    }
    private void DrawFogs(DrawingContext ctx, BattleWorld w)
    {
        foreach (var z in w.Fogs)
        {
            if (z.IsArena)
            {
                float rise = Math.Clamp(z.Age / 0.5f, 0f, 1f);
                float fade = Math.Clamp(z.Life / 0.6f, 0f, 1f);
                var arenaTex = Tex.Get("fx/brooks_arena.png");
                if (arenaTex != null)
                {
                    using (ctx.PushOpacity(fade * (0.4 + 0.6 * rise)))
                        DrawCentered(ctx, arenaTex, z.Pos, z.Radius * 2);
                    continue;
                }
                ctx.DrawEllipse(Br(Color.FromArgb((byte)(28 * fade), 255, 90, 40)), null, P(z.Pos), z.Radius, z.Radius);
                ctx.DrawEllipse(null, new Pen(Br(Color.FromArgb((byte)(255 * fade), 110, 92, 84)), 24 * rise),
                    P(z.Pos), z.Radius, z.Radius);
                ctx.DrawEllipse(null, new Pen(Br(Color.FromArgb((byte)(255 * fade), 255, 120, 40)), 3),
                    P(z.Pos), z.Radius, z.Radius);
                continue;
            }
            float k = Math.Clamp(z.Life / 0.6f, 0f, 1f);
            var fogTex = Tex.Get("fx/pruzek_fog.png");
            if (fogTex != null)
            {
                using (ctx.PushOpacity(k * 0.9))
                    DrawCentered(ctx, fogTex, z.Pos, z.Radius * 2);
                continue;
            }
            for (int i = 0; i < 4; i++)
            {
                float a = w.Time * 0.7f + i * 1.7f;
                var c = z.Pos + Vec2.FromAngle(a) * (z.Radius * 0.25f);
                ctx.DrawEllipse(Br(Color.FromArgb((byte)(55 * k), 170, 150, 255)), null, P(c), z.Radius * 0.85, z.Radius * 0.85);
            }
            ctx.DrawEllipse(null, new Pen(Br(Color.FromArgb((byte)(90 * k), 200, 190, 255)), 2), P(z.Pos), z.Radius, z.Radius);
        }
    }

    private void DrawProjectiles(DrawingContext ctx, BattleWorld w)
    {
        foreach (var p in w.Projectiles)
        {
            var dir = p.Vel.Normalized;
            bool ally = Viewer == null || p.Owner.Team == Viewer.Team;
            var c = p.Color;

            var spr = p.Sprite != null ? Tex.Get(p.Sprite) : null;
            if (spr != null)
            {
                double hh = p.Radius * 2, ww = hh * spr.Size.Width / spr.Size.Height;
                if (p.Pierce || p.Homing)
                    ctx.DrawEllipse(Br(Color.FromArgb(60, c.R, c.G, c.B)), null, P(p.Pos), p.Radius * 2.1, p.Radius * 2.1);
                var rot = p.SpriteUpright ? Matrix.Identity : Matrix.CreateRotation(p.Vel.Angle);
                using (ctx.PushTransform(rot * Matrix.CreateTranslation(p.Pos.X, p.Pos.Y)))
                    ctx.DrawImage(spr, new Rect(0, 0, spr.Size.Width, spr.Size.Height), new Rect(-ww / 2, -hh / 2, ww, hh));
                continue;
            }

            var tail = p.Pos - dir * (p.Pierce ? 46f : 30f);
            ctx.DrawLine(new Pen(Br(Color.FromArgb(110, c.R, c.G, c.B)), p.Radius * 1.4, lineCap: PenLineCap.Round),
                P(tail), P(p.Pos));
            if (p.Pierce || p.Homing)
                ctx.DrawEllipse(Br(Color.FromArgb(60, c.R, c.G, c.B)), null, P(p.Pos), p.Radius * 2.1, p.Radius * 2.1);
            ctx.DrawEllipse(Br(c), new Pen(Br(ally ? AllyColor : EnemyColor), 2), P(p.Pos), p.Radius, p.Radius);
        }
    }

    private void DrawFighter(DrawingContext ctx, BattleWorld w, Fighter f)
    {
        if (f.IsDead) return;
        if (Viewer != null && !f.IsVisibleTo(Viewer)) return;

        bool mine = Viewer != null && f.Team == Viewer.Team;
        double alpha = f.IsInvisible ? (mine ? 0.40 : 0.65) : 1.0;
        double r = f.Radius, x = f.Pos.X, y = f.Pos.Y;

        // тень
        ctx.DrawEllipse(Br(Color.FromArgb(70, 0, 0, 0)), null, new Point(x, y + r * 0.9), r * 0.95, r * 0.4);
        // аура прохода сквозь стены
        if (f.IsPhasing)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(w.Time * 8f);
            var invTex = Tex.Get("fx/pruzek_invis.png");
            if (invTex != null)
            {
                using (ctx.PushOpacity(0.6 + 0.4 * pulse))
                    DrawCentered(ctx, invTex, f.Pos, r * 3.2);
            }
            else
                ctx.DrawEllipse(Br(Color.FromArgb((byte)(35 + 45 * pulse), 150, 120, 255)),
                    new Pen(Br(Color.FromArgb(160, 170, 150, 255)), 2), new Point(x, y), r * 1.5, r * 1.5);
        }
        DrawStatusAuras(ctx, w, f, x, y, r);

        using (ctx.PushOpacity(alpha))
        {
            // кольцо команды
            ctx.DrawEllipse(null, new Pen(Br(f.IsNpc ? NpcColor : mine ? AllyColor : EnemyColor), 3), new Point(x, y), r + 4, r + 4);

            var spr = f.Def.Sprite;
            if (spr != null)
            {
                ctx.DrawImage(spr, new Rect(0, 0, spr.Size.Width, spr.Size.Height),
                    new Rect(x - r * 1.4, y - r * 1.6, r * 2.8, r * 2.8));
            }
            else if (!f.Def.DrawBody(ctx, f, x, y, r))
            {
                ctx.DrawEllipse(Br(f.HitFlash > 0 ? Colors.White : f.Def.BodyColor), null, new Point(x, y), r, r);
            }
        }

        // полоска HP
        double bw = 70, bh = 14, bx = x - bw / 2, by = y - r - 30;
        ctx.DrawRectangle(Br(Color.FromArgb(200, 10, 12, 18)), null, new Rect(bx - 1, by - 1, bw + 2, bh + 2), 3, 3);
        double frac = Math.Clamp(f.Hp / f.Def.MaxHp, 0, 1);
        ctx.DrawRectangle(Br(f.IsNpc ? NpcColor : mine ? Color.FromRgb(76, 175, 80) : Color.FromRgb(221, 82, 87)), null,
            new Rect(bx, by, bw * frac, bh), 2, 2);
        DrawTextC(ctx, ((int)Math.Ceiling(Math.Max(0, f.Hp))).ToString(), 11, Colors.White, x, by + bh / 2);
        DrawTextC(ctx, f.Name, 13, Colors.White, x, by - 10);
        DrawStatusIcons(ctx, w, f, x, y + r + 12, mine);
    }
    private void DrawStatusAuras(DrawingContext ctx, BattleWorld w, Fighter f, double x, double y, double r)
    {
        float t = w.Time;
        if (f.CapCharging)
        {
            float k = Math.Min(f.CapTime, 2.5f) / 2.5f;
            float cp = 0.5f + 0.5f * MathF.Sin(t * (10f + 14f * k));
            double cr = r * (1.2 + 0.7 * k);
            ctx.DrawEllipse(Br(Color.FromArgb((byte)(30 + 60 * k * cp), 120, 220, 255)),
                new Pen(Br(Color.FromArgb((byte)(140 + 100 * cp), 200, 245, 255)), 2 + 3 * k),
                new Point(x, y), cr, cr);
        }
        float mp = 0.5f + 0.5f * MathF.Sin(t * 6f);
        var mk = Tex.Get("fx/reiko_mark.png");
        if (mk != null)
        {
            using (ctx.PushOpacity(0.7 + 0.3 * mp))
                DrawCentered(ctx, mk, f.Pos, r * 3.2);
        }
        else
            ctx.DrawEllipse(null, new Pen(Br(Color.FromArgb((byte)(120 + 100 * mp), 255, 230, 60)), 3),
                new Point(x, y), r * 1.6, r * 1.6);
        if (f.BerserkTimer > 0)
        {
            float p = 0.5f + 0.5f * MathF.Sin(t * 10f);
            ctx.DrawEllipse(Br(Color.FromArgb((byte)(35 + 40 * p), 255, 60, 40)),
                new Pen(Br(Color.FromArgb(180, 255, 90, 60)), 2.5), new Point(x, y), r * 1.35, r * 1.35);
        }

        if (f.SpeedBoostTimer > 0 && f.Vel.Length > 1f)
        {
            var back = f.Vel.Normalized * -1f;
            for (int i = 1; i <= 3; i++)
                ctx.DrawEllipse(Br(Color.FromArgb((byte)(90 - i * 25), 90, 255, 150)), null,
                    new Point(x + back.X * r * 0.7 * i, y + back.Y * r * 0.7 * i), r * (1.0 - i * 0.18), r * (1.0 - i * 0.18));
        }

        if (f.BurnTimer > 0)
        {
            for (int i = 0; i < 4; i++)
            {
                float ph = (t * 2.2f + i * 0.25f) % 1f;
                double px = x + Math.Sin(i * 2.1 + t * 6) * r * 0.65;
                double py = y + r * 0.3 - ph * r * 1.9;
                byte a = (byte)(210 * (1 - ph));
                double s = r * 0.26 * (1 - ph * 0.6);
                ctx.DrawEllipse(Br(Color.FromArgb(a, 255, (byte)(90 + 120 * ph), 30)), null, new Point(px, py), s, s);
            }
        }

        if (f.StunTimer > 0)
        {
            for (int i = 0; i < 3; i++)
            {
                double a = t * 8 + i * 2.094;
                var c = new Point(x + Math.Cos(a) * r * 0.85, y - r * 1.35 + Math.Sin(a) * r * 0.25);
                ctx.DrawEllipse(Br(Color.FromRgb(255, 225, 80)), null, c, 4, 4);
            }
        }
    }

    private void DrawStatusIcons(DrawingContext ctx, BattleWorld w, Fighter f, double cx, double y, bool mine)
    {
        _st.Clear();
        StatusEffects.Collect(f, _st, mine);
        if (_st.Count == 0) return;

        const double s = 22, gap = 3;
        double sx = cx - (_st.Count * s + (_st.Count - 1) * gap) / 2;
        var good = Color.FromRgb(90, 220, 120);
        var bad = Color.FromRgb(240, 80, 90);

        for (int i = 0; i < _st.Count; i++)
        {
            var v = _st[i];
            double ix = sx + i * (s + gap);
            bool blink = v.Max > 1f && v.Left < 1f && ((int)(w.Time * 6) % 2 == 0);

            using (ctx.PushOpacity(blink ? 0.4 : 1.0))
            {
                ctx.DrawRectangle(Br(Color.FromArgb(220, 12, 14, 22)),
                    new Pen(Br(v.Kind == StatusKind.Buff ? good : bad), 2), new Rect(ix, y, s, s), 5, 5);
                DrawTextC(ctx, v.Glyph, 13, v.Color, ix + s / 2, y + s / 2 - 1);
                if (v.Max > 0)
                {
                    double fr = Math.Clamp(v.Left / v.Max, 0, 1);
                    ctx.DrawRectangle(Br(v.Color), null, new Rect(ix + 3, y + s - 5, (s - 6) * fr, 2.5));
                }
            }
        }
    }

    private void DrawParticles(DrawingContext ctx, BattleWorld w)
    {
        foreach (var p in w.Particles)
        {
            float k = Math.Clamp(p.Life / p.MaxLife, 0f, 1f);
            ctx.DrawEllipse(Br(Color.FromArgb((byte)(220 * k), p.Color.R, p.Color.G, p.Color.B)), null,
                P(p.Pos), p.Size, p.Size);
        }
    }

    private void DrawTexts(DrawingContext ctx, BattleWorld w)
    {
        foreach (var t in w.Texts)
        {
            float k = Math.Clamp(t.Life / t.MaxLife, 0f, 1f);
            DrawTextC(ctx, t.Text, t.Size, Color.FromArgb((byte)(255 * k), t.Color.R, t.Color.G, t.Color.B), t.Pos.X, t.Pos.Y);
        }
    }

    private void DrawAim(DrawingContext ctx)
    {
        if (Viewer == null || Viewer.IsDead) return;

        var from = Viewer.Pos;
        var aim = Viewer.Pos + Viewer.Facing * 200f;   // fallback
        if (_lastAim.HasValue) aim = _lastAim.Value;
        if (_hasMouse) aim = ScreenToWorld(_mouse);

        var dir = (aim - from).Normalized;
        if (PreviewSlot != null)
            AimDrawer.Draw(ctx, Viewer.Def.GetAim(PreviewSlot.Value, Viewer), from, aim, dir.Angle, World);

        var gold = new Pen(Br(Gold), 2.5);
        var a = P(aim);
        ctx.DrawEllipse(null, gold, a, 13, 13);
        ctx.DrawLine(gold, new Point(a.X - 20, a.Y), new Point(a.X - 8, a.Y));
        ctx.DrawLine(gold, new Point(a.X + 8, a.Y), new Point(a.X + 20, a.Y));
        ctx.DrawLine(gold, new Point(a.X, a.Y - 20), new Point(a.X, a.Y - 8));
        ctx.DrawLine(gold, new Point(a.X, a.Y + 8), new Point(a.X, a.Y + 20));
    }

    private Vec2? _lastAim;
    private Point _mouse;
    private bool _hasMouse;

    /// <summary>Позиция курсора в мировых координатах (для рисования прицела).</summary>
    public void SetAim(Vec2 worldPos) => _lastAim = worldPos;
}