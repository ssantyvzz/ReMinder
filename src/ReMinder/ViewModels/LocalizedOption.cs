using ReMinder.Services;

namespace ReMinder.ViewModels;

/// <summary>A list item whose label follows the current language.</summary>
public sealed class LocalizedOption<T>(T value, string key) : ViewModelBase
{
    public T Value { get; } = value;
    public string Label => LocalizationService.Get(key);
    public void Refresh() => OnPropertyChanged(nameof(Label));
}
