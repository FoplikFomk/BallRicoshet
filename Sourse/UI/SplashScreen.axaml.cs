using System;
using System.Threading.Tasks;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace BallRicoshet.UI;

public partial class SplashScreen : Window
{
    // Тайминги (можно крутить одним местом)
    private static readonly TimeSpan LogoFadeIn = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan LogoScaleIn = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan TextDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan TextFadeIn = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan FadeOutTime = TimeSpan.FromMilliseconds(400);

    public SplashScreen()
    {
        InitializeComponent();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _ = RunIntroAsync();
    }

    private async Task RunIntroAsync()
    {
        var logo = this.FindControl<Image>("LogoImage");
        var text = this.FindControl<TextBlock>("StudioText");

        // 1) Логотип: fade + лёгкий scale
        if (logo is not null)
        {
            var fade = new Animation
            {
                Duration = LogoFadeIn,
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 1d) } }
                }
            };

            var scale = new Animation
            {
                Duration = LogoScaleIn,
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

        // 2) Пауза
        await Task.Delay(TextDelay);

        // 3) Текст студии: fade + всплытие
        if (text is not null)
        {
            var textFade = new Animation
            {
                Duration = TextFadeIn,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 1d) } }
                }
            };

            var textSlide = new Animation
            {
                Duration = TextFadeIn,
                Easing = new CubicEaseOut(),
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(TranslateTransform.YProperty, 20d) } },
                    new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(TranslateTransform.YProperty, 0d) } }
                }
            };

            await Task.WhenAll(textFade.RunAsync(text), textSlide.RunAsync(text));
        }

        // 4) Держим и уходим в меню
        await Task.Delay(HoldTime);
        GoToMainMenu();
    }

    private async void GoToMainMenu()
    {
        // Fade-out всего окна
        var fadeOut = new Animation
        {
            Duration = FadeOutTime,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 1d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0d) } }
            }
        };
        await fadeOut.RunAsync(this);

        var menu = new MainMenuWindow();
        menu.Show();
        Close();
    }
}