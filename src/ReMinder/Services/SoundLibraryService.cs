using System.Globalization;
using System.IO;

namespace ReMinder.Services;

public enum SoundKind { Default, Silent, BuiltIn, Custom }

/// <param name="Kind">Audio mode stored in the reminder.</param>
/// <param name="FilePath">Existing file to play, or null if there is none.</param>
public sealed record ResolvedSound(SoundKind Kind, string? FilePath)
{
    /// <summary>A missing file keeps the Windows chime as fallback.</summary>
    public bool SilencesWindows => Kind == SoundKind.Silent || FilePath is not null;
}

public sealed record BuiltInSound(string Value, string DisplayName);

/// <summary>
/// Interprets ReminderConfig.SoundPath: empty (Windows), "silent", "builtin:file.wav" or an external path.
/// </summary>
public static class SoundLibraryService
{
    public const string SilentValue = "silent";
    public const string BuiltInPrefix = "builtin:";

    private static string Folder => Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds");

    public static IReadOnlyList<BuiltInSound> Discover()
    {
        try
        {
            if (!Directory.Exists(Folder)) return [];
            return Directory.EnumerateFiles(Folder, "*.wav")
                .Select(path => Path.GetFileName(path))
                .Select(file => new BuiltInSound(BuiltInPrefix + file, GetDisplayName(file)))
                .OrderBy(sound => sound.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public static ResolvedSound Resolve(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new(SoundKind.Default, null);
        if (value == SilentValue) return new(SoundKind.Silent, null);

        if (value.StartsWith(BuiltInPrefix, StringComparison.Ordinal))
        {
            // GetFileName keeps an imported value from leaving the sounds folder
            var path = Path.Combine(Folder, Path.GetFileName(value[BuiltInPrefix.Length..]));
            return new(SoundKind.BuiltIn, File.Exists(path) ? path : null);
        }

        return new(SoundKind.Custom, File.Exists(value) ? value : null);
    }

    /// <summary>"soft_chime.wav" becomes "Soft Chime", unless a "Sound_File_soft_chime" text exists.</summary>
    public static string GetDisplayName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        var key = $"Sound_File_{name}";
        var localized = LocalizationService.Get(key);
        return localized != key
            ? localized
            : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.Replace('_', ' ').Replace('-', ' '));
    }
}
