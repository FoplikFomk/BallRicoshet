using Avalonia.Controls;
using Avalonia.Media.Imaging;
using System.IO;

namespace BallRicoshet.UI;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        LoadSplashImage();
    }

    private void LoadSplashImage()
    {
        var image = this.FindControl<Image>("SplashImage");
        // Ищем файл относительно выходной папки
        string splashPath = Path.Combine("assets", "splash.png");

        if (File.Exists(splashPath))
        {
            using var stream = File.OpenRead(splashPath);
            image.Source = new Bitmap(stream);
        }
        else
        {
            // Если файла нет, ставим заглушку, чтобы не упало
            System.Diagnostics.Debug.WriteLine($"SPLASH ERROR: Файл не найден: {splashPath}");
        }
    }
}