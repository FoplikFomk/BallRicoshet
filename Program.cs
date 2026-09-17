using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;

namespace BallRicoshet;

internal static class Program
{
    private static readonly string LogPath =
        Path.Combine(AppContext.BaseDirectory, "startup_log.txt");

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            File.WriteAllText(LogPath, $"[{DateTime.Now:HH:mm:ss}] START\n");
        }
        catch { /* если не можем писать Ч не критично */ }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Write("=== APPDOMAIN UNHANDLED ===");
            Write(e.ExceptionObject?.ToString() ?? "(null)");
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Write("=== UNOBSERVED TASK ===");
            Write(e.Exception.ToString());
        };

        try
        {
            Write("Building AppBuilder...");
            var builder = BuildAvaloniaApp();

            Write("Starting desktop lifetime...");
            builder.StartWithClassicDesktopLifetime(args);

            Write("Lifetime ended normally.");
        }
        catch (Exception ex)
        {
            Write("=== STARTUP EXCEPTION ===");
            Write(ex.ToString());
            throw;
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder
            .Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
    }

    private static void Write(string line)
    {
        try
        {
            File.AppendAllText(LogPath, line + Environment.NewLine);
        }
        catch { }
    }
}