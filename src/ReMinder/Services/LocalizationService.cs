using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace ReMinder.Services;

/// <summary>UI texts from Resources/Strings/*.json. Change the language on the UI thread only.</summary>
public sealed class LocalizationService : INotifyPropertyChanged
{
    public const string English = "en";
    public const string Spanish = "es";

    private readonly Dictionary<string, Dictionary<string, string>> _tables = new()
    {
        [English] = Load(English),
        [Spanish] = Load(Spanish)
    };

    private LocalizationService() => Language = Resolve(null);

    public static LocalizationService Instance { get; } = new();

    public string Language { get; private set; }
    public CultureInfo Culture => CultureInfo.GetCultureInfo(Language);

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? LanguageChanged;

    // Falls back to English, then to the key, so a missing text is easy to spot
    public string this[string key] =>
        _tables[Language].GetValueOrDefault(key) ?? _tables[English].GetValueOrDefault(key) ?? key;

    public static string Get(string key) => Instance[key];

    public static string Format(string key, params object[] args) =>
        string.Format(Instance.Culture, Get(key), args);

    public void SetLanguage(string? preference)
    {
        var language = Resolve(preference);
        if (language == Language) return;

        Language = language;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]")); // refreshes XAML bindings
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private static string Resolve(string? preference) =>
        preference is English or Spanish ? preference
        : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Spanish ? Spanish : English;

    private static Dictionary<string, string> Load(string language)
    {
        using var stream = Assembly.GetExecutingAssembly()
            .GetManifestResourceStream($"ReMinder.Strings.{language}.json")
            ?? throw new InvalidOperationException($"Missing language resource: {language}");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
    }
}
