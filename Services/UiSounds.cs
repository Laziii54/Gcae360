namespace CarScanner.Services;

/// <summary>
/// Small success sounds (scan finished, adapter connected, codes cleared, PRO active, recording start/stop).
///
/// Safety rules, because this must never be able to hurt the app:
/// - <see cref="Play"/> returns at once, never throws and never touches the screen; the sound is prepared and started
///   on a background thread.
/// - It is called only after the result is known (never from a tap handler), so a tap that was refused or ignored makes
///   no sound.
/// - <see cref="UiSoundGate"/> limits the rate: no bursts, no repeats.
/// - Three failures in a row switch the sounds off for the rest of the session; the app keeps working as before.
/// - One switch in Settings (Sound effects). The phone's silent mode and other audio are respected by the platform code.
/// </summary>
public static partial class UiSounds
{
    public const string EnabledKey = "ui_sounds_enabled";

    private const int MaximumFailures = 3;

    private static readonly UiSoundGate Gate = new();
    private static readonly SemaphoreSlim FileLock = new(1, 1);
    private static bool? _enabled;
    private static int _failures;

    public static bool IsEnabled
    {
        get => _enabled ??= Preferences.Default.Get(EnabledKey, true);
        set
        {
            _enabled = value;
            Preferences.Default.Set(EnabledKey, value);
        }
    }

    public static void Play(UiSoundKind kind)
    {
        try
        {
            if (!IsEnabled ||
                Volatile.Read(ref _failures) >= MaximumFailures ||
                !Gate.TryPlay(kind))
            {
                return;
            }

            _ = Task.Run(() => PlayAsync(kind));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"UI sound skipped: {ex.Message}");
        }
    }

    private static async Task PlayAsync(UiSoundKind kind)
    {
        try
        {
            var path = await EnsureFileAsync(FileName(kind)).ConfigureAwait(false);
            PlatformPlay(path);
            Interlocked.Exchange(ref _failures, 0);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _failures);
            System.Diagnostics.Debug.WriteLine($"UI sound failed: {ex.Message}");
        }
    }

    private static string FileName(UiSoundKind kind) => kind switch
    {
        UiSoundKind.ScanFinished => "ui_scan_done.wav",
        UiSoundKind.Connected => "ui_connected.wav",
        UiSoundKind.CodesCleared => "ui_codes_cleared.wav",
        UiSoundKind.ProActivated => "ui_pro_active.wav",
        UiSoundKind.RecordingStarted => "ui_record_start.wav",
        UiSoundKind.RecordingSaved => "ui_record_stop.wav",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>The platform players read a real file, so the bundled sound is copied to the cache folder once.</summary>
    private static async Task<string> EnsureFileAsync(string fileName)
    {
        var folder = Path.Combine(FileSystem.CacheDirectory, "ui_sounds");
        var path = Path.Combine(folder, fileName);
        if (File.Exists(path) && new FileInfo(path).Length > 0)
            return path;

        await FileLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (File.Exists(path) && new FileInfo(path).Length > 0)
                return path;

            Directory.CreateDirectory(folder);
            var temp = path + ".tmp";
            await using (var source = await FileSystem.OpenAppPackageFileAsync(fileName).ConfigureAwait(false))
            await using (var target = File.Create(temp))
            {
                await source.CopyToAsync(target).ConfigureAwait(false);
            }

            File.Move(temp, path, overwrite: true);
            return path;
        }
        finally
        {
            FileLock.Release();
        }
    }

    /// <summary>Implemented per platform (Android, iOS). Not implemented elsewhere: no sound, no error.</summary>
    static partial void PlatformPlay(string path);
}
