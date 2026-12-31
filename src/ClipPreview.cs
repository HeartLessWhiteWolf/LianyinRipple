namespace Ripple;

// Local monitoring is independent of the main player, its route, PTT and repeat.
internal sealed class ClipPreview : IDisposable
{
    readonly CancellationTokenSource stop = new();
    readonly ClipEdit edit;
    readonly string output;
    public volatile bool Paused, Playing;
    public volatile int Position;
    public ClipPreview(ClipEdit edit, string output) { this.edit = edit; this.output = output; }
    public void Cancel() => stop.Cancel();
    public Task PlayAsync() => Task.Run(Play);
    public void Dispose() => stop.Dispose();

    void Play()
    {
        var token = stop.Token;
        using var source = new EditedAudio(edit, token);
        token.ThrowIfCancellationRequested();
        using var devices = new MMDeviceEnumerator();
        // Do not silently redirect a private audition to a different device.
        using var device = output == "" ? devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
                                        : devices.GetDevice(output);
        using var player = new WasapiOut(device, AudioClientShareMode.Shared, true, 45);
        player.Init(source);
        var finished = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        player.PlaybackStopped += (_, e) => finished.TrySetResult(e.Exception);
        token.ThrowIfCancellationRequested();
        try
        {
            player.Play();
            Playing = true;
            bool paused = false;
            while (!finished.Task.IsCompleted && !token.WaitHandle.WaitOne(25))
            {
                if (player.PlaybackState == PlaybackState.Stopped) continue;
                if (paused != Paused)
                {
                    paused = Paused;
                    if (paused) player.Pause();
                    else player.Play();
                }
                Position = source.Position;
            }
            if (finished.Task.IsCompleted && finished.Task.Result is { } error) throw error;
        }
        finally { player.Stop(); }
    }
}
