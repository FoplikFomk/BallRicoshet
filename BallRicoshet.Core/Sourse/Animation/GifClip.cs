using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace BallRicoshet.GifAnim;

/// <summary>Декодированный GIF: все кадры в памяти (BGRA, premultiplied alpha), длительности в мс.</summary>
public sealed class GifClip
{
    private const long MaxBytes = 96L * 1024 * 1024;   // бюджет на один клип
    private static readonly Dictionary<string, GifClip?> Cache = new();

    public WriteableBitmap[] Frames { get; }
    public int[] DurationsMs { get; }

    private GifClip(WriteableBitmap[] frames, int[] durations)
    {
        Frames = frames;
        DurationsMs = durations;
    }

    public static GifClip? Load(string uri)
    {
        if (Cache.TryGetValue(uri, out var cached)) return cached;
        GifClip? clip = null;
        try { clip = Decode(new Uri(uri)); }
        catch (Exception ex) { Log($"{uri}: ошибка {ex}"); }
        Cache[uri] = clip;
        return clip;
    }

    private static GifClip? Decode(Uri uri)
    {
        if (!AssetLoader.Exists(uri)) { Log($"{uri}: файл не найден (проверь имя и Build Action = AvaloniaResource)"); return null; }

        using var ms = new MemoryStream();
        using (var s = AssetLoader.Open(uri)) s.CopyTo(ms);

        using var data = SKData.CreateCopy(ms.ToArray());
        using var codec = SKCodec.Create(data);
        if (codec == null) { Log($"{uri}: SkiaSharp не смог открыть файл"); return null; }

        int w = codec.Info.Width, h = codec.Info.Height;
        int n = Math.Max(1, codec.FrameCount);
        long need = (long)w * h * 4 * n;
        if (need > MaxBytes)
        {
            Log($"{uri}: слишком тяжёлый {w}x{h}, {n} кадров = {need / 1048576} МБ (лимит {MaxBytes / 1048576} МБ). Уменьши размер или число кадров");
            return null;
        }

        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        var frameInfo = codec.FrameInfo;
        var frames = new WriteableBitmap[n];
        var durations = new int[n];

        for (int i = 0; i < n; i++)
        {
            var bmp = new WriteableBitmap(new PixelSize(w, h), new Vector(96, 96),
                PixelFormat.Bgra8888, AlphaFormat.Premul);

            int req = frameInfo.Length > i ? frameInfo[i].RequiredFrame : -1;
            using (var fb = bmp.Lock())
            {
                var opts = new SKCodecOptions(i);
                if (req >= 0 && req < i)
                {
                    CopyPixels(frames[req], fb, h);          // кадр строится поверх предыдущего
                    opts = new SKCodecOptions(i, req);
                }
                var res = codec.GetPixels(info, fb.Address, fb.RowBytes, opts);
                if (res != SKCodecResult.Success && res != SKCodecResult.IncompleteInput)
                {
                    Log($"{uri}: кадр {i} не декодирован ({res})");
                    return null;
                }
            }
            frames[i] = bmp;

            int d = frameInfo.Length > i ? frameInfo[i].Duration : 0;
            durations[i] = d <= 0 ? 100 : Math.Max(d, 20);
        }
        Log($"{uri}: OK {w}x{h}, {n} кадров");
        return new GifClip(frames, durations);
    }

    private static void CopyPixels(WriteableBitmap src, ILockedFramebuffer dst, int height)
    {
        using var sf = src.Lock();
        int len = sf.RowBytes * height;
        var tmp = new byte[len];
        Marshal.Copy(sf.Address, tmp, 0, len);
        Marshal.Copy(tmp, 0, dst.Address, len);
    }

    private static void Log(string line)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BallRicoshet");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "gif_log.txt"), $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch { }
    }
}