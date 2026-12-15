using System;
using System.IO;

namespace BallRicoshet.Systems;

public static class AppLog
{
    public static void Write(string line)
    {
        try
        {
            Directory.CreateDirectory(DeviceIdentity.DataDir);
            File.AppendAllText(Path.Combine(DeviceIdentity.DataDir, "startup_log.txt"), line + Environment.NewLine);
        }
        catch { }
    }
}