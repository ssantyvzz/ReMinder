using System.Globalization;
using System.IO;
using System.Reflection;

namespace ReMinder.Services;

public enum SoundKind { Default, Silent, BuiltIn, Custom }

/// <param name="Kind">Audio mode stored in the reminder.</param>
/// <param name="Source">Resource name (built-in) or file path (custom), or null if there is nothing to play.</param>
public sealed record ResolvedSound(SoundKind Kind, string? Source)
{
    /// <summary>A missing sound keeps the Windows chime as fallback.</summary>
    public bool SilencesWindows => Kind == SoundKind.Silent || Source is not null;

    public Stream? Open() => Source is null ? null
        : Kind == SoundKind.BuiltIn ? Assembly.GetExecutingAssembly().GetManifestResourceStream(Source)
        : File.OpenRead(Source);
}

public sealed record BuiltInSound(string Value, string DisplayName);

/// <summary>
/// Interprets ReminderConfig.SoundPath: empty (Windows), "silent", "builtin:file.wav" or an external path.
/// </summary>
public static class SoundLibraryService
{
    public const string SilentValue = "silent";
    public const string BuiltInPrefix = "builtin:";

    private const string ResourcePrefix = "ReMinder.Sounds.";

    private static IEnumerable<string> Resources => Assembly.GetExecutingAssembly()
        .GetManifestResourceNames()
        .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal));

    public static IReadOnlyList<BuiltInSound> Discover() => Resources
        .Select(name => name[ResourcePrefix.Length..])
        .Select(file => new BuiltInSound(BuiltInPrefix + file, GetDisplayName(file)))
        .OrderBy(sound => sound.DisplayName, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    public static ResolvedSound Resolve(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return new(SoundKind.Default, null);
        if (value == SilentValue) return new(SoundKind.Silent, null);

        if (value.StartsWith(BuiltInPrefix, StringComparison.Ordinal))
        {
            var wanted = ResourcePrefix + value[BuiltInPrefix.Length..];
            return new(SoundKind.BuiltIn,
                Resources.FirstOrDefault(name => name.Equals(wanted, StringComparison.OrdinalIgnoreCase)));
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