using Android.Media;

namespace CarScanner.Services;

public static partial class UiSounds
{
    private static readonly object PlayerLock = new();
    private static MediaPlayer? _player;

    // "Assistance sonification" is the stream for interface sounds: it follows the phone's silent mode, mixes with other
    // audio and does not ask for audio focus, so music or navigation prompts keep playing.
    static partial void PlatformPlay(string path)
    {
        lock (PlayerLock)
        {
            ReleaseCurrent();

            var player = new MediaPlayer();
            try
            {
                var attributes = new AudioAttributes.Builder()
                    .SetUsage(AudioUsageKind.AssistanceSonification)!
                    .SetContentType(AudioContentType.Sonification)!
                    .Build()!;

                player.SetAudioAttributes(attributes);
                player.SetDataSource(path);
                player.SetVolume(0.7f, 0.7f);
                player.Completion += (_, _) => ReleaseFinished(player);
                player.Prepare();
                player.Start();
                _player = player;
            }
            catch
            {
                try { player.Release(); } catch { }
                throw;
            }
        }
    }

    private static void ReleaseCurrent()
    {
        var current = _player;
        _player = null;
        if (current is null)
            return;

        try { current.Stop(); } catch { }
        try { current.Release(); } catch { }
    }

    private static void ReleaseFinished(MediaPlayer player)
    {
        lock (PlayerLock)
        {
            if (ReferenceEquals(_player, player))
                _player = null;

            try { player.Release(); } catch { }
        }
    }
}
