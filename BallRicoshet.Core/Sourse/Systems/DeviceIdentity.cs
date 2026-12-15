using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BallRicoshet.Systems;

/// <summary>Постоянный ID устройства (GUID в локальной папке) + ключ подписи локального сохранения.</summary>
public static class DeviceIdentity
{
    public static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BallRicoshet");

    private static string? _id;

    public static string Id
    {
        get
        {
            if (_id != null) return _id;
            try
            {
                Directory.CreateDirectory(DataDir);
                var path = Path.Combine(DataDir, "device.id");
                if (File.Exists(path))
                {
                    var s = File.ReadAllText(path).Trim();
                    if (s.Length >= 16) return _id = s;
                }
                _id = Guid.NewGuid().ToString("N");
                File.WriteAllText(path, _id);
            }
            catch { _id ??= Guid.NewGuid().ToString("N"); }
            return _id;
        }
    }

    internal static byte[] SignKey => SHA256.HashData(Encoding.UTF8.GetBytes(Id + "|BLR-v1-salt"));
}