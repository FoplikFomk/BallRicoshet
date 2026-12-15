using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BallRicoshet.UI.Controls;

public class DesignScaler : Decorator
{
    public static readonly StyledProperty<double> DesignHeightProperty =
        AvaloniaProperty.Register<DesignScaler, double>(nameof(DesignHeight), 1080);
    public static readonly StyledProperty<double> MinDesignWidthProperty =
        AvaloniaProperty.Register<DesignScaler, double>(nameof(MinDesignWidth), 1600);

    public static readonly StyledProperty<Thickness> SafePaddingProperty =
        AvaloniaProperty.Register<DesignScaler, Thickness>(nameof(SafePadding));

    public double DesignHeight { get => GetValue(DesignHeightProperty); set => SetValue(DesignHeightProperty, value); }
    public double MinDesignWidth { get => GetValue(MinDesignWidthProperty); set => SetValue(MinDesignWidthProperty, value); }
    public Thickness SafePadding { get => GetValue(SafePaddingProperty); private set => SetValue(SafePaddingProperty, value); }

    private double GetScale(Size s) =>
        Math.Max(0.01, Math.Min(s.Height / DesignHeight, s.Width / MinDesignWidth));

    protected override Size MeasureOverride(Size available)
    {
        if (double.IsInfinity(available.Width) || double.IsInfinity(available.Height))
            return base.MeasureOverride(available);

        var k = GetScale(available);
        Child?.Measure(new Size(available.Width / k, available.Height / k));
        return available;
    }

    protected override Size ArrangeOverride(Size final)
    {
        var k = GetScale(final);
        if (Child is { } c)
        {
            c.RenderTransformOrigin = RelativePoint.TopLeft;
            c.RenderTransform = new ScaleTransform(k, k);
            c.Arrange(new Rect(0, 0, final.Width / k, final.Height / k));
        }

        var p = TopLevel.GetTopLevel(this)?.InsetsManager?.SafeAreaPadding ?? default;
        SafePadding = new Thickness(p.Left / k, p.Top / k, p.Right / k, p.Bottom / k);
        return final;
    }
}