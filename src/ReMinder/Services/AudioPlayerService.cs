using System.IO;
using System.Media;

namespace ReMinder.Services;

public sealed class AudioPlayerService : IDisposable
{
    private SoundPlayer? _player;

    /// <summary>Plays a .wav file. Returns an error message, or null on success.</summary>
    public string? TryPlay(string? path)
    {
        Stop();
        if (!File.Exists(path)) return "Choose an existing .wav file first.";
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
            return $"Could not play the sound: {ex.Message}";
        }
    }

    public void Stop()
    {
        _player?.Stop();
        _player?.Dispose();
        _player = null;
    }

    public void Dispose() => Stop();
}
