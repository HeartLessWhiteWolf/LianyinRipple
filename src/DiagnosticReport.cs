using System.Text.Json;

namespace Ripple;

// A fixed set of non-identifying values. Never include exception text, paths, names or IDs.
internal static class DiagnosticReport
{
    internal static string Create(Library library, Engine audio) => JsonSerializer.Serialize(new
    {
        format = 1,
        version = typeof(DiagnosticReport).Assembly.GetName().Version?.ToString(),
        windowsBuild = Environment.OSVersion.Version.Build,
        process64Bit = Environment.Is64BitProcess,
        clipCount = library.Clips.Count,
        trashCount = library.Trash.Count,
        hasMicExtension = Devices.Installed != "",
        outputIsDefault = library.Output == "",
        sending = audio.Connected,
        sharing = audio.Selected != 0,
        playing = audio.Current != null && !audio.Paused,
        muted = audio.Muted,
        voiceEnabled = audio.Voice != 0,
        privateMemoryMiB = Math.Round(Process.GetCurrentProcess().PrivateMemorySize64 / 1048576d, 1)
    }, new JsonSerializerOptions { WriteIndented = true });
}
