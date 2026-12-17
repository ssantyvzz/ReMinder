using System.Diagnostics;
using System.IO;
using System.Media;

namespace ReMinder.Services;

public sealed class AudioPlayerService : IDisposable
{
    private readonly Lock _gate = new();
    private SoundPlayer? _player;
    private bool _disposed;

    /// <summary>Plays an alert without blocking the caller. Failures are only logged.</summary>
    public void Play(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        _ = Task.Run(() =>
        {
            if (TryPlay(path) is { } error) Debug.WriteLine(error);
        });
    }

    /// <summary>Plays a .wav file. Returns an error message, or null on success.</summary>
    public string? TryPlay(string? path)
    {
        lock (_gate)
        {
            if (_disposed) return null;
            Stop();
            if (!File.Exists(path)) return LocalizationService.Get("Audio_Missing");
            try
            {
                _player = new SoundPlayer(path);
                _player.Load();
                _player.Play();
                return null;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException
                                           or UnauthorizedAccessException or TimeoutException)
            {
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
}
