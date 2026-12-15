using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace BallRicoshet.UI.Battle;

/// <summary>Иконка статуса на панели бойца: глиф, рамка бафф/дебафф, полоска времени.</summary>
public sealed class StatusChip : Grid
{
    private static readonly IBrush Good = Brush.Parse("#5ADC78");
    private static readonly IBrush Bad = Brush.Parse("#F0505A");
    private readonly Border _frame = new()
    {
        CornerRadius = new CornerRadius(6),
        Background = Brush.Parse("#1D2230"),
        BorderThickness = new Thickness(2),
    };
    private readonly TextBlock _glyph = new()
    {
        FontSize = 16,
        FontWeight = FontWeight.Bold,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, -3, 0, 0),
    };
    private readonly Border _bar = new()
    {
        Height = 3,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(3, 0, 0, 3),
    };
    private string _lastGlyph = "";

    public StatusChip()
    {
        Width = 32; Height = 32; Margin = new Thickness(0, 0, 5, 5);
        Children.Add(_frame); Children.Add(_glyph); Children.Add(_bar);
    }

    public void Set(StatusView v)
    {
        _frame.BorderBrush = v.Kind == StatusKind.Buff ? Good : Bad;
        if (_lastGlyph != v.Glyph)
        {
            _lastGlyph = v.Glyph;
            _glyph.Text = v.Glyph;
            _glyph.Foreground = new SolidColorBrush(v.Color);
            _bar.Background = new SolidColorBrush(v.Color);
        }
        double fr = v.Max > 0 ? Math.Clamp(v.Left / v.Max, 0, 1) : 1;
        _bar.Width = 26 * fr;
        bool blink = v.Max > 1f && v.Left < 1f && ((Environment.TickCount64 / 160) % 2 == 0);
        Opacity = blink ? 0.4 : 1.0;
    }
}