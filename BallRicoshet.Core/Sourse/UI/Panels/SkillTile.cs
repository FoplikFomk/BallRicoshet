using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace BallRicoshet.UI.Battle;

/// <summary>Плитка способности. Ульта: квадрат заполняется снизу вверх, деления = единицы заряда, готовая пульсирует.</summary>
public sealed class SkillTile : Grid
{
    private const double Size = 84;
    private readonly Border _frame;
    private readonly Border _fill;
    private readonly Border _overlay;
    private readonly TextBlock _cdText;
    private readonly IBrush _accent;
    private readonly List<Border> _ticks = new();
    private int _tickMax = -1;
    private float _shown = -1f;
    private static readonly IBrush ActiveBrush = Brush.Parse("#FFD866");

    public SkillTile(string key, string name, string accentHex)
    {
        Width = Size;
        Height = Size;
        _accent = Brush.Parse(accentHex);

        _fill = new Border
        {
            Background = _accent,
            Opacity = 0.6,
            Height = 0,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
        };
        _frame = new Border
        {
            Background = Brush.Parse("#1D2230"),
            BorderBrush = _accent,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Child = _fill,
        };
        Children.Add(_frame);

        Children.Add(new TextBlock
        {
            Text = key,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, -8, 0, 0),
        });
        Children.Add(new TextBlock
        {
            Text = name,
            FontSize = 10,
            Foreground = Brush.Parse("#C9D1E6"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(2, 0, 2, 5),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        _cdText = new TextBlock
        {
            FontWeight = FontWeight.Bold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _overlay = new Border
        {
            Background = Brush.Parse("#B3000000"),
            CornerRadius = new CornerRadius(10),
            IsVisible = false,
            Child = _cdText,
        };
        Children.Add(_overlay);
    }

    public void SetCooldown(float left, bool active)
    {
        bool cooling = left > 0.001f;
        _overlay.IsVisible = cooling;
        if (cooling)
        {
            _cdText.FontSize = 22;
            _cdText.Text = Math.Ceiling(left).ToString("0");
        }
        SetBorder(active);
    }

    public void SetCharge(float cur, float max, bool active, float cd = 0f)
    {
        bool onCd = cd > 0.001f;
        _overlay.IsVisible = onCd;
        if (onCd) { _cdText.FontSize = 22; _cdText.Text = Math.Ceiling(cd).ToString("0"); }

        int segs = (int)Math.Round(max);
        if (segs != _tickMax) BuildTicks(segs);

        float target = max > 0f ? Math.Clamp(cur / max, 0f, 1f) : 0f;
        if (_shown < 0f || target < _shown) _shown = target;
        else _shown += (target - _shown) * 0.25f;
        if (Math.Abs(target - _shown) < 0.002f) _shown = target;

        bool ready = cur >= max - 0.001f && !onCd;
        _fill.Height = (Size - 4) * _shown;
        _fill.Opacity = ready ? 0.8 + 0.2 * Math.Sin(Environment.TickCount64 / 140.0) : 0.6;
        SetBorder(!onCd && (active || ready));
    }

    private void BuildTicks(int segs)
    {
        foreach (var t in _ticks) Children.Remove(t);
        _ticks.Clear();
        _tickMax = segs;
        for (int k = 1; k < segs; k++)
        {
            var t = new Border
            {
                Height = 1,
                Background = Brush.Parse("#88FFFFFF"),
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(5, 0, 5, 2 + (Size - 4) * k / segs - 0.5),
                IsHitTestVisible = false,
            };
            _ticks.Add(t);
            Children.Add(t);
        }
    }

    private void SetBorder(bool highlight)
    {
        _frame.BorderBrush = highlight ? ActiveBrush : _accent;
        _frame.BorderThickness = new Thickness(highlight ? 4 : 2);
    }
}