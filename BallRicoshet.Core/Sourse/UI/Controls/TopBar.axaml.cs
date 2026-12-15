using System;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace BallRicoshet.UI.Controls;

public partial class TopBar : UserControl
{
    public event EventHandler? AvatarClicked;
    public event EventHandler? ShopTabClicked;
    public event EventHandler? FightersTabClicked;
    public event EventHandler? MenuTabClicked;
    public event EventHandler? LeaderboardTabClicked;
    public event EventHandler? SettingsTabClicked;

    public TopBar()
    {
        InitializeComponent();

        Bind("AvatarBtn", () => AvatarClicked?.Invoke(this, EventArgs.Empty));
        Bind("TabShop", () => ShopTabClicked?.Invoke(this, EventArgs.Empty));
        Bind("TabFighters", () => FightersTabClicked?.Invoke(this, EventArgs.Empty));
        Bind("TabMenu", () => MenuTabClicked?.Invoke(this, EventArgs.Empty));
        Bind("TabLeaderboard", () => LeaderboardTabClicked?.Invoke(this, EventArgs.Empty));
        Bind("TabSettings", () => SettingsTabClicked?.Invoke(this, EventArgs.Empty));

        Load("AvatarImage", "assets/ui/icons/icon_profile.png");
        Load("CoinImage", "assets/ui/icons/coin.png");
        Load("CrystalImage", "assets/ui/icons/crystal.png");
        Load("ShopIcon", "assets/ui/icons/icon_shop.png");
        Load("FightersIcon", "assets/ui/icons/icon_fighters.png");
        Load("MenuIcon", "assets/ui/icons/icon_menu.png");
        Load("LeaderboardIcon", "assets/ui/icons/icon_leaderboard.png");
        Load("SettingsIcon", "assets/ui/icons/icon_settings.png");
    }

    private void Bind(string name, Action onClick)
    {
        var b = this.FindControl<Button>(name);
        if (b is not null) b.Click += (_, _) => onClick();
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

    public void SetActiveTab(string tabName)
    {
        var tabs = new[] { "TabShop", "TabFighters", "TabMenu", "TabLeaderboard", "TabSettings" };
        foreach (var name in tabs)
        {
            var b = this.FindControl<Button>(name);
            if (b is null) continue;

            if (name == tabName)
            {
                if (!b.Classes.Contains("active")) b.Classes.Add("active");
            }
            else
            {
                b.Classes.Remove("active");
            }
        }
    }
    public void SetNickname(string nickname)
    {
        var nickText = this.FindControl<TextBlock>("NickText");
        if (nickText is not null)
            nickText.Text = nickname;
    }
    public void SetCurrency(int coins, int crystals)
    {
        var coinText = this.FindControl<TextBlock>("CoinText");
        if (coinText is not null) coinText.Text = coins.ToString();

        var crystalText = this.FindControl<TextBlock>("CrystalText");
        if (crystalText is not null) crystalText.Text = crystals.ToString();
    }

    private void OnAvatarClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { }
    private void OnTabShop(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { }
    private void OnTabFighters(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { }
    private void OnTabMenu(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { }
    private void OnTabLeaderboard(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { }
    private void OnTabSettings(object? sender, Avalonia.Interactivity.RoutedEventArgs e) { }
}