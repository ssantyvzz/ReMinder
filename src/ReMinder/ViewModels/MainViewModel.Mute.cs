using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed partial class MainViewModel
{
    public event Action? MuteExpired;

    public bool IsMuted => Settings.IsMuted(DateTimeOffset.UtcNow);
    public bool IsMutedIndefinitely => Settings.MuteIndefinitely;

    public string MuteText
    {
        get
        {
            if (!IsMuted) return string.Empty;
            if (Settings.MuteIndefinitely || Settings.MuteUntilUtc is not { } until)
                return LocalizationService.Get("Mute_Indefinite");

            var left = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling((until - DateTimeOffset.UtcNow).TotalSeconds)));
            return LocalizationService.Format("Mute_Remaining", left.ToString(@"h\:mm\:ss"));
        }
    }

    /// <summary>A null duration mutes until the user turns notifications back on.</summary>
    public void Mute(TimeSpan? duration) =>
        SetMute(duration is null, DateTimeOffset.UtcNow + duration);

    public void Unmute() => SetMute(false, null);

    /// <summary>Called on every tick: ends an expired mute and refreshes the countdown.</summary>
    public void RefreshMute()
    {
        if (!Settings.MuteIndefinitely && Settings.MuteUntilUtc <= DateTimeOffset.UtcNow)
        {
            Unmute();
            MuteExpired?.Invoke();
        }
        else NotifyMute();
    }

    private void SetMute(bool indefinitely, DateTimeOffset? untilUtc)
    {
        Settings = Settings with { MuteIndefinitely = indefinitely, MuteUntilUtc = untilUtc };
        Try(() => _storage.SaveSettings(Settings));
        NotifyMute();
    }

    private void NotifyMute()
    {
        OnPropertyChanged(nameof(IsMuted));
        OnPropertyChanged(nameof(MuteText));
    }
}