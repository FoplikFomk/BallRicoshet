using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace BallRicoshet.Systems;

/// <summary>Время по серверам Google (заголовок Date). Не зависит от часов ПК, после синхронизации не меняется при их переводе.</summary>
public static class ServerClock
{
	private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
	private static readonly SemaphoreSlim Gate = new(1, 1);
	private static DateTime _baseUtc;
	private static readonly Stopwatch Sw = new();
	private static volatile bool _synced;

	public static bool IsSynced => _synced;
	public static DateTime UtcNow => _synced ? _baseUtc + Sw.Elapsed : DateTime.UtcNow;

	public static async Task<bool> SyncAsync()
	{
		await Gate.WaitAsync();
		try
		{
			if (_synced) return true;
			for (int i = 0; i < 3; i++)
			{
				try
				{
					using var res = await Http.GetAsync("https://firestore.googleapis.com/", HttpCompletionOption.ResponseHeadersRead);
					if (res.Headers.Date is { } d)
					{
						_baseUtc = d.UtcDateTime;
						Sw.Restart();
						_synced = true;
						return true;
					}
				}
				catch { }
				await Task.Delay(1500);
			}
			return false;
		}
		finally { Gate.Release(); }
	}
}