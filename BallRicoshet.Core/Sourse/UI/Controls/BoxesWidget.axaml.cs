using System;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace BallRicoshet.UI.Controls;

public partial class BoxesWidget : UserControl
{
    public BoxesWidget()
    {
        InitializeComponent();

        Load("Box1", "assets/ui/icons/box.png");
        Load("Box2", "assets/ui/icons/box.png");
        Load("Box3", "assets/ui/icons/box.png");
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
}