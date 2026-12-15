using System;
using System.Threading.Tasks;

namespace BallRicoshet.Systems;

public static class PlayerSession
{
    public static string CurrentUid { get; private set; } = "";
    public static UserProfile? CurrentProfile { get; private set; }
    public static bool IsOwner => CurrentUid == "z5wGimrE8mbE4SaoQVVWZWzgxwjb32";

    /// <summary>true, если последнее сохранение в облако не прошло (повторим по таймеру).</summary>
    public static bool CloudDirty { get; private set; }

    public static event Action? ProfileChanged;

    public static void SetProfile(string uid, UserProfile? profile)
    {
        CurrentUid = uid;
        CurrentProfile = profile;
        ProfileChanged?.Invoke();
    }

    public static void RaiseChanged() => ProfileChanged?.Invoke();

    public static async Task SaveAsync()
    {
        if (CurrentProfile is null || string.IsNullOrEmpty(CurrentUid)) return;
        LocalProfileStore.Save(CurrentProfile);          // сначала локально Ч это мгновенно и надЄжно
        bool ok = false;
        try { ok = await FirebaseDatabaseService.SaveProfileAsync(CurrentUid, CurrentProfile); }
        catch { }
        CloudDirty = !ok;
    }
}