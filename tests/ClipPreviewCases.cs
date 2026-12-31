namespace Ripple;

public partial class Shell
{
    async Task ClipPreviewCases(string temp, Action<bool, string> check, Func<string, Task> snap)
    {
        var path = Path.Combine(temp, "edit-fixture.wav");
        using (var wav = new WaveFileWriter(path, new WaveFormat(48000, 16, 2)))
        {
            var frames = new float[48000 * 6];
            for (int i = 0; i < frames.Length / 2; i++)
            {
                float amplitude = .012f * (1 + MathF.Sin(i / 2800f));
                frames[i * 2] = amplitude * MathF.Sin(i * .073f);
                frames[i * 2 + 1] = amplitude * MathF.Cos(i * .042f);
            }
            wav.WriteSamples(frames, 0, frames.Length);
        }
        var clip = Ripple.Clip.From(path);
        clip.Name = "试听测试";
        foreach (bool reverse in new[] { false, true })
        {
            var edit = new ClipEdit(clip, .324, 2.481, reverse, true, .65f);
            string output = Path.Combine(temp, "edited.wav");
            Cut(edit, output);
            using var previewAudio = new EditedAudio(edit);
            using var exported = new WaveFileReader(output);
            byte[] expected = new byte[exported.Length];
            exported.ReadExactly(expected);
            byte[] actual = new byte[expected.Length + 4];
            int bytes = 0;
            while (bytes < expected.Length)
            {
                int n = previewAudio.Read(actual, bytes + 4, Math.Min(1156, expected.Length - bytes));
                if (n == 0) break;
                bytes += n;
            }
            check(bytes == edit.Frames * 4 && expected.AsSpan().SequenceEqual(actual.AsSpan(4)) && previewAudio.Read(actual, 0, 128) == 0,
                $"preview matches exported stereo PCM with fade + gain (reverse={reverse})");
        }
        var old = editing;
        lib.Clips.Add(clip);
        editing = clip;
        lib.Route = OutputRoute.Microphone;
        lib.Output = "";
        lib.Appearance = "深色";
        Restyle();
        Go(Screen.Studio);
        Root.UpdateLayout();
        var sliders = FindVisual<Slider>(Surface).ToArray();
        sliders[0].Value = .35;
        sliders[1].Value = 2.65;
        sliders[2].Value = 0; // exercise actual WASAPI playback silently
        var wave = FindVisual<Wave>(Surface).Single();
        check(wave.Progress > .1 && wave.SelectionEnd < .9, "waveform marks both selection boundaries");
        static async Task Until(Func<bool> condition)
        {
            for (int i=0; i<100 && !condition(); i++) await Task.Delay(30);
        }
        toggleCut!();
        await Until(() => cutPreview is { Position: > 0 });
        check(cutPreview is { Playing:true } && !audio.Active && audio.Current == null && !audio.Connected,
            "preview uses local output even under microphone-only routing");
        var session=cutPreview;
        void Wheel(int delta)
        {
            wave.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta)
                { RoutedEvent = Mouse.PreviewMouseWheelEvent });
            Root.UpdateLayout();
        }
        double originalWidth = wave.ActualWidth;
        Wheel(60);
        check(wave.ActualWidth > originalWidth && wave.ActualWidth < originalWidth * 1.2, "fractional wheel zoom");
        Wheel(-60);
        check(Math.Abs(wave.ActualWidth-originalWidth)<1,"wheel restores full waveform");
        Wheel(120);
        await snap("wave-tools");
        check(wave.VisibleWidth > 0 && wave.VisibleWidth < wave.ActualWidth, "zoom limits drawing to visible waveform");
        var bar = FindVisual<System.Windows.Controls.Primitives.ScrollBar>(Surface).First(b=>b.IsVisible && b.Orientation==Orientation.Horizontal);
        check(bar.ActualWidth>400 && bar.ActualHeight<15, $"horizontal scroll rail spans wave {bar.ActualWidth} x {bar.ActualHeight} min {bar.MinHeight}");
        StopShare();
        Root.UpdateLayout();
        check(wave.IsLoaded && session==cutPreview && session!=null,"zoom and share stop preserve active edit preview");
        toggleCut!();
        await Task.Delay(150);
        int pausedAt = cutPreview!.Position;
        await Task.Delay(140);
        check(cutPreview.Paused && cutPreview.Position == pausedAt && wave.CursorPosition != null, "preview pauses and keeps its cursor");
        toggleCut!();
        await Until(() => cutPreview?.Position > pausedAt);
        check(cutPreview?.Position > pausedAt, "preview resumes");
        await snap("clip-audition");
        sliders[2].Value = .3;
        check(cutPreview == null && wave.CursorPosition == null, "changing edit parameters cancels stale audio");
        sliders[2].Value = 0;
        var switches = FindVisual<Button>(Surface).Where(b => b.Content is Border && b.Padding == new Thickness(0)).ToList();
        switches[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        toggleCut!();
        await Until(() => wave.CursorPosition.HasValue && cutPreview?.Position > 0);
        double? from = wave.CursorPosition;
        await Task.Delay(170);
        check(wave.CursorPosition < from, "reversed edit moves playhead from right to left");
        StopCutPreview();
        wave.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.GotMouseCaptureEvent });
        sliders[1].Value = 1.5;
        sliders[1].Value = .55;
        wave.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.LostMouseCaptureEvent });
        check(HandleEditKey(Key.Z,ModifierKeys.Control),"Ctrl+Z in studio");
        check(wave.IsLoaded && Math.Abs(sliders[1].Value-2.65)<.001, "undo restores range in existing editor");
        check(HandleEditKey(Key.Z,ModifierKeys.Control | ModifierKeys.Shift),"Ctrl+Shift+Z in studio");
        check(Math.Abs(sliders[1].Value-.55)<.001, "redo keeps waveform and range");
        toggleCut!();
        await Until(() => cutPreview == null);
        check(cutPreview == null && wave.CursorPosition == null, "preview resets on completion");
        toggleCut!();
        StopAll();
        check(cutPreview == null, "panic cancels preview during preparation");
        toggleCut!();
        Go(Screen.Library);
        check(!HandleEditKey(Key.Z,ModifierKeys.Control) && !HandleEditKey(Key.Z,ModifierKeys.Control | ModifierKeys.Shift), "history shortcuts inactive outside studio");
        check(cutPreview == null && toggleCut == null, "leaving studio releases preview and shortcut");
        Go(Screen.Studio);
        Root.UpdateLayout();
        var after=FindVisual<Slider>(Surface).ToArray();
        check(Math.Abs(after[0].Value-.35)<.001 && Math.Abs(after[1].Value-.55)<.001 && after[2].Value==0,"draft survives tab changes");
        Go(Screen.Library);
        editing = old;
        lib.Clips.Remove(clip);
    }
}
