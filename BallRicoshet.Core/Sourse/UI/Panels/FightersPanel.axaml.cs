using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BallRicoshet.GifAnim;
using BallRicoshet.Systems;
using BallRicoshet.UI.Battle;
using BallRicoshet.UI.Controls;
using System;
using System.Threading.Tasks;
using BallRicoshet.Audio;

namespace BallRicoshet.UI.Panels;

public partial class FightersPanel : UserControl
{
    public event Action? FighterSelected;
    public event Action<string>? TrainRequested;

    private void OnTrainClicked(object? sender, RoutedEventArgs e)
    {
        GifPlayer.Stop(DetailAnimImage);
        FighterDetailOverlay.IsVisible = false;
        TrainRequested?.Invoke(_currentSelectedId);
    }
    private string _currentSelectedId = "pruzek";
    private Button[] _choiceBtns = Array.Empty<Button>();

    public FightersPanel()
    {
        InitializeComponent();
        _choiceBtns = new[] { Ability1Btn, Ability2Btn, Passive1Btn, Passive2Btn };
        UpdateCardsData();
        PlayerSession.ProfileChanged += UpdateCardsData;
    }

    private static int Matches(string id) => RankSystem.GetMatches(PlayerSession.CurrentProfile, id);

    private void UpdateCardsData()
    {
        if (PlayerSession.CurrentProfile == null) return;

        int pz = Matches("pruzek"), br = Matches("brooks"), rk = Matches("reiko");
        UpdateTrophyImage(PruzekTrophy, pz);
        UpdateTrophyImage(BrooksTrophy, br);
        UpdateTrophyImage(ReikoTrophy, rk);
        PruzekMatches.Text = pz.ToString();
        BrooksMatches.Text = br.ToString();
        ReikoMatches.Text = rk.ToString();
    }

    private void UpdateTrophyImage(Image img, int matches) => img.Source = RankSystem.LoadShield(matches);

    private void OnOpenPruzekDetails(object? sender, RoutedEventArgs e)
    {
        OpenDetails("pruzek", "Прузек", "Assassin", 8000, 1500, 6.5f, "Невидимка", Matches("pruzek"));
    }

    private void OnOpenBrooksDetails(object? sender, RoutedEventArgs e)
    {
        OpenDetails("brooks", "Брукс", "Tank", 10000, 1800, 5.5f, "Боевая арена", Matches("brooks"));
    }
    private void OnOpenReikoDetails(object? sender, RoutedEventArgs e)
    {
        OpenDetails("reiko", "Рейко", "Shooter", 7500, 1850, 6.2f, "Мишень", Matches("reiko"));
    }
    private void OpenDetails(string id, string name, string cls, int hp, int dmg, float speed, string ult, int matches)
    {
        _currentSelectedId = id;

        DetailName.Text = name;
        DetailClass.Text = cls;
        DetailHp.Text = hp.ToString();
        DetailDamage.Text = dmg.ToString();
        DetailSpeed.Text = speed.ToString();
        DetailUltName.Text = $"Ульта: {ult}";
        DetailMatches.Text = $"Боёв: {matches}";
        UpdateTrophyImage(DetailTrophy, matches);

        DetailFighterImage.Source = null;

        var def = FighterRegistry.Get(id);
        bool pz = id == "pruzek";
        Ability1Btn.Content = def.Ability1.Name;
        Ability2Btn.Content = def.Ability2.Name;
                Passive1Btn.Content = id switch { "pruzek" => "Рывок при ульте", "reiko" => "Высокое напряжение", _ => "Огонёк" };
        Passive2Btn.Content = id switch { "pruzek" => "Лечение в невидимости", "reiko" => "Третий удар", _ => "Гладиаторская серия" };
        RefreshChoiceButtons();
        GameAudio.MenuVoice(id);
        GifPlayer.TryPlay(DetailAnimImage, $"avares://BallRicoshet/assets/fighters/{id}_anim.gif", false);
        FighterDetailOverlay.IsVisible = true;
    }
    private void RefreshChoiceButtons()
    {
        var p = PlayerSession.CurrentProfile;
        if (p == null) return;
        foreach (var b in _choiceBtns)
        {
            string tag = (string)b.Tag!;
            bool on = tag.StartsWith("ability") ? p.SelectedAbilityId == tag
            : p.SelectedPassiveId == tag;
            b.Background = new SolidColorBrush(Color.Parse(on ? "#4ADE80" : "#2A3143"));
            b.Foreground = on ? Brushes.Black : Brushes.White;
        }
        PassiveDesc.Text = (_currentSelectedId, p.SelectedPassiveId) switch
        {
            ("pruzek", "passive1") => "Рывок вперёд при включении ульты.",
            ("pruzek", "passive2") => "Лечение 350 HP/сек, пока невидим.",
            ("brooks", "passive1") => "Стены арены поджигают врага: 550 урона/сек, 3 сек, не стакается.",
            ("brooks", "passive2") => "Серия ударов: 2-й +10%, 3-й +20%, 4-й +20% и оглушение 0,4 сек.",
            ("reiko", "passive1") => "Рикошетный выстрел наносит на 10% больше урона.",
            ("reiko", "passive2") => "Каждое 3-е попадание по цели: усиленный выстрел и оглушение 0,5 сек.",
            _ => "",
        };
    }

    private async void OnPick(object? sender, RoutedEventArgs e)
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null || sender is not Button b) return;
        string tag = (string)b.Tag!;
        if (tag.StartsWith("ability")) p.SelectedAbilityId = tag;
        else p.SelectedPassiveId = tag;
        RefreshChoiceButtons();
        await PlayerSession.SaveAsync();
    }
    private void OnCloseDetails(object? sender, RoutedEventArgs e)
    {
        GifPlayer.Stop(DetailAnimImage);
        FighterDetailOverlay.IsVisible = false;
    }

    private async void OnSelectCurrentFighter(object? sender, RoutedEventArgs e)
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null) return;

        p.SelectedFighterId = _currentSelectedId;

        await PlayerSession.SaveAsync();
        PlayerSession.RaiseChanged();

        FighterDetailOverlay.IsVisible = false;
        FighterSelected?.Invoke();
    }
}