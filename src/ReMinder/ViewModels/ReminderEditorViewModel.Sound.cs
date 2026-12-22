using System.IO;
using System.Windows.Threading;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed partial class ReminderEditorViewModel
{
    private const string DefaultSound = "";
    private const string CustomSound = "custom";

    private readonly AudioPlayerService _audio;
    private readonly Func<string, string?> _pickFile;
    private string _selectedSound = DefaultSound;
    private string? _customSoundPath;
    private string _soundError = "";

    public IReadOnlyList<Option<string>> SoundOptions { get; }

    public string SelectedSound
    {
        get => _selectedSound;
        set
        {
            if (value is null || value == _selectedSound) return;
            var previous = _selectedSound;
            _audio.Stop();
            SetSound(value);

            // Deferred so the dropdown closes before the dialog opens
            if (value == CustomSound && _customSoundPath is null)
                Dispatcher.CurrentDispatcher.BeginInvoke(() => PickCustomSound(previous));
        }
    }

    /// <summary>The value stored in the reminder.</summary>
    public string? SoundPath => _selectedSound switch
    {
        DefaultSound => null,
        CustomSound => _customSoundPath,
        _ => _selectedSound
    };

    public bool IsCustomSound => _selectedSound == CustomSound;
    public bool CanTestSound => _selectedSound != SoundLibraryService.SilentValue;
    public string CustomSoundName => Path.GetFileName(_customSoundPath) ?? "";
    public string SoundError { get => _soundError; private set => Set(ref _soundError, value); }

    // Builds the dropdown and selects the stored value
    private List<Option<string>> CreateSoundOptions(string? stored)
    {
        List<Option<string>> options =
        [
            new(DefaultSound, LocalizationService.Get("Sound_Default")),
            new(SoundLibraryService.SilentValue, LocalizationService.Get("Sound_Silent")),
            .. SoundLibraryService.Discover().Select(s => new Option<string>(s.Value, s.DisplayName))
        ];

        switch (SoundLibraryService.Resolve(stored).Kind)
        {
            case SoundKind.Silent:
                _selectedSound = SoundLibraryService.SilentValue;
                break;
            case SoundKind.Custom:
                (_selectedSound, _customSoundPath) = (CustomSound, stored);
                break;
            case SoundKind.BuiltIn:
                var match = options.Find(o => string.Equals(o.Value, stored, StringComparison.OrdinalIgnoreCase));
                if (match is null)
                {
                    // Keep the stored value so saving does not silently drop it
                    var file = stored![SoundLibraryService.BuiltInPrefix.Length..];
                    match = new(stored, LocalizationService.Format("Sound_NotFound",
                        SoundLibraryService.GetDisplayName(file)));
                    options.Add(match);
                }
                _selectedSound = match.Value;
                break;
        }

        options.Add(new(CustomSound, LocalizationService.Get("Sound_Custom")));
        return options;
    }

    private void PickCustomSound(string fallback)
    {
        var path = _pickFile($"{LocalizationService.Get("Editor_SoundFilter")} (*.wav)|*.wav");
        if (path is not null) _customSoundPath = path;
        SetSound(path is null ? fallback : CustomSound);
    }

    private void SetSound(string value)
    {
        _selectedSound = value;
        SoundError = "";
        OnPropertyChanged(nameof(SelectedSound));
        OnPropertyChanged(nameof(SoundPath));
        OnPropertyChanged(nameof(IsCustomSound));
        OnPropertyChanged(nameof(CanTestSound));
        OnPropertyChanged(nameof(CustomSoundName));
    }
}
