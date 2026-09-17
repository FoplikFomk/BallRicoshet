using System;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace BallRicoshet.UI;

public partial class MainMenuWindow : Window
{
    // ---- “‡ÈÏËÌ„Ë splash ----
    private static readonly TimeSpan SplashLogoFadeIn = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan SplashLogoScaleIn = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan SplashTextDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SplashTextFadeIn = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SplashHold = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan PanelFadeTime = TimeSpan.FromMilliseconds(350);

    public MainMenuWindow()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _ = RunStartupSequenceAsync();
    }

    private async Task RunStartupSequenceAsync()
    {
        await RunSplashAsync();
        await SwitchPanelAsync("SplashPanel", "LoadingPanel");
        await RunLoadingAsync();
        await SwitchPanelAsync("LoadingPanel", "MenuPanel");
    }

    // ---------------- SPLASH ----------------

    private async Task RunSplashAsync()
    {
        var logo = this.FindControl<Image>("SplashLogo");
        var text = this.FindControl<TextBlock>("SplashStudioText");

        if (logo is not null)
        {
            var fade = new Animation
            {
                Duration = SplashLogoFadeIn,
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 1d) } }
                }
            };
            var scale = new Animation
            {
                Duration = SplashLogoScaleIn,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(ScaleTransform.ScaleXProperty, 0.85d), new Setter(ScaleTransform.ScaleYProperty, 0.85d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(ScaleTransform.ScaleXProperty, 1.00d), new Setter(ScaleTransform.ScaleYProperty, 1.00d) } }
                }
            };
            await Task.WhenAll(fade.RunAsync(logo), scale.RunAsync(logo));
        }

        await Task.Delay(SplashTextDelay);

        if (text is not null)
        {
            var fade = new Animation
            {
                Duration = SplashTextFadeIn,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 1d) } }
                }
            };
            var slide = new Animation
            {
                Duration = SplashTextFadeIn,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(TranslateTransform.YProperty, 30d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(TranslateTransform.YProperty, 0d) } }
                }
            };
            await Task.WhenAll(fade.RunAsync(text), slide.RunAsync(text));
        }

        await Task.Delay(SplashHold);
    }

    // ---------------- LOADING ----------------

    private async Task RunLoadingAsync()
    {
        var percentText = this.FindControl<TextBlock>("LoadingPercentText");
        var statusText = this.FindControl<TextBlock>("LoadingStatusText");
        var fill = this.FindControl<Border>("LoadingProgressFill");

        const double BarWidth = 640.0;

        var steps = new (int Percent, string Status, int DelayMs)[]
        {
            (5,   "Initializing...", 150),
            (15,  "Loading resources...", 200),
            (35,  "Loading textures...", 250),
            (55,  "Loading audio...", 200),
            (75,  "Preparing physics...", 250),
            (90,  "Preparing arena...", 200),
            (100, "Ready!", 350),
        };

        foreach (var step in steps)
        {
            if (percentText is not null)
                percentText.Text = $"{step.Percent}%";
            if (statusText is not null)
                statusText.Text = step.Status;
            if (fill is not null)
                fill.Width = BarWidth * step.Percent / 100.0;

            await Task.Delay(step.DelayMs);
        }
    }

    // ---------------- œ≈–≈ Àﬁ◊≈Õ»≈ œ¿Õ≈À≈… ----------------

    private async Task SwitchPanelAsync(string fromName, string toName)
    {
        var from = this.FindControl<Control>(fromName);
        var to = this.FindControl<Control>(toName);
        if (from is null || to is null) return;

        var fadeOut = new Animation
        {
            Duration = PanelFadeTime,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 1d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0d) } }
            }
        };
        await fadeOut.RunAsync(from);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            from.IsVisible = false;
            from.Opacity = 1;
            to.IsVisible = true;
            to.Opacity = 0;
        });

        var fadeIn = new Animation
        {
            Duration = PanelFadeTime,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 1d) } }
            }
        };
        await fadeIn.RunAsync(to);
    }

    // ---------------- Œ“ –€“»≈ œ¿Õ≈À≈… ----------------

    private void OpenPanel(string name)
    {
        var panel = this.FindControl<Control>(name);
        if (panel is null) return;
        panel.IsVisible = true;
        panel.Opacity = 1;
    }

    private void ClosePanel(string name)
    {
        var panel = this.FindControl<Control>(name);
        if (panel is null) return;
        panel.IsVisible = false;
    }

    // ---------------- Œ¡–¿¡Œ“◊» »  ÕŒœŒ  Ã≈Õﬁ ----------------

    private void OnPlayClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        // TODO: ÔÂÂıÓ‰ ‚ Ë„Ó‚Û˛ ÒˆÂÌÛ. œÓÍ‡ ó Á‡„ÎÛ¯Í‡.
        Console.WriteLine("[Menu] PLAY clicked");
    }

    private void OnProfileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => OpenPanel("ProfilePanel");

    private void OnShopClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => OpenPanel("ShopPanel");

    private void OnFightersClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => OpenPanel("FightersPanel");

    private void OnSeriesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => OpenPanel("SeriesPanel");

    private void OnSettingsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => OpenPanel("SettingsPanel");

    private void OnLeaderboardClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => OpenPanel("LeaderboardPanel");

    // ---------------- Œ¡–¿¡Œ“◊» »  –≈—“» Œ¬ ----------------

    private void OnCloseProfileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => ClosePanel("ProfilePanel");

    private void OnCloseShopClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => ClosePanel("ShopPanel");

    private void OnCloseFightersClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => ClosePanel("FightersPanel");

    private void OnCloseSeriesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => ClosePanel("SeriesPanel");

    private void OnCloseSettingsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => ClosePanel("SettingsPanel");

    private void OnCloseLeaderboardClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => ClosePanel("LeaderboardPanel");
}