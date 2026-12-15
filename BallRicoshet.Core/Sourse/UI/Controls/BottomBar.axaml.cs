using System;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace BallRicoshet.UI.Controls;

public partial class BottomBar : UserControl
{
    public event EventHandler? PlayClicked;

    public BottomBar()
    {
        InitializeComponent();

        var play = this.FindControl<Button>("PlayButton");
        if (play is not null) play.Click += (_, _) => PlayClicked?.Invoke(this, EventArgs.Empty);

        Load("PlayIcon", "assets/ui/icons/icon_play.png");
    }

    private void Load(string imageName, string relativePath)
    {
        var img = this.FindControl<Image>(imageName);
        if (img is null) return;
        try
        {
            var uri = new Uri("avares://BallRicoshet/" + relativePath);
            if (AssetLoader.Exists(uri))
                img.Source = new Bitmap(AssetLoader.Open(uri));
        }
        catch { }
    }

    private void OnPlayClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { }
}