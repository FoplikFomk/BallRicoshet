using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using BallRicoshet.UI;
using System;
using System.IO;

namespace BallRicoshet;

public partial class App : Avalonia.Application
{
    private static readonly string LogPath =
        Path.Combine(AppContext.BaseDirectory, "startup_log.txt");

    public override void Initialize()
    {
        Log("App.Initialize: begin");
        AvaloniaXamlLoader.Load(this);
        Log("App.Initialize: XAML loaded");
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Window
            {
                Content = new MainMenuWindow(),

                // Обычное окно Windows
                Width = 960,
                Height = 540,
                MinWidth = 640,
                MinHeight = 360,

                WindowState = WindowState.Normal,
                SystemDecorations = SystemDecorations.Full,
                CanResize = true,

                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = Avalonia.Media.Brushes.Black,
                Title = "Ball Ricoshet",
            };
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = new MainMenuWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void Log(string line)
    {
        try { File.AppendAllText(LogPath, line + Environment.NewLine); }
        catch { }
    }
}