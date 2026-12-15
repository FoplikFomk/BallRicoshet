using System;
using System.Collections.Generic;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Threading;

namespace BallRicoshet.GifAnim;

/// <summary>ќдин общий таймер на все GIF.  адр выбираетс€ по времени, на слабом ѕ  кадры пропускаютс€, а не замедл€ютс€.</summary>
public static class GifPlayer
{
    private sealed class Run
    {
        public Image Img = null!;
        public GifClip Clip = null!;
        public bool Loop;
        public double Speed = 1;
        public int Index;
        public double Left;
    }

    private static readonly List<Run> Runs = new();
    private static readonly Stopwatch Clock = new();
    private static DispatcherTimer? _timer;
    private static double _last;

    /// <summary>true Ч GIF найден и запущен. false Ч файла нет, используй старую анимацию.</summary>
    public static bool TryPlay(Image img, string uri, bool loop, double speed = 1.0)
    {
        Stop(img);
        var clip = GifClip.Load(uri);
        if (clip == null) return false;

        Runs.Add(new Run { Img = img, Clip = clip, Loop = loop, Speed = speed, Left = clip.DurationsMs[0] });
        img.Source = clip.Frames[0];
        EnsureTimer();
        return true;
    }

    public static void Stop(Image img)
    {
        if (Runs.RemoveAll(r => r.Img == img) > 0) img.Source = null;
    }

    private static void EnsureTimer()
    {
        if (_timer != null) return;
        Clock.Restart();
        _last = 0;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
    }

    private static void Tick()
    {
        double now = Clock.Elapsed.TotalMilliseconds;
        double dt = Math.Min(now - _last, 250);
        _last = now;

        for (int i = Runs.Count - 1; i >= 0; i--)
        {
            var r = Runs[i];
            if (!r.Img.IsEffectivelyVisible) continue;   // скрыта€ панель Ч пауза

            r.Left -= dt * r.Speed;
            int before = r.Index;
            int n = r.Clip.Frames.Length;
            bool finished = false;

            while (r.Left <= 0)
            {
                r.Index++;
                if (r.Index >= n)
                {
                    if (!r.Loop) { r.Index = n - 1; finished = true; break; }   // остаЄтс€ последний кадр
                    r.Index = 0;
                }
                r.Left += r.Clip.DurationsMs[r.Index];
            }

            if (r.Index != before) r.Img.Source = r.Clip.Frames[r.Index];
            if (finished) Runs.RemoveAt(i);
        }

        if (Runs.Count == 0)
        {
            _timer?.Stop();
            _timer = null;
        }
    }
}