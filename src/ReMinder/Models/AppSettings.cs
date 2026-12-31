namespace ReMinder.Models;

public sealed record AppSettings
{
    public string? Language { get; init; }  // "en" or "es"; null follows the system language
    public AppTheme Theme { get; init; }
    public bool MuteIndefinitely { get; init; }
    public DateTimeOffset? MuteUntilUtc { get; init; }

    public bool IsMuted(DateTimeOffset nowUtc) => MuteIndefinitely || MuteUntilUtc > nowUtc;
}
