using Android.App;
using Android.Content.PM;
using Android.OS;
using Avalonia;
using Avalonia.Android;
using Avalonia.Media;

namespace BallRicoshet.Android;

[Activity(
    Label = "Ball Ricoshet",
    Theme = "@style/MyTheme.NoActionBar",
    Icon = "@mipmap/ic_launcher",
    MainLauncher = true,
    ScreenOrientation = ScreenOrientation.Landscape,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
public class MainActivity : AvaloniaMainActivity<App>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        return base.CustomizeAppBuilder(builder)
            .With(new FontManagerOptions
            {
                // Заставляем Avalonia использовать встроенный шрифт, чтобы не было квадратов
                DefaultFamilyName = "avares://Avalonia.Fonts.Inter/Assets/Inter-Regular.ttf#Inter",
                FontFallbacks = new[] { new FontFallback { FontFamily = new FontFamily("Roboto") } }
            });
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(28) && Window?.Attributes is { } lp)
        {
            lp.LayoutInDisplayCutoutMode = global::Android.Views.LayoutInDisplayCutoutMode.ShortEdges;
            Window.Attributes = lp;
        }
        Window?.SetBackgroundDrawable(
            new global::Android.Graphics.Drawables.ColorDrawable(global::Android.Graphics.Color.Black));

        base.OnCreate(savedInstanceState);
        HideSystemBars();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus) HideSystemBars();
    }

    private void HideSystemBars()
    {
        if (Window is null) return;

        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            Window.SetDecorFitsSystemWindows(false);
            var c = Window.InsetsController;
            if (c is not null)
            {
                c.Hide(global::Android.Views.WindowInsets.Type.SystemBars());
                c.SystemBarsBehavior = (int)global::Android.Views.WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
            }
        }
        else
        {
#pragma warning disable CA1422
            Window.DecorView.SystemUiVisibility = (global::Android.Views.StatusBarVisibility)(int)(
                global::Android.Views.SystemUiFlags.LayoutStable |
                global::Android.Views.SystemUiFlags.LayoutHideNavigation |
                global::Android.Views.SystemUiFlags.LayoutFullscreen |
                global::Android.Views.SystemUiFlags.HideNavigation |
                global::Android.Views.SystemUiFlags.Fullscreen |
                global::Android.Views.SystemUiFlags.ImmersiveSticky);
#pragma warning restore CA1422
        }
    }
}