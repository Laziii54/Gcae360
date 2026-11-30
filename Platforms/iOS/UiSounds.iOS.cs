using AudioToolbox;
using Foundation;

namespace CarScanner.Services;

public static partial class UiSounds
{
    private static readonly Dictionary<string, SystemSound> Cached = new();

    // A system sound follows the silent switch, mixes with other audio and leaves the app's audio session alone, so
    // music or navigation prompts from other apps keep playing and the app's own audio (the performance video) is not
    // affected.
    static partial void PlatformPlay(string path)
    {
        SystemSound? sound;
        lock (Cached)
        {
            if (!Cached.TryGetValue(path, out sound))
            {
                sound = SystemSound.FromFile(NSUrl.FromFilename(path));
                if (sound is null)
                    return;

                Cached[path] = sound;
            }
        }

        sound.PlaySystemSound();
    }
}
