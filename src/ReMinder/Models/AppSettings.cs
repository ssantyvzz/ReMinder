namespace ReMinder.Models;

public sealed record AppSettings
{
    public string? Language { get; init; }  // "en" or "es"; null follows the system language
    public AppTheme Theme { get; init; }
}
