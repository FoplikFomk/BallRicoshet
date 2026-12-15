using System;
using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace BallRicoshet.Systems;

/// <summary>Удерживает курсор внутри окна игры (Windows). При сворачивании и Alt+Tab отпускает.</summary>
public static class CursorLock
{
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

    [DllImport("user32.dll")] private static extern bool ClipCursor(ref RECT r);
    [DllImport("user32.dll", EntryPoint = "ClipCursor")] private static extern bool ClipCursorOff(IntPtr r);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref POINT p);

    private static bool _locked;
    private static Window? _hooked;

    public static void Update(Window? w)
    {
        if (!OperatingSystem.IsWindows() || w == null) return;
        if (_hooked != w) { w.Deactivated += (_, _) => Release(); _hooked = w; }
        if (!w.IsActive) { Release(); return; }

        var h = w.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (h == IntPtr.Zero || !GetClientRect(h, out var rc)) return;

        var tl = new POINT { X = rc.Left, Y = rc.Top };
        var br = new POINT { X = rc.Right, Y = rc.Bottom };
        ClientToScreen(h, ref tl);
        ClientToScreen(h, ref br);
        var clip = new RECT { Left = tl.X, Top = tl.Y, Right = br.X, Bottom = br.Y };
        ClipCursor(ref clip);
        _locked = true;
    }

    public static void Release()
    {
        if (!_locked || !OperatingSystem.IsWindows()) return;
        ClipCursorOff(IntPtr.Zero);
        _locked = false;
    }
}