using System.Text.Json;

namespace Ripple;

// The serialized contract has no free-form strings and no reference to any
// domain object, device, log entry or exception. Review changes with its schema test.
internal static class DiagnosticReport
{
    internal readonly record struct Status(bool ExtensionInstalled, bool Listening, bool Monitoring,
        bool Recording, int RegisteredClipKeys);

    sealed record Summary(int Format, int[] Version, int WindowsBuild, bool Process64Bit,
        int Clips, int Trash, int Rules, int CustomVoices, int AssignedClipKeys, int RegisteredClipKeys,
        bool ClipKeysEnabled, bool DefaultOutput, bool ExtensionInstalled, bool BusConnected,
        bool Sharing, bool Playing, bool Paused, bool Muted, bool VoiceEnabled, bool Listening,
        bool Monitoring, bool Recording, bool EngineError, long PrivateMiB, long WorkingSetMiB);

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    internal static string Create(Library data, Engine engine, Status status)
    {
        using var process = Process.GetCurrentProcess();
        var version = typeof(DiagnosticReport).Assembly.GetName().Version!;
        var report = new Summary(2, [version.Major, version.Minor, version.Build],
            Environment.OSVersion.Version.Build, Environment.Is64BitProcess,
            data.Clips.Count, data.Trash.Count, data.Rules.Count, data.Voices.Count,
            data.Clips.Count(c => !string.IsNullOrWhiteSpace(c.Hotkey)), status.RegisteredClipKeys,
            data.ClipHotkeys, data.Output == "", status.ExtensionInstalled, engine.Connected,
            engine.Selected != 0, engine.Current != null && !engine.Paused, engine.Paused, engine.Muted,
            engine.Voice != 0, status.Listening, status.Monitoring, status.Recording,
            !string.IsNullOrEmpty(engine.Error), process.PrivateMemorySize64 >> 20, process.WorkingSet64 >> 20);
        return JsonSerializer.Serialize(report, Options);
    }
}
