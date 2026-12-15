using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Avalonia.Platform;
using BallRicoshet.Systems;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace BallRicoshet.Audio;

/// <summary>Один микшер на всю игру: эффекты, фразы и музыка. Нет звуковой карты: игра работает без звука.</summary>
public static class AudioEngine
{
    public const int Rate = 44100;
    public static readonly WaveFormat Format = WaveFormat.CreateIeeeFloatWaveFormat(Rate, 2);

    private static MixingSampleProvider? _mixer;
    private static WaveOutEvent? _out;
    private static MusicStream? _music;
    private static string _musicKey = "";
    private static int _active;
    private static bool _dirty;

    public static float MusicVolume { get; private set; } = 0.5f;
    public static float SfxVolume { get; private set; } = 0.8f;
    public static bool Ready => _mixer != null;

    public static void Init()
    {
        if (_mixer != null || !OperatingSystem.IsWindows()) return;
        LoadSettings();
        try
        {
            var mixer = new MixingSampleProvider(Format) { ReadFully = true };
            mixer.MixerInputEnded += (_, e) =>
            {
                if (e.SampleProvider is SfxVoice) Interlocked.Decrement(ref _active);
                else if (e.SampleProvider is MusicStream m) m.Dispose();
            };
            var output = new WaveOutEvent { DesiredLatency = 100 };
            output.Init(new SampleToWaveProvider16(mixer));
            output.Play();
            _mixer = mixer;
            _out = output;
        }
        catch (Exception ex)
        {
            Log("Audio init failed: " + ex.Message);
            _mixer = null;
            _out = null;
        }
    }

    // ---------- громкость ----------
    public static void SetMusicVolume(float v)
    {
        MusicVolume = Math.Clamp(v, 0f, 1f);
        if (_music != null) _music.Volume = MusicVolume;
        _dirty = true;
    }

    public static void SetSfxVolume(float v)
    {
        SfxVolume = Math.Clamp(v, 0f, 1f);
        _dirty = true;
    }

    public static void FlushSettings()
    {
        if (!_dirty) return;
        _dirty = false;
        try
        {
            Directory.CreateDirectory(DeviceIdentity.DataDir);
            File.WriteAllText(Path.Combine(DeviceIdentity.DataDir, "audio.cfg"),
                string.Format(CultureInfo.InvariantCulture, "{0};{1}", MusicVolume, SfxVolume));
        }
        catch { }
    }

    private static void LoadSettings()
    {
        try
        {
            var path = Path.Combine(DeviceIdentity.DataDir, "audio.cfg");
            if (!File.Exists(path)) return;
            var p = File.ReadAllText(path).Split(';');
            if (p.Length >= 2
                && float.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var m)
                && float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var s))
            {
                MusicVolume = Math.Clamp(m, 0f, 1f);
                SfxVolume = Math.Clamp(s, 0f, 1f);
            }
        }
        catch { }
    }

    // ---------- воспроизведение ----------
    internal static void PlayOnce(CachedSound s, float l, float r)
    {
        if (_mixer == null || _active >= 24) return;   // не больше 24 звуков одновременно (слабый ПК)
        Interlocked.Increment(ref _active);
        _mixer.AddMixerInput(new SfxVoice(s.Data, l, r));
    }

    internal static void PlayMusic(string key)
    {
        if (_mixer == null) return;
        if (_music != null && !_music.Stopping && !_music.Ended && _musicKey == key) return;
        StopMusic();
        var m = MusicStream.Open(key);
        if (m == null) return;
        m.Volume = MusicVolume;
        _music = m;
        _musicKey = key;
        _mixer.AddMixerInput(m);
    }

    internal static void StopMusic()
    {
        _music?.Stop();   // плавное затухание, дальше микшер сам уберёт поток
        _music = null;
        _musicKey = "";
    }

    // ---------- декодирование ----------
    internal static ISampleProvider ToMixerFormat(ISampleProvider sp)
    {
        if (sp.WaveFormat.Channels == 1) sp = new MonoToStereoSampleProvider(sp);
        else if (sp.WaveFormat.Channels != 2) throw new NotSupportedException("Only mono or stereo");
        if (sp.WaveFormat.SampleRate != Rate) sp = new WdlResamplingSampleProvider(sp, Rate);
        return sp;
    }

    internal static WaveStream? OpenReader(Uri uri)
    {
        if (!AssetLoader.Exists(uri)) return null;
        var ms = new MemoryStream();
        using (var s = AssetLoader.Open(uri)) s.CopyTo(ms);
        ms.Position = 0;
        return uri.ToString().EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
            ? new Mp3FileReader(ms)
            : new WaveFileReader(ms);
    }

    internal static void Log(string line)
    {
        try
        {
            Directory.CreateDirectory(DeviceIdentity.DataDir);
            File.AppendAllText(Path.Combine(DeviceIdentity.DataDir, "audio_log.txt"),
                $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch { }
    }
}

/// <summary>Короткий звук целиком в памяти (стерео, 16 бит, 44.1 кГц).</summary>
public sealed class CachedSound
{
    public short[] Data { get; }
    public float Seconds => Data.Length / 2f / AudioEngine.Rate;

    private CachedSound(short[] data) => Data = data;

    internal static CachedSound? Load(Uri uri)
    {
        try
        {
            using var reader = AudioEngine.OpenReader(uri);
            if (reader == null) return null;
            var sp = AudioEngine.ToMixerFormat(reader.ToSampleProvider());
            var all = new List<short>(AudioEngine.Rate * 2 * 3);
            var buf = new float[16384];
            int n;
            while ((n = sp.Read(buf, 0, buf.Length)) > 0)
            {
                for (int i = 0; i < n; i++)
                    all.Add((short)Math.Clamp((int)(buf[i] * 32767f), -32768, 32767));
                if (all.Count > AudioEngine.Rate * 2 * 12) break;   // длиннее 12 сек обрезаем
            }
            return all.Count == 0 ? null : new CachedSound(all.ToArray());
        }
        catch (Exception ex)
        {
            AudioEngine.Log($"Decode failed {uri}: {ex.Message}");
            return null;
        }
    }
}

/// <summary>Один проигрываемый звук с громкостью левого и правого канала.</summary>
internal sealed class SfxVoice : ISampleProvider
{
    private readonly short[] _d;
    private readonly float _l, _r;
    private int _pos;

    public WaveFormat WaveFormat => AudioEngine.Format;

    public SfxVoice(short[] data, float l, float r)
    {
        _d = data;
        _l = l / 32768f;
        _r = r / 32768f;
    }

    public int Read(float[] buffer, int offset, int count)
    {
        int n = Math.Min(count, _d.Length - _pos) & ~1;
        for (int i = 0; i < n; i += 2)
        {
            buffer[offset + i] = _d[_pos + i] * _l;
            buffer[offset + i + 1] = _d[_pos + i + 1] * _r;
        }
        _pos += n;
        return n;
    }
}

/// <summary>Музыка потоком с зацикливанием и плавным появлением и затуханием.</summary>
internal sealed class MusicStream : ISampleProvider, IDisposable
{
    private readonly WaveStream _src;
    private readonly ISampleProvider _sp;
    private float _cur;
    private bool _disposed;

    public float Volume { get; set; } = 1f;
    public bool Stopping { get; private set; }
    public bool Ended { get; private set; }
    public WaveFormat WaveFormat => AudioEngine.Format;

    private MusicStream(WaveStream src, ISampleProvider sp) { _src = src; _sp = sp; }

    public static MusicStream? Open(string key)
    {
        foreach (var ext in new[] { ".mp3", ".wav" })
        {
            try
            {
                var reader = AudioEngine.OpenReader(new Uri($"avares://BallRicoshet/assets/sounds/{key}{ext}"));
                if (reader == null) continue;
                return new MusicStream(reader, AudioEngine.ToMixerFormat(reader.ToSampleProvider()));
            }
            catch (Exception ex) { AudioEngine.Log($"Music failed {key}{ext}: {ex.Message}"); }
        }
        return null;
    }

    public void Stop() => Stopping = true;

    public int Read(float[] buffer, int offset, int count)
    {
        if (Ended) return 0;
        int total = 0;
        while (total < count)
        {
            int n = _sp.Read(buffer, offset + total, count - total);
            if (n == 0)
            {
                if (_src.Position == 0) break;
                _src.Position = 0;   // зацикливание
            }
            else total += n;
        }
        if (total == 0) { Ended = true; return 0; }

        float target = Stopping ? 0f : Volume;
        float step = (total / 2f) / AudioEngine.Rate / 0.8f;   // полное затухание за ~0.8 сек
        float to = _cur < target ? Math.Min(target, _cur + step) : Math.Max(target, _cur - step);
        int frames = total / 2;
        for (int f = 0; f < frames; f++)
        {
            float g = _cur + (to - _cur) * (f / (float)frames);
            buffer[offset + 2 * f] *= g;
            buffer[offset + 2 * f + 1] *= g;
        }
        _cur = to;
        if (Stopping && _cur <= 0.0001f) Ended = true;
        return total;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _src.Dispose(); } catch { }
    }
}