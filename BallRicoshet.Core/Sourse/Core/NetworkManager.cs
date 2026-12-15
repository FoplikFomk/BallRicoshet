using System;
using System.Globalization;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BallRicoshet.UI.Battle;

/// <summary>
/// Клиент сети. Протокол см. в Program.cs сервера.
/// Один экземпляр = один матч. Для нового матча создавай новый NetworkManager.
/// </summary>
public sealed class NetworkManager
{
    private const string ServerUrl = "wss://ballricoshet-server-1.onrender.com/ws";
    private const string HealthUrl = "https://ballricoshet-server-1.onrender.com/health";

    private ClientWebSocket? _ws;
    private readonly CancellationTokenSource _cts = new();
    private readonly Channel<string> _outbox =
        Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
    private readonly TaskCompletionSource<bool> _startTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private string _fighterId = "";
    private float _maxHp;

    private readonly object _healLock = new();
    private float _healBuffer;
    private float _healTimer;

    public string OpponentNick { get; private set; } = "Соперник";
    private string _nick = "";

    public string MyId { get; private set; } = "";
    public string OpponentId { get; private set; } = "";
    public string OpponentFighterId { get; private set; } = "";
    /// <summary>0 = пришёл в очередь первым, 1 = вторым.</summary>
    public int Slot { get; private set; }
    public bool IsConnected => _ws?.State == WebSocketState.Open;
    public int PingMs { get; private set; }
    private float _pingTimer;

    // События приходят из фонового потока!
    public event Action<string>? StateReceived;        // пакет ввода соперника (NetCodec)
    public event Action<float, float>? HpChanged;      // (моё HP, HP соперника) — от сервера
    public event Action? Died;
    public event Action? Won;
    public event Action? OpponentLeft;
    public event Action? Draw;
    public event Action<int, int>? KillsChanged;   // (мои киллы, киллы соперника)

    /// <summary>Разбудить Render заранее (например при запуске игры или входе в меню).</summary>
    public static async Task WarmUpAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            await http.GetAsync(HealthUrl);
        }
        catch { }
    }

    /// <summary>
    /// Подключается (с повторами, пока сервер просыпается) и ждёт старта матча.
    /// true = комната из 2 игроков собрана и оба готовы. false = таймаут/отмена/ошибка.
    /// </summary>
    public async Task<bool> FindMatchAsync(string fighterId, float maxHp, string nick, CancellationToken ct)
    {
        _fighterId = fighterId;
        _maxHp = maxHp;
        _nick = nick.Replace(":", "");

        while (!ct.IsCancellationRequested && !_cts.IsCancellationRequested)
        {
            var ws = new ClientWebSocket();
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            try
            {
                await ws.ConnectAsync(new Uri(ServerUrl), ct);
                _ws = ws;
                break;
            }
            catch (OperationCanceledException)
            {
                ws.Dispose();
                return false;
            }
            catch
            {
                ws.Dispose();   // сервер ещё спит / 502 — пробуем снова
                try { await Task.Delay(2500, ct); }
                catch (OperationCanceledException) { return false; }
            }
        }
        if (_ws == null) return false;

        var socket = _ws;
        _ = Task.Run(() => SendLoop(socket));
        _ = Task.Run(() => ReceiveLoop(socket));

        using (ct.Register(() => _startTcs.TrySetResult(false)))
        {
            return await _startTcs.Task;
        }
    }

    // ---------------- Отправка ----------------

    private static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private void Send(string msg) => _outbox.Writer.TryWrite(msg);

    /// <summary>Пакет ввода + позиции (NetCodec.Encode), ~30 раз/сек.</summary>
    public void SendState(string payload) => Send("S:" + payload);

    /// <summary>Моё попадание по сопернику. Урон применит ТОЛЬКО сервер.</summary>
    public void SendHit(float damage) => Send("HIT:" + F(damage));
    /// <summary>В меня попала пуля или поджог. Урон применит ТОЛЬКО сервер.</summary>
    public void SendHurt(float damage) => Send("HURT:" + F(damage));

    /// <summary>Лечение копится и отправляется пачкой 5 раз/сек (см. Update).</summary>
    public void QueueHeal(float amount)
    {
        lock (_healLock) _healBuffer += amount;
    }

    /// <summary>Вызывать каждый кадр.</summary>
    public void Update(float dt)
    {
        _pingTimer += dt;
        if (_pingTimer >= 2f) { _pingTimer = 0; Send("PING:" + Environment.TickCount64); }

        _healTimer += dt;
        if (_healTimer < 0.2f) return;
        _healTimer = 0;

        float amount;
        lock (_healLock)
        {
            if (_healBuffer < 1f) return;
            amount = _healBuffer;
            _healBuffer = 0;
        }
        Send("HEAL:" + F(amount));
    }

    public void Stop()
    {
        try { _cts.Cancel(); } catch { }
        _outbox.Writer.TryComplete();
        try { _ws?.Abort(); } catch { }
        _startTcs.TrySetResult(false);
    }

    // ---------------- Циклы ----------------

    private async Task SendLoop(ClientWebSocket ws)
    {
        try
        {
            await foreach (var msg in _outbox.Reader.ReadAllAsync(_cts.Token))
            {
                if (ws.State != WebSocketState.Open) break;
                var bytes = Encoding.UTF8.GetBytes(msg);
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
            }
        }
        catch { }
    }

    private async Task ReceiveLoop(ClientWebSocket ws)
    {
        var buf = new byte[4096];
        var ms = new System.IO.MemoryStream();
        try
        {
            while (ws.State == WebSocketState.Open && !_cts.IsCancellationRequested)
            {
                ms.SetLength(0);
                WebSocketReceiveResult r;
                do
                {
                    r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), _cts.Token);
                    if (r.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buf, 0, r.Count);
                } while (!r.EndOfMessage);

                Handle(Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length));
            }
        }
        catch { }
        finally
        {
            _startTcs.TrySetResult(false);   // если связь оборвалась до старта — поиск провален
        }
    }

    private void Handle(string msg)
    {
        int i = msg.IndexOf(':');
        string cmd = i < 0 ? msg : msg[..i];
        string arg = i < 0 ? "" : msg[(i + 1)..];

        switch (cmd)
        {
            case "HELLO":
                MyId = arg;
                break;

            case "MATCH_FOUND":
                {
                    var p = arg.Split(':');
                    OpponentId = p[0];
                    Slot = p.Length > 1 && int.TryParse(p[1], out var s) ? s : 0;
                    Send($"READY:{_fighterId}:{F(_maxHp)}:{_nick}");
                    break;
                }

            case "START":
                {
                    var sp = arg.Split(':', 2);
                    OpponentFighterId = sp[0];
                    if (sp.Length > 1 && sp[1].Length > 0) OpponentNick = sp[1];
                    _startTcs.TrySetResult(true);
                    break;
                }

            case "S":
                StateReceived?.Invoke(arg);
                break;

            case "HP":
                {
                    var p = arg.Split(':');
                    if (p.Length >= 2 &&
                        float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var mine) &&
                        float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var opp))
                        HpChanged?.Invoke(mine, opp);
                    break;
                }

            case "DEAD": Died?.Invoke(); break;
            case "DRAW": Draw?.Invoke(); break;
            case "PONG":
                if (long.TryParse(arg, out var t0)) PingMs = (int)(Environment.TickCount64 - t0);
                break;
            case "KILLS":
                {
                    var p = arg.Split(':');
                    if (p.Length >= 2 && int.TryParse(p[0], out var ka) && int.TryParse(p[1], out var kb))
                        KillsChanged?.Invoke(ka, kb);
                    break;
                }
            case "WIN": Won?.Invoke(); break;
            case "OPP_LEFT": OpponentLeft?.Invoke(); break;
                // "REQUEUE": соперник отвалился до старта — просто ждём нового MATCH_FOUND
        }
    }
}