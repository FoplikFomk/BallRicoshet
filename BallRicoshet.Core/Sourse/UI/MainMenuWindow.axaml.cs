using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using BallRicoshet.Audio;
using BallRicoshet.Game;
using BallRicoshet.Systems;
using BallRicoshet.Systems;
using BallRicoshet.UI.Battle;
using Gondwana.Avalonia.Rendering;
using System;
using System.Threading.Tasks;

namespace BallRicoshet.UI;

public partial class MainMenuWindow : UserControl
{
    private static readonly TimeSpan SplashLogoFadeIn = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan SplashLogoScaleIn = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan SplashTextDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SplashTextFadeIn = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan SplashHold = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan PanelFadeTime = TimeSpan.FromMilliseconds(350);

    private static readonly string[] NickColors = new[]
    {
        "#FFFFFF", "#FFD700", "#7C93FF", "#FF6B6B",
        "#4ADE80", "#A855F7", "#FF8A3D", "#4AD6FF", "#FF69B4"
    };

    private BallRicoshetGame? _game;
    private DispatcherTimer? _playTimer;
    private int _playSeconds;
    private const int NickChangeCost = 100;
    private BallRicoshet.UI.Panels.BattlePanel? _battlePanel;
    private bool _fromTraining;
    private DispatcherTimer? _autosave;
    private string _lastSnapshot = "";
    private bool _fpsOn;
    private int _fpsFrames;
    private DateTime _fpsStart = DateTime.UtcNow;

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (TopLevel.GetTopLevel(this) is Window window)
        {
            window.WindowState = WindowState.Normal;
            window.Width = 960;
            window.Height = 540;

            window.AddHandler(Button.ClickEvent, (_, _) => GameAudio.Click(),
    Avalonia.Interactivity.RoutingStrategies.Bubble, true);

            window.AddHandler(
                InputElement.KeyDownEvent,
                OnRootKeyDown,
                Avalonia.Interactivity.RoutingStrategies.Tunnel
            );
        }

        _ = RunStartupSequenceAsync();
    }

    public MainMenuWindow()
    {
        InitializeComponent();
        _ = CheckUpdateAsync();
        AudioEngine.Init();

        var topBar = this.FindControl<BallRicoshet.UI.Controls.TopBar>("TopBar");
        if (topBar is not null)
        {
            topBar.AvatarClicked += (_, _) => { UpdateProfileUI(); OpenModal("ProfilePanel"); };
            topBar.ShopTabClicked += (_, _) => SwitchTab("ShopPanel");
            topBar.FightersTabClicked += (_, _) => SwitchTab("FightersPanel");
            topBar.MenuTabClicked += (_, _) => SwitchTab("MenuPanel");
            topBar.LeaderboardTabClicked += (_, _) => SwitchTab("LeaderboardPanel");
            topBar.SettingsTabClicked += (_, _) => SwitchTab("SettingsPanel");
        }
        _battlePanel = this.FindControl<BallRicoshet.UI.Panels.BattlePanel>("BattlePanel");
        if (_battlePanel is not null)
        {
            // Когда игрок проиграл или нажал "Сдаться" — возвращаем в меню
            _battlePanel.OnReturnToMenu += () =>
            {
                // 1. Скрываем бой
                _battlePanel.IsVisible = false;

                // 2. Показываем главное меню обратно
                var mainScene = this.FindControl<Control>("MainScenePanel");
                if (mainScene is not null) mainScene.IsVisible = true;

                GameAudio.PlayMusic("menu");
                // 3. Переключаем вкладку (после тренировки возвращаем к бойцам)
                SwitchTab(_fromTraining ? "FightersPanel" : "MenuPanel");
                _fromTraining = false;
            };
        }

        // Подписка на события панелей
        var menuPanel = this.FindControl<BallRicoshet.UI.Panels.MenuPanel>("MenuPanel");
        if (menuPanel is not null)
        {
            menuPanel.PlayClicked += (_, _) =>
            {
                if (_battlePanel is not null)
                {
                    // 1. Передаем выбранного бойца и способности
                    var profile = PlayerSession.CurrentProfile;
                    if (profile != null)
                    {
                        _battlePanel.PlayerFighterId = profile.SelectedFighterId ?? "pruzek";
                        _battlePanel.SelectedPassiveId = profile.SelectedPassiveId ?? "passive1";
                        _battlePanel.SelectedGadgetId = profile.SelectedGadgetId ?? "gadget1";
                    }
                    _battlePanel.TrainingMode = false;
                    // 2. Скрываем меню и показываем бой
                    var mainScene = this.FindControl<Control>("MainScenePanel");
                    if (mainScene is not null) mainScene.IsVisible = false;

                    _battlePanel.IsVisible = true;
                    GameAudio.PlayMusic("battle");
                }
                else
                {
                    StartGame();
                }
            };
            menuPanel.SeriesClicked += (_, _) => { UpdateSeriesUI(); OpenModal("SeriesPanel"); };
        }

        var settingsPanel = this.FindControl<BallRicoshet.UI.Panels.SettingsPanel>("SettingsPanel");
        if (settingsPanel is not null)
        {
            settingsPanel.LinkEmailClicked += (_, _) => Log("Link email (TODO)");
            settingsPanel.SignInClicked += (_, _) => Log("Sign in (TODO)");

            var musicSlider = settingsPanel.FindControl<Slider>("MusicSlider");
            if (musicSlider is not null)
            {
                musicSlider.Value = AudioEngine.MusicVolume * 100;
                musicSlider.PropertyChanged += (_, e) =>
                {
                    if (e.Property == Slider.ValueProperty) AudioEngine.SetMusicVolume((float)musicSlider.Value / 100f);
                };
            }
            var sfxSlider = settingsPanel.FindControl<Slider>("SfxSlider");
            if (sfxSlider is not null)
            {
                sfxSlider.Value = AudioEngine.SfxVolume * 100;
                sfxSlider.PropertyChanged += (_, e) =>
                {
                    if (e.Property == Slider.ValueProperty) AudioEngine.SetSfxVolume((float)sfxSlider.Value / 100f);
                };
            }
        }

        PlayerSession.ProfileChanged += OnProfileChanged;

        // Выбор бойца → сразу в меню
        var fightersPanel = this.FindControl<BallRicoshet.UI.Panels.FightersPanel>("FightersPanel");
        if (fightersPanel is not null)
        {
            fightersPanel.FighterSelected += () => SwitchTab("MenuPanel");
            fightersPanel.TrainRequested += StartTraining;
        }

        // Автосохранение каждые 10 сек, если что-то изменилось (монеты, кристаллы и т.д.)
        _autosave = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _autosave.Tick += (_, _) => { AutosaveIfChanged(); AudioEngine.FlushSettings(); };
        _autosave.Start();

        _playTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _playTimer.Tick += (_, _) =>
        {
            var pp = PlayerSession.CurrentProfile;
            if (pp is null || string.IsNullOrEmpty(pp.Nickname)) return;
            _playSeconds += 10;
            if (_playSeconds < 60) return;
            _playSeconds -= 60;
            pp.PlaytimeMinutes++;
            UpdateProfileUI();
        };
        _playTimer.Start();
    }
    private async Task CheckUpdateAsync()
    {
        try
        {
            var res = await UpdateChecker.CheckAsync();
            if (res.Newer == null) return;   // версия актуальна или сервер недоступен: ничего не показываем

            var info = res.Newer;
            UpdateTitle.Text = "ДОСТУПНО ОБНОВЛЕНИЕ";
            UpdateText.Text = $"Твоя версия: {UpdateChecker.CurrentVersion}   Новая: {info.Version}";
            UpdTgBtn.Click += (_, _) => UpdateChecker.Open(info.Tg);
            UpdItchBtn.Click += (_, _) => UpdateChecker.Open(info.Itch);
            UpdateButtons.IsVisible = true;
            UpdatePanel.IsVisible = true;     // панель появляется только при устаревшей версии
        }
        catch { }
    }
    private void StartTraining(string fighterId)
    {
        if (_battlePanel is null) return;

        // TrainingMode и боец ставятся ДО IsVisible = true: именно показ панели запускает бой
        _battlePanel.TrainingMode = true;
        _battlePanel.PlayerFighterId = fighterId;
        var profile = PlayerSession.CurrentProfile;
        if (profile != null)
        {
            _battlePanel.SelectedPassiveId = profile.SelectedPassiveId ?? "passive1";
            _battlePanel.SelectedGadgetId = profile.SelectedGadgetId ?? "gadget1";
        }
        _fromTraining = true;

        var mainScene = this.FindControl<Control>("MainScenePanel");
        if (mainScene is not null) mainScene.IsVisible = false;

        _battlePanel.IsVisible = true;
        GameAudio.PlayMusic("battle");
    }
    private void OnProfileChanged()
    {
        LocalProfileStore.Save(PlayerSession.CurrentProfile);
        UpdateProfileUI();
        UpdateTopBarFromProfile();
    }

    private void UpdateTopBarFromProfile()
    {
        var p = PlayerSession.CurrentProfile;
        var topBar = this.FindControl<BallRicoshet.UI.Controls.TopBar>("TopBar");
        if (p is null || topBar is null) return;

        topBar.SetNickname(p.Nickname);
        topBar.SetCurrency(p.Coins, p.Crystals);
    }
    // ==================== СОХРАНЕНИЕ / DEVICE-BOUND ====================
    // Снимок только значимых полей (без LastActiveAt, иначе он меняет снимок при каждом сохранении)
    private static string Snap(UserProfile p) =>
        $"{p.Nickname}|{p.NicknameColor}|{p.Coins}|{p.Crystals}|{p.LoginStreak}|{p.LastStreakClaimDate:o}|" +
        $"{p.SelectedFighterId}|{p.SelectedPassiveId}|{p.SelectedGadgetId}|{p.Mmr}|{p.BestMmr}|" +
        $"{p.TotalMatches}|{p.TotalWins}|{p.BestScore}|{p.PlaytimeMinutes}|{p.SelectedAbilityId}|" +
        $"{p.NicknameLastChangedAt:o}|{string.Join(",", p.FighterMatches.Select(kv => kv.Key + "=" + kv.Value))}";

    private void AutosaveIfChanged()
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null || string.IsNullOrEmpty(p.Nickname)) return;

        var snap = Snap(p);
        if (snap == _lastSnapshot && !PlayerSession.CloudDirty) return;

        _lastSnapshot = snap;
        _ = PlayerSession.SaveAsync();   // сохраняет и локально, и в облако; LastActiveAt обновит сам
    }

    /// <summary>Сопоставляет локальный профиль с облачным. Лечит «новый анонимный uid при каждом запуске».</summary>
    private async Task ReconcileWithLocalAsync()
    {
        var local = LocalProfileStore.Load();
        if (local is null) return;
        var cloud = PlayerSession.CurrentProfile;

        if (cloud is null)
        {
            // нет сети / авторизации — играем из локального сохранения
            PlayerSession.SetProfile(local.Uid, local);
            Log("Reconcile: offline, using local profile");
            return;
        }

        bool cloudIsFresh = string.IsNullOrEmpty(cloud.Nickname);               // свежий пустой аккаунт
        bool sameUid = local.Uid == cloud.Uid;
        if (cloudIsFresh || (sameUid && local.LastActiveAt > cloud.LastActiveAt))
        {
            local.Uid = cloud.Uid;                                              // дальше сохраняем в текущий uid
            PlayerSession.SetProfile(cloud.Uid, local);
            await PlayerSession.SaveAsync();
            Log("Reconcile: local profile restored into current account");
        }
    }

    /// <summary>Чиним старые/битые id бойца и пустые пассивки.</summary>
    private static void NormalizeProfile(UserProfile p)
    {
        try { BallRicoshet.UI.Battle.FighterRegistry.Get(p.SelectedFighterId); }
        catch { p.SelectedFighterId = "pruzek"; }
        if (string.IsNullOrEmpty(p.SelectedPassiveId)) p.SelectedPassiveId = "passive1";
        if (string.IsNullOrEmpty(p.SelectedGadgetId)) p.SelectedGadgetId = "gadget1";
        if (string.IsNullOrEmpty(p.SelectedAbilityId)) p.SelectedAbilityId = "ability1";
    }

    // ==================== FPS (F3) ====================
    private void OnRootKeyDown(object? sender, KeyEventArgs e)
    {
#if DEBUG
        if (e.Key == Key.F10) new MapEditorWindow().Show();
#endif
        if (e.Key == Key.F11)
        {
            if (TopLevel.GetTopLevel(this) is Window win)
            {
                if (win.WindowState == WindowState.FullScreen)
                {
                    win.WindowState = WindowState.Normal;
                    win.Width = 960;
                    win.Height = 540;
                }
                else
                {
                    win.WindowState = WindowState.FullScreen;
                }
            }

            e.Handled = true;
            return;
        }

        if (e.Key != Key.F3) return;

        _fpsOn = !_fpsOn;
        var t = this.FindControl<TextBlock>("FpsText");
        if (t is not null) t.IsVisible = _fpsOn;

        if (_fpsOn)
        {
            _fpsFrames = 0;
            _fpsStart = DateTime.UtcNow;
            TopLevel.GetTopLevel(this)?.RequestAnimationFrame(FpsFrame);
        }

        e.Handled = true;
    }

    private void FpsFrame(TimeSpan _)
    {
        if (!_fpsOn) return;
        _fpsFrames++;
        double el = (DateTime.UtcNow - _fpsStart).TotalSeconds;
        if (el >= 0.5)
        {
            var t = this.FindControl<TextBlock>("FpsText");
            if (t is not null) t.Text = $"FPS: {_fpsFrames / el:0}";
            _fpsFrames = 0;
            _fpsStart = DateTime.UtcNow;
        }
        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(FpsFrame);
    }

    // ==================== STARTUP ====================
    private async Task RunStartupSequenceAsync()
    {
        _ = ServerClock.SyncAsync();   // серверное время параллельно со входом
        Log("Startup: Auth begin");
        bool authOk = await FirebaseAuthService.SignInAnonymouslyAsync();
        Log($"Startup: Auth = {authOk}");

        if (authOk)
        {
            bool dbOk = FirebaseDatabaseService.Initialize();
            Log($"Startup: DB = {dbOk}");

            if (dbOk)
            {
                var uid = FirebaseAuthService.CurrentUserId ?? "";
                if (!string.IsNullOrEmpty(uid))
                {
                    var profile = await FirebaseDatabaseService.GetOrCreateProfileAsync(uid);

                    if (profile is not null && uid == "z5wGimrE8mbE4SaoQVVWZWzgxwjb32" && string.IsNullOrEmpty(profile.Title))
                    {
                        profile.Title = "Test-Account";
                        await FirebaseDatabaseService.SaveProfileAsync(uid, profile);
                    }

                    PlayerSession.SetProfile(uid, profile);
                    Log($"Startup: profile = {(profile != null ? profile.DisplayId : "null")}");
                }
            }
        }
        await ReconcileWithLocalAsync();
        await RunSplashAsync();
        await SwitchPanelAsync("SplashPanel", "LoadingPanel");
        await RunLoadingAsync();

        var p = PlayerSession.CurrentProfile;
        if (p is not null && !string.IsNullOrEmpty(p.Nickname))
        {
            Log($"Startup: welcome back, {p.Nickname}");
            ShowMainScene();
        }
        else
        {
            Log("Startup: new player, showing nickname panel");
            ShowNicknamePanel();
        }
    }

    private void ShowMainScene()
    {
        if (PlayerSession.CurrentProfile is { } cp) NormalizeProfile(cp);
        var loadingPanel = this.FindControl<Control>("LoadingPanel");
        var mainScene = this.FindControl<Control>("MainScenePanel");
        if (loadingPanel is not null) loadingPanel.IsVisible = false;
        if (mainScene is not null) mainScene.IsVisible = true;
        SwitchTab("MenuPanel");
        UpdateTopBarFromProfile();
        UpdateProfileUI();

        GameAudio.PlayMusic("menu");
        this.FindControl<BallRicoshet.UI.Panels.MenuPanel>("MenuPanel")?.EnterMenu();
    }

    private void ShowNicknamePanel()
    {
        var loadingPanel = this.FindControl<Control>("LoadingPanel");
        var nicknamePanel = this.FindControl<Control>("NicknamePanel");
        if (loadingPanel is not null) loadingPanel.IsVisible = false;
        if (nicknamePanel is not null) nicknamePanel.IsVisible = true;
    }

    // ==================== NICKNAME ENTRY ====================
    private async void OnNicknameConfirm(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var tb = this.FindControl<TextBox>("NicknameTextBox");
        var err = this.FindControl<TextBlock>("NicknameError");
        if (tb is null || err is null) return;

        var nick = tb.Text?.Trim() ?? "";
        if (nick.Length < 2 || nick.Length > 16) { err.Text = "2-16 characters"; return; }

        var p = PlayerSession.CurrentProfile;
        if (p is null)
        {
            p = new UserProfile
            {
                Uid = PlayerSession.CurrentUid,
                DisplayId = "LOCAL_" + Guid.NewGuid().ToString("N").Substring(0, 8),
                Nickname = nick,
                CreatedAt = DateTime.UtcNow,
                LastActiveAt = DateTime.UtcNow,
                LastLoginDate = DateTime.UtcNow,
                NicknameColor = "#FFFFFF",
                IconId = "default",
                FavoriteFighterId = "pruzek",
                SelectedFighterId = "pruzek",
            };
            PlayerSession.SetProfile(PlayerSession.CurrentUid, p);
        }
        else
        {
            p.Nickname = nick;
            PlayerSession.RaiseChanged();
        }

        await PlayerSession.SaveAsync();

        var nicknamePanel = this.FindControl<Control>("NicknamePanel");
        if (nicknamePanel is not null) nicknamePanel.IsVisible = false;

        ShowMainScene();
    }

    private void OnLoginClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        SwitchTab("SettingsPanel");
        var np = this.FindControl<Control>("NicknamePanel");
        var ms = this.FindControl<Control>("MainScenePanel");
        if (np is not null) np.IsVisible = false;
        if (ms is not null) ms.IsVisible = true;
    }

    // ==================== PANELS ====================
    private void SwitchTab(string tabName)
    {
        var tabs = new[] { "MenuPanel", "ShopPanel", "FightersPanel", "LeaderboardPanel", "SettingsPanel" };
        foreach (var name in tabs)
        {
            var t = this.FindControl<Control>(name);
            if (t is not null) t.IsVisible = (name == tabName);
        }

        var topBar = this.FindControl<BallRicoshet.UI.Controls.TopBar>("TopBar");
        if (topBar is null) return;

        string btn = tabName switch
        {
            "ShopPanel" => "TabShop",
            "FightersPanel" => "TabFighters",
            "MenuPanel" => "TabMenu",
            "LeaderboardPanel" => "TabLeaderboard",
            "SettingsPanel" => "TabSettings",
            _ => "TabMenu"
        };
        topBar.SetActiveTab(btn);
    }

    private void OpenModal(string panelName)
    {
        var p = this.FindControl<Control>(panelName);
        if (p is not null) p.IsVisible = true;
    }

    private void CloseModal(string panelName)
    {
        var p = this.FindControl<Control>(panelName);
        if (p is not null) p.IsVisible = false;
    }

    private void OnCloseProfileClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => CloseModal("ProfilePanel");
    private void OnCloseSeriesClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => CloseModal("SeriesPanel");

    // ==================== SERIES ====================
    private async void UpdateSeriesUI()
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null) return;

        var t = this.FindControl<TextBlock>("SeriesPanelText");
        var dailyText = this.FindControl<TextBlock>("DailyRewardText");
        var claimBtn = this.FindControl<Button>("ClaimDailyBtn");

        if (!ServerClock.IsSynced)
        {
            if (claimBtn is not null) claimBtn.IsEnabled = false;
            if (dailyText is not null) dailyText.Text = "Connecting to server...";
            if (await ServerClock.SyncAsync()) UpdateSeriesUI();
            else if (dailyText is not null) dailyText.Text = "No connection to server";
            return;
        }

        if (t is not null) t.Text = $"Streak: {StreakSystem.DisplayStreak(p)}";

        bool can = StreakSystem.CanClaimToday(p);
        if (claimBtn is not null) claimBtn.IsEnabled = can;
        if (dailyText is not null) dailyText.Text = can ? "Reward available!" : "Come back tomorrow!";
    }

    private async void OnClaimDailyClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null) return;

        if (!ServerClock.IsSynced && !await ServerClock.SyncAsync()) return;
        if (!StreakSystem.CanClaimToday(p)) return;

        var (coins, newStreak) = StreakSystem.ClaimDaily(p, new Random());

        await PlayerSession.SaveAsync();
        PlayerSession.RaiseChanged();

        UpdateSeriesUI();
        var dt = this.FindControl<TextBlock>("DailyRewardText");
        if (dt is not null) dt.Text = $"+{coins} coins! Streak: {newStreak}";
    }

    // ==================== PROFILE ====================
    private void UpdateProfileUI()
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null) return;

        var nick = this.FindControl<TextBlock>("ProfileNickText");
        if (nick is not null)
        {
            nick.Text = p.Nickname;
            try { nick.Foreground = new SolidColorBrush(Color.Parse(p.NicknameColor)); }
            catch { }
        }
        var dot = this.FindControl<Ellipse>("ProfileColorDot");
        if (dot is not null)
        {
            try { dot.Fill = new SolidColorBrush(Color.Parse(p.NicknameColor)); }
            catch { }
        }

        var id = this.FindControl<TextBlock>("ProfileIdText");
        if (id is not null) id.Text = $"ID: {p.DisplayId}";

        var created = this.FindControl<TextBlock>("AccountCreatedText");
        if (created is not null) created.Text = p.CreatedAt.ToLocalTime().ToString("dd.MM.yyyy");

        var matches = this.FindControl<TextBlock>("ModeMatchesText");
        if (matches is not null) matches.Text = $"Matches: {p.TotalMatches}";

        var endless = this.FindControl<TextBlock>("ModeEndlessText");
        if (endless is not null) endless.Text = $"Endless: {p.BestScore}";

        var mmr = this.FindControl<TextBlock>("ModeDuelMmrText");
        if (mmr is not null) mmr.Text = $"MMR: {p.Mmr}";

        var boss = this.FindControl<TextBlock>("ModeBossRushText");
        if (boss is not null) boss.Text = p.BossRushBest > 0 ? $"Boss Rush: {p.BossRushBest}" : "Boss Rush: -";

        var rn = this.FindControl<TextBlock>("RatingCurrentText");
        if (rn is not null) rn.Text = GetRankName(p.Mmr);

        var rr = this.FindControl<TextBlock>("RatingRecordText");
        if (rr is not null) rr.Text = $"Best MMR: {p.BestMmr}";

        var pt = this.FindControl<TextBlock>("AccountPlaytimeText");
        if (pt is not null)
        {
            int m = p.PlaytimeMinutes;
            pt.Text = m < 60 ? $"{m} min" : $"{m / 60} h {m % 60} min";
        }
    }

    private string GetRankName(int mmr) => mmr switch
    {
        < 500 => "Recruit",
        < 1500 => "Fighter",
        < 2500 => "Hardened",
        < 4000 => "Veteran",
        < 5500 => "Lord",
        < 7000 => "Elite",
        < 9000 => "Legend",
        < 11000 => "Master",
        _ => "Grandmaster"
    };

    private void OnChangeIconClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Log("Change icon");
    // ==================== NICK COLOR PICKER ====================
    private bool _presetsBuilt;

    private void OnChangeColorClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var p = PlayerSession.CurrentProfile;
        var view = this.FindControl<ColorView>("NickColorView");
        var overlay = this.FindControl<Control>("ColorPickerOverlay");
        var preview = this.FindControl<TextBlock>("ColorPreviewText");
        if (p is null || view is null || overlay is null) return;

        view.ColorChanged -= OnNickColorChanged;     // не реагируем на программную установку цвета
        try { view.Color = Color.Parse(p.NicknameColor); }
        catch { view.Color = Colors.White; }
        view.ColorChanged += OnNickColorChanged;

        if (preview is not null)
        {
            preview.Text = p.Nickname;
            preview.Foreground = new SolidColorBrush(EnsureReadable(view.Color));
        }

        BuildColorPresets(view);
        overlay.IsVisible = true;
    }

    private void BuildColorPresets(ColorView view)
    {
        if (_presetsBuilt) return;
        var host = this.FindControl<WrapPanel>("ColorPresets");
        if (host is null) return;

        foreach (var hex in NickColors)
        {
            var c = Color.Parse(hex);
            var b = new Button
            {
                Width = 32,
                Height = 32,
                Margin = new Thickness(4),
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush(c),
                BorderBrush = Brushes.Gray,
                BorderThickness = new Thickness(1),
            };
            b.Click += (_, _) => view.Color = c;     // сработает ColorChanged → обновится превью
            host.Children.Add(b);
        }
        _presetsBuilt = true;
    }

    private void OnNickColorChanged(object? sender, ColorChangedEventArgs e)
    {
        var c = EnsureReadable(e.NewColor);
        var preview = this.FindControl<TextBlock>("ColorPreviewText");
        if (preview is not null) preview.Foreground = new SolidColorBrush(c);
    }

    private async void OnApplyNickColor(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var p = PlayerSession.CurrentProfile;
        var view = this.FindControl<ColorView>("NickColorView");
        var overlay = this.FindControl<Control>("ColorPickerOverlay");
        if (p is null || view is null) return;

        var c = EnsureReadable(view.Color);
        p.NicknameColor = $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        if (overlay is not null) overlay.IsVisible = false;
        PlayerSession.RaiseChanged();                 // обновит ник в профиле и в верхней панели
        await PlayerSession.SaveAsync();
    }

    private void OnCancelNickColor(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var overlay = this.FindControl<Control>("ColorPickerOverlay");
        if (overlay is not null) overlay.IsVisible = false;
    }

    /// <summary>Слишком тёмные цвета осветляем, иначе ник сольётся с тёмным фоном.</summary>
    private static Color EnsureReadable(Color c)
    {
        double lum = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        if (lum >= 70) return Color.FromRgb(c.R, c.G, c.B);

        double k = (70 - lum) / (255 - lum);          // подмешиваем белый до яркости 70
        byte F(byte v) => (byte)Math.Round(v + (255 - v) * k);
        return Color.FromRgb(F(c.R), F(c.G), F(c.B));
    }

    private static bool NickChangeIsFree(UserProfile p)
    => p.NicknameLastChangedAt is null || (ServerClock.UtcNow - p.NicknameLastChangedAt.Value).TotalDays >= 30;

    private async void OnChangeNicknameClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var p = PlayerSession.CurrentProfile;
        if (p is null) return;

        var err = this.FindControl<TextBlock>("ProfileErrorText");
        if (!ServerClock.IsSynced && !await ServerClock.SyncAsync())
        {
            if (err is not null) err.Text = "No connection to server";
            return;
        }
        if (err is not null) err.Text = "";

        this.FindControl<TextBox>("NickChangeBox")!.Text = p.Nickname;
        this.FindControl<TextBlock>("NickChangeError")!.Text = "";
        this.FindControl<TextBlock>("NickChangeInfo")!.Text = NickChangeIsFree(p)
            ? "Free change"
            : $"Free in {(int)Math.Ceiling(30 - (ServerClock.UtcNow - p.NicknameLastChangedAt!.Value).TotalDays)} days. Now: {NickChangeCost} coins";
        this.FindControl<Control>("NickChangeOverlay")!.IsVisible = true;
    }

    private async void OnNickChangeConfirm(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var p = PlayerSession.CurrentProfile;
        var err = this.FindControl<TextBlock>("NickChangeError");
        var box = this.FindControl<TextBox>("NickChangeBox");
        if (p is null || err is null || box is null) return;

        var nick = box.Text?.Trim() ?? "";
        if (nick.Length < 2 || nick.Length > 16) { err.Text = "2-16 characters"; return; }
        if (nick == p.Nickname) { err.Text = "Same nickname"; return; }

        if (!NickChangeIsFree(p))
        {
            if (p.Coins < NickChangeCost) { err.Text = $"Need {NickChangeCost} coins"; return; }
            p.Coins -= NickChangeCost;
        }

        p.Nickname = nick;
        p.NicknameLastChangedAt = ServerClock.UtcNow;
        this.FindControl<Control>("NickChangeOverlay")!.IsVisible = false;

        PlayerSession.RaiseChanged();
        await PlayerSession.SaveAsync();
    }

    private void OnNickChangeCancel(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        => this.FindControl<Control>("NickChangeOverlay")!.IsVisible = false;

    private void OnCustomizeCardClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Log("Customize card");

    // ==================== SPLASH / LOADING ====================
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

    private async Task RunLoadingAsync()
    {
        var percent = this.FindControl<TextBlock>("LoadingPercentText");
        var status = this.FindControl<TextBlock>("LoadingStatusText");
        var fill = this.FindControl<Border>("LoadingProgressFill");

        const double BarWidth = 640.0;

        var steps = new (int P, string S, int D)[]
        {
            (5, "Initializing...", 150),
            (15, "Loading resources...", 200),
            (35, "Loading textures...", 250),
            (55, "Loading sounds...", 200),
            (75, "Preparing physics...", 250),
            (90, "Preparing arena...", 200),
            (100, "Ready!", 350),
        };

        foreach (var s in steps)
        {
            if (percent is not null) percent.Text = $"{s.P}%";
            if (status is not null) status.Text = s.S;
            if (fill is not null) fill.Width = BarWidth * s.P / 100.0;
            await Task.Delay(s.D);
        }
    }

    private async Task SwitchPanelAsync(string fromName, string toName)
    {
        var from = this.FindControl<Control>(fromName);
        var to = this.FindControl<Control>(toName);
        if (from is null || to is null) return;

        var fo = new Animation
        {
            Duration = PanelFadeTime,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 1d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 0d) } }
            }
        };
        await fo.RunAsync(from);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            from.IsVisible = false;
            from.Opacity = 1;
            to.IsVisible = true;
            to.Opacity = 0;
        });

        var fi = new Animation
        {
            Duration = PanelFadeTime,
            FillMode = FillMode.Forward,
            Children =
            {
                new KeyFrame { Cue = new Cue(0d), Setters = { new Setter(OpacityProperty, 0d) } },
                new KeyFrame { Cue = new Cue(1d), Setters = { new Setter(OpacityProperty, 1d) } }
            }
        };
        await fi.RunAsync(to);
    }

    // ==================== GAME ====================
    private void OnGameMenuClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => StopGame();

    private async void StartGame()
    {
        try
        {
            var gameLoadingPanel = this.FindControl<Control>("GameLoadingPanel");
            var gamePanel = this.FindControl<Control>("GamePanel");
            var surfaceHost = this.FindControl<Grid>("GameSurfaceHost");
            if (gameLoadingPanel is null || gamePanel is null || surfaceHost is null) return;

            gameLoadingPanel.IsVisible = true;
            await Task.Delay(600);

            var rs = new AvaloniaBitmapRenderSurfaceControl();
            surfaceHost.Children.Clear();
            surfaceHost.Children.Add(rs);

            gameLoadingPanel.IsVisible = false;
            gamePanel.IsVisible = true;

            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            await Task.Delay(100);

            _game = new BallRicoshetGame(rs);
            _game.Initialize(null, null, Microsoft.Extensions.Logging.LogLevel.Warning);
        }
        catch (Exception ex) { Log("StartGame EX: " + ex); }
    }

    private void StopGame()
    {
        try
        {
            if (_game is not null) { _game.Dispose(); _game = null; }
            var gamePanel = this.FindControl<Control>("GamePanel");
            var surfaceHost = this.FindControl<Grid>("GameSurfaceHost");
            if (surfaceHost is not null) surfaceHost.Children.Clear();
            if (gamePanel is not null) gamePanel.IsVisible = false;
        }
        catch (Exception ex) { Log("StopGame EX: " + ex); }
    }

    // ==================== LOG ====================
    private static readonly string LogPath = System.IO.Path.Combine(AppContext.BaseDirectory, "startup_log.txt");
    private static void Log(string line) => AppLog.Write(line);
}