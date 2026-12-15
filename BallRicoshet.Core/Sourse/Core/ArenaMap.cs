using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Platform;

namespace BallRicoshet.UI.Battle;

public static class ArenaMap
{
    public const string Dir = "avares://BallRicoshet/assets/maps/";
    public const string TrainingId = "training";   // в ротацию дня не попадает

    public sealed record Info(string Id, string Name);
    private static List<Info>? _maps;

    /// <summary>Сырые строки файла карты из ресурсов (null, если файла нет).</summary>
    public static string[]? ReadRaw(string id)
    {
        try
        {
            using var s = AssetLoader.Open(new Uri(Dir + id + ".map"));
            using var r = new StreamReader(s);
            var list = new List<string>();
            string? line;
            while ((line = r.ReadLine()) != null) list.Add(line);
            return list.ToArray();
        }
        catch { return null; }
    }

    /// <summary>Отделяет заголовок "@name=Название" от сетки.</summary>
    public static string[] ParseGrid(string[]? raw, out string? name)
    {
        name = null;
        if (raw == null) return DefaultLines();
        var grid = new List<string>();
        foreach (var l in raw)
        {
            if (l.StartsWith("@name=")) name = l.Substring(6).Trim();
            else if (l.StartsWith("@")) continue;
            else grid.Add(l);
        }
        return grid.Count > 0 ? grid.ToArray() : DefaultLines();
    }

    public static List<Info> Maps(bool includeTraining = false)
    {
        if (_maps == null)
        {
            var res = new List<Info>();
            try
            {
                foreach (var uri in AssetLoader.GetAssets(new Uri(Dir), null))
                {
                    string p = uri.AbsolutePath;
                    if (!p.EndsWith(".map", StringComparison.OrdinalIgnoreCase)) continue;
                    string id = Path.GetFileNameWithoutExtension(p);
                    ParseGrid(ReadRaw(id), out var name);
                    res.Add(new Info(id, string.IsNullOrWhiteSpace(name) ? id : name!));
                }
            }
            catch { }
            res.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            _maps = res;
        }
        return includeTraining ? _maps : _maps.FindAll(m => m.Id != TrainingId);
    }

    /// <summary>Карта дня: одинаковая у всех игроков (UTC), меняется раз в сутки.</summary>
    public static Info Daily()
    {
        var maps = Maps();
        if (maps.Count == 0) return new Info("default", "Арена");
        int day = (int)(DateTime.UtcNow.Date - new DateTime(2025, 1, 1)).TotalDays;
        return maps[new Random(day).Next(maps.Count)];
    }

    public static string[] DefaultLines()
    {
        int cols = BattleWorld.Cols, rows = BattleWorld.Rows;
        var res = new string[rows];
        for (int y = 0; y < rows; y++)
        {
            var row = new char[cols];
            for (int x = 0; x < cols; x++)
                row[x] = (x < 2 || y < 2 || x >= cols - 2 || y >= rows - 2) ? '#' : '.';
            if (y == rows / 2) { row[8] = 'P'; row[cols - 9] = 'E'; }
            res[y] = new string(row);
        }
        return res;
    }

    public static void Build(string mapId, out string mapName, out bool[,] solid, out List<Wall> walls, out List<Wall> waters, out List<Wall> bushes,
        out Vec2 playerSpawn, out Vec2 botSpawn, out List<Vec2> smallNpc, out List<Vec2> bigNpc)
    {
        int cols = BattleWorld.Cols, rows = BattleWorld.Rows;
        float cell = BattleWorld.Cell;
        var lines = ParseGrid(ReadRaw(mapId), out var nm);
        mapName = nm ?? mapId;

        var gWall = new bool[cols, rows];
        var gWater = new bool[cols, rows];
        var gBush = new bool[cols, rows];
        var gHard = new bool[cols, rows];
        solid = new bool[cols, rows];
        smallNpc = new List<Vec2>();
        bigNpc = new List<Vec2>();
        playerSpawn = new Vec2(8.5f * cell, rows / 2 * cell);
        botSpawn = new Vec2(BattleWorld.Width - playerSpawn.X, playerSpawn.Y);

        for (int y = 0; y < rows; y++)
        {
            string line = y < lines.Length ? lines[y] : "";
            for (int x = 0; x < cols; x++)
            {
                char c = x < line.Length ? line[x] : '.';
                if (x < 2 || y < 2 || x >= cols - 2 || y >= rows - 2) c = 'X';   // рамка обязательна и неприступна
                var center = new Vec2((x + 0.5f) * cell, (y + 0.5f) * cell);
                switch (c)
                {
                    case '#': gWall[x, y] = true; break;
                    case '~': gWater[x, y] = true; break;
                    case 'b': gBush[x, y] = true; break;
                    case 'P': playerSpawn = center; break;
                    case 'E': botSpawn = center; break;
                    case 'n': smallNpc.Add(center); break;
                    case 'N': bigNpc.Add(center); break;
                    case 'X': gHard[x, y] = true; break;
                }
                solid[x, y] = gWall[x, y] || gWater[x, y] || gHard[x, y];
            }
        }

        walls = Merge(gWall, cols, rows, cell);
        walls.AddRange(Merge(gHard, cols, rows, cell, true));
        waters = Merge(gWater, cols, rows, cell);
        bushes = Merge(gBush, cols, rows, cell);
    }

    private static List<Wall> Merge(bool[,] g, int cols, int rows, float cell, bool hard = false)
    {
        var res = new List<Wall>();
        var used = new bool[cols, rows];
        for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                if (!g[x, y] || used[x, y]) continue;
                int w = 1;
                while (x + w < cols && g[x + w, y] && !used[x + w, y]) w++;
                int h = 1;
                while (y + h < rows)
                {
                    bool ok = true;
                    for (int i = 0; i < w; i++)
                        if (!g[x + i, y + h] || used[x + i, y + h]) { ok = false; break; }
                    if (!ok) break;
                    h++;
                }
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++) used[x + i, y + j] = true;
                res.Add(new Wall(x * cell, y * cell, w * cell, h * cell, hard));
            }
        return res;
    }
}