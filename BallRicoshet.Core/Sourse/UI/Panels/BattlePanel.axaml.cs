using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using BallRicoshet.Systems;
using BallRicoshet.UI.Battle;
using BallRicoshet.Audio;
using System.Collections.Generic;
using Avalonia.Platform;
using Avalonia.Media.Imaging;

namespace BallRicoshet.UI.Panels;

public partial class BattlePanel : UserControl
{
    public event Action? OnReturnToMenu;

    public string PlayerFighterId { get; set; } = "pruzek";
    public string SelectedPassiveId { get; set; } = "passive1";
    public string SelectedGadgetId { get; set; } = "gadget1";
    public string SelectedAbilityId { get; set; } = "ability1";
    public string BotFighterId { get; set; } = "pruzek";

    /// <summary>Сколько секунд ищем живого соперника, потом играем с ботом.
    /// Render просыпается 30–60 сек, поэтому запас больше 30.</summary>
    private const int SearchTimeoutSeconds = 60;
    private const int BotButtonDelaySeconds = 1;
    private static readonly string[] BotPool = { "pruzek", "brooks", "reiko" };   // новый боец → добавь id сюда
    public bool TrainingMode { get; set; }     // ставит панель бойца перед показом
    private int _trainKind;                     // 0 манекен, 1 бегающий манекен, 2+ живые боты из BotPool
    private float _trainNoHit = 99f, _trainPrevHp, _trainDmg, _trainTime;
    private float _lastMyHp;
    private string TrainName(int k) => k == 0 ? "Манекен" : k == 1 ? "Бегающий манекен" : "Бот " + BotPool[k - 2];

    private BattleWorld? _world;
    private Fighter? _player, _enemy;
    private readonly PlayerController _input = new();
    private readonly Stopwatch _clock = new();
    private int _loopGen;
    private double _lastTime;
    private Point _mouse;
    private bool _attached, _resultShown;

    private NetworkManager? _net;
    private CancellationTokenSource? _searchCts;
    private int _gen;                       // номер текущего боя: отсекает "поздние" async-колбэки
    private bool _opponentLeft, _connectionLost;
    private SkillSlot? _hoverSlot;
    private readonly List<StatusView> _hudSt = new();
    private readonly List<StatusChip> _chips = new();
    private string _chipSig = "";
    private static readonly Dictionary<string, Bitmap?> PortraitCache = new();
    private static readonly IBrush GrayBrush = Brush.Parse("#8993AA");

    private SkillTile _tAttack = null!, _tA1 = null!, _tA2 = null!, _tGadget = null!, _tUlt = null!;

    public BattlePanel()
    {
        InitializeComponent();
        Arena.PointerMoved += (_, e) => _mouse = e.GetPosition(Arena);
        Arena.PointerPressed += OnArenaPressed;
        Arena.PointerReleased += OnArenaReleased;
        Arena.PointerCaptureLost += (_, _) => _input.AttackHeld = false;
        Arena.LostFocus += (_, _) => _input.ReleaseAll();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    // ================= ЖИЗНЕННЫЙ ЦИКЛ =================

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        _attached = true;
        if (IsVisible) StartBattle();
    }

    private void OnUnloaded(object? sender, RoutedEventArgs e)
    {
        _attached = false;
        StopLoop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && _attached)
        {
            if (IsVisible) StartBattle();
            else StopLoop();
        }
    }

    private async void StartBattle()
    {
        StopLoop();
        int gen = ++_gen;

        var pDef = FighterRegistry.Get(PlayerFighterId);

       string nick = PlayerSession.CurrentProfile?.Nickname ?? pDef.DisplayName;


        // ---------- 1. Поиск живого соперника (в тренировке пропускаем) ----------
        bool training = TrainingMode;
        var net = new NetworkManager();
        bool found = false;
        if (!training)
        {
            SearchingPanel.IsVisible = true;
            RunSearchTimers(gen);
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(SearchTimeoutSeconds));
            _net = net;
            _searchCts = cts;
            try { found = await net.FindMatchAsync(pDef.Id, pDef.MaxHp, nick, cts.Token); }
            catch { found = false; }
            _searchCts = null;
            cts.Dispose();
        }

        if (gen != _gen)
        {
            net.Stop();
            return;
        }
        SearchingPanel.IsVisible = false;

        if (!found)
        {
            net.Stop();
            _net = null;
        }

        // ---------- 2. Создаём мир ----------
        _world = new BattleWorld(training ? ArenaMap.TrainingId : null);
        _world.Training = training;
        _input.Reset();
        var prof = PlayerSession.CurrentProfile;
        SelectedAbilityId = prof?.SelectedAbilityId ?? "ability1";
        SelectedPassiveId = prof?.SelectedPassiveId ?? "passive1";
        SelectedGadgetId = "gadget1";
        _input.UseAbility2 = SelectedAbilityId == "ability2";
        _opponentLeft = _connectionLost = false;

        if (found)
        {
            FighterDef eDef;
            try { eDef = FighterRegistry.Get(net.OpponentFighterId); }
            catch { eDef = pDef; }

            var remote = new NetworkController();
            var local = new LocalNetController(_input, net.SendState);   // шлёт ввод + позицию 30 раз/сек
            _world.Network = net;

            // Слот 0 (пришёл первым) = команда 0 / левый спавн, слот 1 = команда 1 / правый спавн.
            // Бойцов добавляем в одинаковом порядке на обоих клиентах.
            if (net.Slot == 0)
            {
                _player = _world.AddFighter(pDef, 0, local, _world.PlayerSpawn, nick);
                _enemy = _world.AddFighter(eDef, 1, remote, _world.BotSpawn, net.OpponentNick);
            }
            else
            {
                _enemy = _world.AddFighter(eDef, 0, remote, _world.PlayerSpawn, net.OpponentNick);
                _player = _world.AddFighter(pDef, 1, local, _world.BotSpawn, nick);
            }
            _player.Id = "local";
            _enemy.Id = "remote";
            _player.PassiveId = SelectedPassiveId;
            _player.GadgetId = SelectedGadgetId;

            net.StateReceived += remote.OnPacket;
            net.HpChanged += (my, opp) => Dispatcher.UIThread.Post(() => ApplyHp(gen, my, opp));
            int myTeam = _player.Team;
            var world = _world!;
            net.Died += () => Dispatcher.UIThread.Post(() => { if (gen == _gen) world.EndMatch(1 - myTeam); });
            net.Won += () => Dispatcher.UIThread.Post(() => { if (gen == _gen) world.EndMatch(myTeam); });
            net.Draw += () => Dispatcher.UIThread.Post(() => { if (gen == _gen) world.EndMatch(-1); });
            int pm = 0, po = 0;
            net.KillsChanged += (my, opp) => Dispatcher.UIThread.Post(() =>
            {
                if (gen != _gen || _player == null || _enemy == null) return;
                if (my > pm) world.AddKill(_player, _enemy);
                if (opp > po) world.AddKill(_enemy, _player);
                pm = my; po = opp;
                world.Kills[myTeam] = my;
                world.Kills[1 - myTeam] = opp;
            });
            net.OpponentLeft += () => Dispatcher.UIThread.Post(() =>
            {
                if (gen != _gen) return;
                _opponentLeft = true;
                world.EndMatch(myTeam);
            });
        }
        else if (training)
        {
            _player = _world.AddFighter(pDef, 0, _input, _world.PlayerSpawn, nick);
            _player.Id = "local";
            _player.PassiveId = SelectedPassiveId;
            _player.GadgetId = SelectedGadgetId;
            _enemy = null;
            _trainKind = 0;
            SpawnTrainingEnemy();
        }
        else
        {
            var bDef = FighterRegistry.Get(BotPool[Random.Shared.Next(BotPool.Length)]);
            _player = _world.AddFighter(pDef, 0, _input, _world.PlayerSpawn, nick);
            _enemy = _world.AddFighter(bDef, 1, bDef.CreateBot(), _world.BotSpawn, "Бот");
            _player.Id = "local";
            _enemy.Id = "bot";

            // ВАЖНО: пассивка и гаджет игрока (раньше не ставились → хил Прузека не работал против бота)
            _player.PassiveId = SelectedPassiveId;
            _player.GadgetId = SelectedGadgetId;

            // Бот берёт случайные пассивку и гаджет
            _enemy.PassiveId = Random.Shared.Next(2) == 0 ? "passive1" : "passive2";
            _enemy.GadgetId = "gadget1";
            _enemy.AbilityId = Random.Shared.Next(2) == 0 ? "ability1" : "ability2";
        }

        _player.AbilityId = SelectedAbilityId;
        _world.SpawnNpcs();
        Arena.World = _world;
        Arena.Viewer = _player;
        GameAudio.Listener = _player;
        string pId = pDef.Id, eId = _enemy!.Def.Id;
        _ = Task.Run(() => { GameAudio.Preload(pId); GameAudio.Preload(eId); });
        _lastMyHp = pDef.MaxHp;
        _resultShown = false;
        ResultOverlay.IsVisible = false;

        BuildHud(pDef);
        Arena.Focus();

        _clock.Restart();
        _lastTime = 0;
        StartFrameLoop();
    }
    private void SpawnTrainingEnemy()
    {
        if (_world == null || _player == null) return;
        if (_enemy != null)
        {
            var old = _enemy;
            _world.Fogs.RemoveAll(z => z.Owner == old);
            _world.Projectiles.RemoveAll(p => p.Owner == old);
            _world.Fighters.Remove(old);
        }
        FighterDef def;
        IFighterController ctl;
        if (_trainKind <= 1) { def = _player.Def; ctl = new TrainingDummyController(_trainKind == 1); }
        else { def = FighterRegistry.Get(BotPool[_trainKind - 2]); ctl = def.CreateBot(); }

        _enemy = _world.AddFighter(def, 1, ctl, _world.BotSpawn, TrainName(_trainKind));
        _enemy.Id = "bot";
        _enemy.PassiveId = Random.Shared.Next(2) == 0 ? "passive1" : "passive2";
        _enemy.GadgetId = "gadget1";
        _trainPrevHp = _enemy.Hp;
        _trainDmg = 0; _trainTime = 0; _trainNoHit = 99f;
    }

    private void UpdateTraining(float dt)
    {
        if (_enemy == null) return;
        float drop = _trainPrevHp - _enemy.Hp;
        if (drop > 0.5f)
        {
            if (_trainNoHit >= 3f) { _trainDmg = 0; _trainTime = 0; }   // новая серия
            _trainDmg += drop;
            _trainNoHit = 0f;
        }
        else _trainNoHit += dt;
        if (_trainNoHit < 3f) _trainTime += dt;

        if (_trainKind <= 1 && !_enemy.IsDead && _trainNoHit > 2f && _enemy.Hp < _enemy.Def.MaxHp)
            _enemy.Hp = _enemy.Def.MaxHp;            // манекен лечится после паузы
        _trainPrevHp = _enemy.Hp;
    }
    private void StopLoop()
    {
        _gen++;                                  // все отложенные колбэки старого боя станут недействительными
        _searchCts?.Cancel();
        _searchCts = null;
        _net?.Stop();
        _net = null;

        _loopGen++;
        CursorLock.Release();

        Arena.PreviewSlot = null; _hoverSlot = null; SkillInfoPanel.IsVisible = false;
        SearchingPanel.IsVisible = false;
        _world = null;
        _player = null;
        _enemy = null;
        Arena.World = null;
        Arena.Viewer = null;
        GameAudio.Listener = null;
        _input.Reset();
    }

    private void StartFrameLoop()
    {
        int g = ++_loopGen;
        void Frame(TimeSpan _)
        {
            if (g != _loopGen) return;                       // старый цикл гасим
            Tick(this, EventArgs.Empty);
            TopLevel.GetTopLevel(this)?.RequestAnimationFrame(Frame);
        }
        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(Frame);
    }
    /// <summary>Таймеры экрана поиска: через 3 сек открывается кнопка боя с ботом, плюс обратный отсчёт автозапуска.</summary>
    private async void RunSearchTimers(int gen)
    {
        BotButton.IsVisible = false;
        for (int t = 0; t < SearchTimeoutSeconds; t++)
        {
            if (gen != _gen || !SearchingPanel.IsVisible) return;

            if (t < BotButtonDelaySeconds)
                BotHintText.Text = $"Бой с ботом будет доступен через {BotButtonDelaySeconds - t}...";
            else
            {
                BotHintText.Text = "Можно начать бой с ботом прямо сейчас";
                BotButton.IsVisible = true;
            }
            AutoBotText.Text = $"Автоматически бой с ботом через {SearchTimeoutSeconds - t} сек";

            await Task.Delay(1000);
        }
    }

    private void OnPlayBotClicked(object? sender, RoutedEventArgs e)
    {
        BotButton.IsVisible = false;
        _searchCts?.Cancel();   // FindMatchAsync вернёт false → сработает ветка боя с ботом
    }

    // ================= СЕТЕВЫЕ ОБРАБОТЧИКИ (в UI-потоке) =================

    /// <summary>HP приходит только от сервера (он авторитетен).</summary>
    private void ApplyHp(int gen, float my, float opp)
    {
        if (gen != _gen || _player == null || _enemy == null || _world == null) return;
        bool pDead = _player.IsDead, eDead = _enemy.IsDead;

        float drop = _enemy.Hp - opp;   // настоящий урон по сопернику (решён его клиентом и подтверждён сервером)
        if (drop > 1f && !eDead)
            _world.AddText(_enemy.Pos + new Vec2(0, -_enemy.Radius - 6), ((int)drop).ToString(), Colors.Yellow);
        float srvDrop = _lastMyHp - my;
        if (!pDead && srvDrop > 1f) _world.GainUltFromDamage(_player, srvDrop, null, true);
        _lastMyHp = my;
        if (_world.Time < _player.HurtPredictUntil) my = MathF.Min(my, _player.Hp);   // полоска не прыгает вверх, пока сервер догоняет
        _player.Hp = my;
        _enemy.Hp = opp;
        if (!pDead && _player.IsDead) DeathEffect(_player);
        if (!eDead && _enemy.IsDead) DeathEffect(_enemy);
        if (pDead && !_player.IsDead) _world.Respawn(_player);
        if (eDead && !_enemy.IsDead) _world.Respawn(_enemy);
    }

    private void Kill(Fighter? f)
    {
        if (f == null || f.IsDead) return;
        f.Hp = 0;
        DeathEffect(f);
    }

    private void DeathEffect(Fighter f) => _world?.Burst(f.Pos, f.Def.BodyColor, 30, 320f);

    // ================= ЦИКЛ =================

    private void Tick(object? sender, EventArgs e)
    {
        if (_world == null || _player == null) return;
        CursorLock.Update(TopLevel.GetTopLevel(this) as Window);
        double now = _clock.Elapsed.TotalSeconds;
        float dt = (float)Math.Min(now - _lastTime, 0.05);
        _lastTime = now;

        var aim = Arena.ScreenToWorld(_mouse);
        _input.Aim = aim;
        Arena.SetAim(aim);
        UpdateSkillInfo(_input.Preview ?? _hoverSlot);

        if (_net != null)
        {
            _net.Update(dt);                                  // отправка накопленного лечения
            if (!_net.IsConnected && !_world.IsOver && !_connectionLost)
            {
                _connectionLost = true;
                ShowText("СВЯЗЬ ПОТЕРЯНА", Brushes.White);
            }
        }

        if (!_connectionLost) _world.Update(dt);   // ввод/позицию отправляет LocalNetController внутри Update
        if (TrainingMode) UpdateTraining(dt);
        UpdateHud();
        Arena.InvalidateVisual();

        if (_world.IsOver && !_resultShown) ShowResult();
    }
    private void UpdateSkillInfo(SkillSlot? slot)
    {
        Arena.PreviewSlot = slot;
        if (slot == null || _player == null) { SkillInfoPanel.IsVisible = false; return; }

        var d = _player.Def;
        var info = slot switch
        {
            SkillSlot.Attack => d.Attack,
            SkillSlot.Ability1 => d.Ability1,
            SkillSlot.Ability2 => d.Ability2,
            SkillSlot.Gadget => d.Gadget,
            _ => d.Ult,
        };
        string key = slot switch
        {
            SkillSlot.Attack => "ЛКМ",
            SkillSlot.Ability1 or SkillSlot.Ability2 => "E",
            SkillSlot.Gadget => "F",
            _ => "Q",
        };
        SkillInfoTitle.Text = $"{info.Name}  [{key}]";
        SkillInfoMeta.Text = slot == SkillSlot.Ult
     ? $"Заряд от попаданий и полученного урона · перезарядка {d.UltCooldown:0.#} с"
     : $"Перезарядка: {info.Cooldown:0.#} с";
        SkillInfoDesc.Text = info.Description;
        SkillInfoPanel.IsVisible = true;
    }
    // ================= HUD =================

    private void BuildHud(FighterDef def)
    {
        PortraitBorder.Background = new SolidColorBrush(def.BodyColor);
        NickText.Text = _player?.Name ?? def.DisplayName;
        HpBar.Maximum = def.MaxHp;

        _tAttack = new SkillTile("ЛКМ", def.Attack.Name, "#7C93FF");
        _tA1 = new SkillTile("E", def.Ability1.Name, "#4CAF50");
        _tA2 = new SkillTile("E", def.Ability2.Name, "#FF6B6B");
        _tGadget = new SkillTile("F", def.Gadget.Name, "#5CC8FF");
        _tUlt = new SkillTile("Q", def.Ult.Name, "#B06CFF");

        SkillBar.Children.Clear();
        SkillBar.Children.Add(_tAttack);
        SkillBar.Children.Add(_player?.AbilityId == "ability2" ? _tA2 : _tA1);
        SkillBar.Children.Add(_tGadget);
        SkillBar.Children.Add(_tUlt);
        Hover(_tAttack, SkillSlot.Attack, def.Attack);
        Hover(_tA1, SkillSlot.Ability1, def.Ability1);
        Hover(_tA2, SkillSlot.Ability2, def.Ability2);
        Hover(_tGadget, SkillSlot.Gadget, def.Gadget);
        Hover(_tUlt, SkillSlot.Ult, def.Ult);
        PortraitImage.Source = LoadPortrait(def.Id);
        _chipSig = ""; _chips.Clear(); StatusRow.Children.Clear();
    }
    private void Hover(Control tile, SkillSlot slot, SkillInfo info)
    {
        tile.PointerEntered += (_, _) => _hoverSlot = slot;
        tile.PointerExited += (_, _) => { if (_hoverSlot == slot) _hoverSlot = null; };
    }
    private void UpdateHud()
    {
        if (_player == null) return; // Защита от вылета

        var p = _player;
        var d = p.Def;
        int hp = Math.Max(0, (int)Math.Ceiling(p.Hp));
        HpBar.Value = hp;
        HpText.Text = $"{hp} / {(int)d.MaxHp}";
        UpdateStatusChips(p);
        UpdateStats(p, d);

        if (_world != null)
        {
            int s = (int)Math.Ceiling(_world.TimeLeft);
            TimerText.Text = TrainingMode ? "∞" : $"{s / 60:00}:{s % 60:00}";
            MyKillsText.Text = _world.Kills[p.Team].ToString();
            EnemyKillsText.Text = _world.Kills[1 - p.Team].ToString();
            PingText.Text = _net != null && _net.IsConnected ? $"{_net.PingMs} ms" : "";
            RespawnText.IsVisible = p.IsDead && !_world.IsOver;
            if (p.IsDead)
                RespawnText.Text = $"Возрождение через {Math.Max(1, (int)Math.Ceiling(BattleWorld.RespawnSeconds - p.DeadTime))}";
        }

        _tAttack.SetCooldown(p.AttackCd, d.IsSlotActive(p, SkillSlot.Attack));
        _tA1.SetCooldown(p.Ability1Cd, d.IsSlotActive(p, SkillSlot.Ability1));
        _tA2.SetCooldown(p.Ability2Cd, d.IsSlotActive(p, SkillSlot.Ability2));
        _tGadget.SetCooldown(p.GadgetCd, d.IsSlotActive(p, SkillSlot.Gadget));
        _tUlt.SetCharge(p.UltCharge, d.UltChargeMax, d.IsSlotActive(p, SkillSlot.Ult), p.UltCd);

        string status = "";
        if (TrainingMode)
            status = $"ТРЕНИРОВКА · {_enemy?.Name} · урон {(int)_trainDmg} за {_trainTime:0.0} с ({(int)(_trainDmg / Math.Max(1f, _trainTime))}/с) · F5 бот · F6 сброс · F7 заряд";
        if (StatusText != null) StatusText.Text = status;
    }
    private static Bitmap? LoadPortrait(string id)
    {
        if (PortraitCache.TryGetValue(id, out var b)) return b;
        try
        {
            var uri = new Uri($"avares://BallRicoshet/assets/fighters/{id}_icon.png");
            b = AssetLoader.Exists(uri) ? new Bitmap(AssetLoader.Open(uri)) : null;
        }
        catch { b = null; }
        PortraitCache[id] = b;
        return b;
    }

    private void UpdateStatusChips(Fighter p)
    {
        _hudSt.Clear();
        StatusEffects.Collect(p, _hudSt, true);
        var sb = new System.Text.StringBuilder();
        foreach (var s in _hudSt) sb.Append(s.Glyph).Append((int)s.Kind).Append('|');
        string sig = sb.ToString();
        if (sig != _chipSig)
        {
            _chipSig = sig;
            StatusRow.Children.Clear();
            _chips.Clear();
            for (int i = 0; i < _hudSt.Count; i++)
            {
                var chip = new StatusChip();
                _chips.Add(chip);
                StatusRow.Children.Add(chip);
            }
        }
        for (int i = 0; i < _chips.Count && i < _hudSt.Count; i++) _chips[i].Set(_hudSt[i]);
    }

    private void UpdateStats(Fighter p, FighterDef d)
    {
        float spd = d.Speed * BattleWorld.MoveScale * p.SpeedMul;
        StatSpeedText.Text = ((int)spd).ToString();
        StatSpeedText.Foreground = p.SpeedMul > 1.001f ? Brushes.LightGreen : Brushes.White;
        StatRangeText.Text = $"{d.AttackRange / BattleWorld.Cell:0.#} кл";

        if (p.Hp >= d.MaxHp - 0.5f) { StatRegenText.Text = "—"; StatRegenText.Foreground = GrayBrush; }
        else if (p.NoHitTimer >= BattleWorld.RegenDelay)
        {
            float rate = BattleWorld.RegenBasePct +
                (BattleWorld.RegenMaxPct - BattleWorld.RegenBasePct) * MathF.Min(p.RegenTime / BattleWorld.RegenRamp, 1f);
            StatRegenText.Text = $"{rate * 100:0}%/с";
            StatRegenText.Foreground = Brushes.LightGreen;
        }
        else
        {
            StatRegenText.Text = $"{BattleWorld.RegenDelay - p.NoHitTimer:0.0} с";
            StatRegenText.Foreground = GrayBrush;
        }
    }
    private void ShowResult()
    {
        int win = _world!.WinnerTeam;
        if (win == -1) ShowText("НИЧЬЯ", Brushes.White);
        else if (win == _player!.Team)
            ShowText(_opponentLeft ? "СОПЕРНИК ВЫШЕЛ" : $"ПОБЕДА {_world.Kills[win]}:{_world.Kills[1 - win]}", Brushes.Gold);
        else ShowText($"ПОРАЖЕНИЕ {_world.Kills[_player.Team]}:{_world.Kills[win]}", Brushes.IndianRed);
        if (!_opponentLeft) AwardMatchRewards(PlayerFighterId, win == _player!.Team);
        if (win == _player!.Team) { GameAudio.Voice(_player, "win", force: true); GameAudio.Sfx("ui/win"); }
        else if (win != -1) GameAudio.Sfx("ui/lose");
    }

    private void ShowText(string text, IBrush brush)
    {
        _resultShown = true;
        ResultText.Text = text;
        ResultText.Foreground = brush;
        ResultOverlay.IsVisible = true;
    }

    // ================= ВВОД =================
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (TrainingMode && _player != null)
        {
            if (e.Key == Key.F5) { _trainKind = (_trainKind + 1) % (2 + BotPool.Length); SpawnTrainingEnemy(); }
            else if (e.Key == Key.F6) SpawnTrainingEnemy();
            else if (e.Key == Key.F7)
            {
                var p = _player;
                p.AttackCd = p.Ability1Cd = p.Ability2Cd = p.GadgetCd = 0f;
                p.UltCharge = p.Def.UltChargeMax;
                p.UltCd = 0f;
                p.Hp = p.Def.MaxHp;
            }
        }
        _input.KeyDown(e.Key);
        base.OnKeyDown(e);
    }
    protected override void OnKeyUp(KeyEventArgs e) { _input.KeyUp(e.Key); base.OnKeyUp(e); }

    private void OnArenaPressed(object? sender, PointerPressedEventArgs e)
    {
        var pt = e.GetCurrentPoint(Arena);
        _mouse = pt.Position;
        if (pt.Properties.IsLeftButtonPressed)
        {
            Arena.Focus();
            if (_input.CtrlHeld)
                _input.TogglePreview(SkillSlot.Attack);   // Ctrl+ЛКМ: только показать прицел, без выстрела
            else
            {
                _input.AttackHeld = true;
                e.Pointer.Capture(Arena);
            }
        }

        if (pt.Properties.IsRightButtonPressed)
        {
            _input.ChargeHeld = true;
            e.Pointer.Capture(Arena);
            Arena.Focus();
        }
    }

    private void OnArenaReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left)
        {
            _input.AttackHeld = false;
            if (!_input.ChargeHeld) e.Pointer.Capture(null);
        }
        if (e.InitialPressMouseButton == MouseButton.Right)
        {
            _input.ChargeHeld = false;
            if (!_input.AttackHeld) e.Pointer.Capture(null);
        }
    }

    private void OnSurrenderClicked(object? sender, RoutedEventArgs e)
    {
        StopLoop();
        OnReturnToMenu?.Invoke();
    }
    private async void AwardMatchRewards(string fighterId, bool won)
    {
        var p = PlayerSession.CurrentProfile;
        if (p == null) return;

        int n = RankSystem.AddMatch(p, fighterId, won);
        if (n == 10) p.Coins += 100;
        if (n == 50) p.Crystals += 5;
        if (n == 100) p.Coins += 1000;

        await PlayerSession.SaveAsync();
        PlayerSession.RaiseChanged();
    }
}