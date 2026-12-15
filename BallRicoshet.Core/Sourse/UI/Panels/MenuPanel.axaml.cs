using System;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BallRicoshet.GifAnim;
using BallRicoshet.Systems;
using Avalonia.Input;
using BallRicoshet.Audio;

namespace BallRicoshet.UI.Panels;

public partial class MenuPanel : UserControl
{
    public event EventHandler? PlayClicked;
    public event EventHandler? SeriesClicked;

    private string? _shownFighterId;
    private bool _ready;   // фразы включаются, только когда меню уже показано

    public MenuPanel()
    {
        InitializeComponent();
        PlayerSession.ProfileChanged += OnProfileChanged;
        UpdateSelectedFighter();

        var p = PlayerSession.CurrentProfile;
        if (p != null)
        {
            _shownFighterId = p.SelectedFighterId ?? "pruzek";
            PlayFighterGif(_shownFighterId);
        }
    }

    private void OnProfileChanged()
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null) return;

        var text = this.FindControl<TextBlock>("SeriesButtonText");
        if (text is not null) text.Text = $"Series: {StreakSystem.DisplayStreak(p)}";

        string id = p.SelectedFighterId ?? "pruzek";
        bool changed = id != _shownFighterId;
        _shownFighterId = id;

        UpdateSelectedFighter();
        if (changed)
        {
            PlayFighterGif(id);
            if (_ready) GameAudio.MenuVoice(id);
        }
    }

    private void PlayFighterGif(string id)
    {
        bool ok = GifPlayer.TryPlay(SelectionAnimImage,
            $"avares://BallRicoshet/assets/fighters/{id}_anim.gif", false);
        SelectionAnimOverlay.IsVisible = ok;
        SelectionAnimOverlay.IsHitTestVisible = false;
    }

    private void UpdateSelectedFighter()
    {
        var p = PlayerSession.CurrentProfile;
        if (p == null) return;

        string fighterId = p.SelectedFighterId ?? "pruzek";
        string name = fighterId.ToUpper(); ;

        var nameText = this.FindControl<TextBlock>("FighterNameText");
        if (nameText != null) nameText.Text = name;

        int m = RankSystem.GetMatches(p, fighterId);
        FighterRankImage.Source = RankSystem.LoadShield(m);
        FighterLevelText.Text = m.ToString();
    }
    /// <summary>Главное меню показано: фраза бойца при входе в игру.</summary>
    public void EnterMenu()
    {
        _ready = true;
        GameAudio.MenuVoice(PlayerSession.CurrentProfile?.SelectedFighterId ?? "pruzek");
    }

    private void OnFighterClicked(object? sender, PointerPressedEventArgs e)
        => GameAudio.MenuVoice(PlayerSession.CurrentProfile?.SelectedFighterId ?? "pruzek");
    private void OnPlayClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => PlayClicked?.Invoke(this, EventArgs.Empty);

    private void OnSeriesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => SeriesClicked?.Invoke(this, EventArgs.Empty);
}