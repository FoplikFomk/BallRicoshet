using System;
using System.Collections.Generic;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace BallRicoshet.UI.Battle;

/// <summary>Загрузка и кэш текстур: Tex.Get("tiles/wall.png"). Нет файла → null.</summary>
public static class Tex
{
    private const string Dir = "avares://BallRicoshet/assets/";
    private static readonly Dictionary<string, Bitmap?> Cache = new();

    public static Bitmap? Get(string name)
    {
        if (Cache.TryGetValue(name, out var b)) return b;
        try
        {
            var uri = new Uri(Dir + name);
            b = AssetLoader.Exists(uri) ? new Bitmap(AssetLoader.Open(uri)) : null;
        }
        catch { b = null; }
        Cache[name] = b;
        return b;
    }
}