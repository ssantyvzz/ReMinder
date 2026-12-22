using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;

namespace ReMinder.Services;

public sealed class AudioPlayerService : IDisposable
{
    private const uint SoundAsync = 0x0001;
    private const uint SoundAlias = 0x00010000;

    private readonly Lock _gate = new();
    private SoundPlayer? _player;
    private bool _disposed;

    /// <summary>Plays the reminder's own sound without blocking. The toast handles every other case.</summary>
    public void Play(string? soundValue)
    {
        if (SoundLibraryService.Resolve(soundValue).Source is null) return;
        _ = Task.Run(() =>
        {
            if (TryPlay(soundValue) is { } error) Debug.WriteLine(error);
        });
    }

    /// <summary>
    /// Plays any sound mode, falling back to the Windows sound.
    /// Returns an error message, or null on success.
    /// </summary>
    public string? TryPlay(string? soundValue)
    {
        lock (_gate)
        {
            if (_disposed) return null;
            Stop();

            var sound = SoundLibraryService.Resolve(soundValue);
            if (sound.Kind == SoundKind.Silent) return null;
            if (sound.Source is null)
            {
                PlayWindowsSound();
                return sound.Kind == SoundKind.Default ? null : LocalizationService.Get("Audio_Missing");
            }

            try
            {
                // Load() copies the audio into memory, so the stream can be closed afterwards
                using var stream = sound.Open();
                _player = new SoundPlayer(stream);
                _player.Load();
                _player.Play();
                return null;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException
                                           or UnauthorizedAccessException or TimeoutException)
            {
                PlayWindowsSound();
                return LocalizationService.Format("Audio_Failed", ex.Message);
            }
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _player?.Stop();
            _player?.Dispose();
            _player = null;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            Stop();
            _disposed = true;
        }
    }

    // The same sound Windows uses for notifications
    private static void PlayWindowsSound() =>
        PlaySound("Notification.Default", IntPtr.Zero, SoundAlias | SoundAsync);

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySound(string name, IntPtr module, uint flags);
}