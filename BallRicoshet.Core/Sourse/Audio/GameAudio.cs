using System;
using System.Collections.Generic;
using System.Diagnostics;
using BallRicoshet.UI.Battle;

namespace BallRicoshet.Audio;

/// <summary>Игровой звук: эффекты бойцов, фразы, музыка. Отсутствующие файлы тихо пропускаются.</summary>
public static class GameAudio
{
    private static readonly Dictionary<string, CachedSound[]> Cache = new();
    private static readonly Dictionary<string, int> LastIdx = new();
    private static readonly Dictionary<string, double> LastPlay = new();
    private static readonly Dictionary<string, double> VoiceFree = new();   // канал: когда договорит
    private static readonly Dictionary<string, double> VoiceLast = new();
    private static readonly Random Rng = new();
    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    /// <summary>Чьими «ушами» слушаем бой (для панорамы и расстояния).</summary>
    public static Fighter? Listener { get; set; }

    private static double Now => Clock.Elapsed.TotalSeconds;

    // ---------- интерфейс и музыка ----------
    public static void Click() => Sfx("ui/click", null, 0.8f);
    public static void PlayMusic(string name) => AudioEngine.PlayMusic($"music/{name}");
    public static void StopMusic() => AudioEngine.StopMusic();

    // ---------- эффекты ----------
    public static void Sfx(string key, Vec2? pos = null, float vol = 1f)
    {
        if (!AudioEngine.Ready) return;
        var snd = Pick(key);
        if (snd == null) return;

        double t = Now;
        string dk = pos is { } p ? $"{key}@{(int)(p.X / 150)},{(int)(p.Y / 150)}" : key;
        lock (LastPlay)
        {
            if (LastPlay.TryGetValue(dk, out var last) && t - last < 0.04) return;   // не дублируем в один кадр
            LastPlay[dk] = t;
        }
        var (l, r) = Spatial(pos, vol * AudioEngine.SfxVolume);
        AudioEngine.PlayOnce(snd, l, r);
    }

    /// <summary>Эффект бойца: fighters/{id}/sfx_{name}, иначе общий sfx/{name}.</summary>
    public static void FighterSfx(Fighter f, string name)
    {
        if (!AudioEngine.Ready) return;
        string key = $"fighters/{f.Def.Id}/sfx_{name}";
        if (Get(key).Length == 0) key = $"sfx/{name}";
        Sfx(key, f.Pos, name == "ult" ? 1f : 0.85f);
    }

    // ---------- фразы ----------
    /// <summary>Фраза в бою. chance и minGap нужны для «иногда» (атака), force игнорирует занятость канала.</summary>
    public static void Voice(Fighter f, string name, float chance = 1f, float minGap = 0f, bool force = false)
    {
        if (!AudioEngine.Ready || Rng.NextDouble() > chance) return;
        string ch = "f" + f.Team;
        double t = Now;
        if (!force && VoiceFree.TryGetValue(ch, out var free) && t < free) return;
        if (minGap > 0f && VoiceLast.TryGetValue(ch, out var last) && t - last < minGap) return;

        var snd = Pick($"fighters/{f.Def.Id}/voice_{name}");
        if (snd == null) return;
        VoiceFree[ch] = t + snd.Seconds + 0.3;
        VoiceLast[ch] = t;
        var (l, r) = Spatial(f.Pos, AudioEngine.SfxVolume);
        AudioEngine.PlayOnce(snd, l, r);
    }

    /// <summary>Фраза в меню (вход, выбор бойца, клик по модели). Пока говорит, повторно не включается.</summary>
    public static void MenuVoice(string fighterId)
    {
        if (!AudioEngine.Ready) return;
        double t = Now;
        if (VoiceFree.TryGetValue("menu", out var free) && t < free) return;
        var snd = Pick($"fighters/{fighterId}/voice_select");
        if (snd == null) return;
        VoiceFree["menu"] = t + snd.Seconds + 0.2;
        AudioEngine.PlayOnce(snd, AudioEngine.SfxVolume, AudioEngine.SfxVolume);
    }

    /// <summary>Смерть: звук и фраза погибшего, фраза «убил» у того, кто остался жив.</summary>
    public static void Death(Fighter dead, IEnumerable<Fighter> all)
    {
        FighterSfx(dead, "death");
        Voice(dead, "death", force: true);
        foreach (var k in all)
        {
            if (k.Team == dead.Team || k.IsDead) continue;
            Voice(k, "kill", force: true);
            break;
        }
    }

    // ---------- загрузка ----------
    public static void Preload(string fighterId)
    {
        if (!AudioEngine.Ready) return;
        foreach (var n in new[] { "sfx_attack", "sfx_ability1", "sfx_ability2", "sfx_gadget", "sfx_gadget_fire", "sfx_ult",
                                  "sfx_death", "voice_attack", "voice_ult", "voice_death", "voice_kill", "voice_win" })
            Get($"fighters/{fighterId}/{n}");
        foreach (var g in new[] { "sfx/attack", "sfx/ability1", "sfx/ability2", "sfx/gadget", "sfx/ult", "sfx/death",
                                  "sfx/hit", "sfx/bounce", "ui/click", "ui/win", "ui/lose" })
            Get(g);
    }

    private static CachedSound[] Get(string key)
    {
        lock (Cache) { if (Cache.TryGetValue(key, out var c)) return c; }

        var list = new List<CachedSound>();
        TryAdd(list, key);
        for (int i = 1; i <= 20; i++)
            if (!TryAdd(list, $"{key}_{i}")) break;

        var arr = list.ToArray();
        lock (Cache) { Cache[key] = arr; }
        return arr;
    }

    private static bool TryAdd(List<CachedSound> list, string key)
    {
        foreach (var ext in new[] { ".wav", ".mp3" })
        {
            var s = CachedSound.Load(new Uri($"avares://BallRicoshet/assets/sounds/{key}{ext}"));
            if (s == null) continue;
            list.Add(s);
            return true;
        }
        return false;
    }

    private static CachedSound? Pick(string key)
    {
        var arr = Get(key);
        if (arr.Length == 0) return null;
        if (arr.Length == 1) return arr[0];
        int i;
        lock (LastIdx)
        {
            LastIdx.TryGetValue(key, out var prev);
            i = Rng.Next(arr.Length - 1);
            if (i >= prev) i++;   // не повторяем прошлый вариант подряд
            LastIdx[key] = i;
        }
        return arr[i];
    }

    /// <summary>Громкость левого и правого канала: дальше значит тише, источник справа значит громче справа.</summary>
    private static (float l, float r) Spatial(Vec2? pos, float g)
    {
        if (pos is null || Listener == null) return (g, g);
        var d = pos.Value - Listener.Pos;
        float k = d.Length / 700f;
        float att = MathF.Max(1f / (1f + k * k), 0.15f);
        float pan = Math.Clamp(d.X / 900f, -1f, 1f);
        return (g * att * (1f - MathF.Max(0f, pan) * 0.6f), g * att * (1f + MathF.Min(0f, pan) * 0.6f));
    }
}