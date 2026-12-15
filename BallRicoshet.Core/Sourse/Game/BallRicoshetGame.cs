using Gondwana.Avalonia.Hosting;
using Gondwana.Avalonia.Rendering;
using Gondwana.Drawing;
using Gondwana.Drawing.Coordinates;
using Gondwana.Drawing.Direct;
using Gondwana.Drawing.Sprites;
using Gondwana.Drawing.Tilesheets;
using Gondwana.Scenes;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace BallRicoshet.Game;

public sealed class BallRicoshetGame : AvaloniaGameHost
{
    private const int WorldCols = 40;
    private const int WorldRows = 30;
    private const int TileSize = 64;

    private readonly List<Sprite> _sprites = new();

    public BallRicoshetGame(AvaloniaBitmapRenderSurfaceControl renderSurface)
        : base(renderSurface)
    {
    }

    protected override Scene CreateInitialScene()
    {
        Log("[Game] scene begin");
        var scene = new Scene();
        scene.AddLayer(WorldCols, WorldRows, TileSize, TileSize, 0, 1.0f,
            CoordinateSystemTypes.Orthogonal);
        Log($"[Game] scene layers={scene.Count}");
        return scene;
    }

    protected override void CreateInitialViews()
    {
        Log("[Game] views begin");
        var host = RenderSurface?.Host;
        if (host is null) return;
        var vm = host.ViewManager;
        if (vm is null) return;

        vm.ConfigureSingleFullView(1.0f, 0);

        if (vm.Views is not null && vm.Views.Count > 0)
        {
            var view = vm.Views[0];
            if (view.Camera is not null)
            {
                view.Camera.SnapTo(new PointF(WorldCols * TileSize / 2f, WorldRows * TileSize / 2f));
                Log("[Game] camera snapped");
            }
        }
    }

    protected override void CreateSprites()
    {
        Log("[Game] CreateSprites: TODO");
    }
    protected override void CreateDirectDrawings()
    {
        Log("[Game] CreateDirectDrawings begin");

        var host = RenderSurface?.Host;

        if (host is null)
        {
            Log("[Game] Host is NULL");
            return;
        }

        var vm = host.ViewManager;

        if (vm is null || vm.Views.Count == 0)
        {
            Log("[Game] View is NULL");
            return;
        }

        var view = vm.Views[0];

        var rectangle = new DirectRectangle(
            System.Drawing.Color.Red,
            host,
            view,
            new System.Drawing.Rectangle(100, 100, 300, 200),
            "TestRectangle"
        );

        rectangle.Visible = true;
        rectangle.Opacity = 1.0f;
        rectangle.SetFilled(true);

        Log($"[Game] DirectDrawingManager.Count={DirectDrawingManager.Instance.Count}");
    }

    public static void Log(string line)
    {
        try
        {
            File.AppendAllText(
                Path.Combine(AppContext.BaseDirectory, "startup_log.txt"),
                line + Environment.NewLine);
        }
        catch { }
    }
}