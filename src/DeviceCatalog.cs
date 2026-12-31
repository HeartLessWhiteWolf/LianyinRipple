using NAudio.CoreAudioApi.Interfaces;

namespace Ripple;

internal sealed record DeviceCatalog(Device[] Inputs, Device[] Outputs, string Installed)
{
    internal Device? Bound => Installed == "" ? null :
        Inputs.FirstOrDefault(d => d.Id.EndsWith(Installed, StringComparison.OrdinalIgnoreCase));

    internal static DeviceCatalog Read() => new(Devices.All(DataFlow.Capture).ToArray(),
        [new("", "跟随系统默认输出"), ..Devices.All(DataFlow.Render)], Devices.Installed);
}

// Core Audio invokes these on system threads. Only post a notification here.
internal sealed class EndpointEvents(Action notify) : IMMNotificationClient
{
    public void OnDeviceAdded(string id) => notify();
    public void OnDeviceRemoved(string id) => notify();
    public void OnDeviceStateChanged(string id, DeviceState state) => notify();
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string id) => notify();
    public void OnPropertyValueChanged(string id, PropertyKey key)
    {
        // Volume / meter changes must not trigger enumeration.
        if (key.Equals(PropertyKeys.PKEY_Device_FriendlyName)) notify();
    }
}

public partial class Shell
{
    DeviceCatalog? devices;
    Action? syncDevices;
    MMDeviceEnumerator? watcher;
    EndpointEvents? endpointEvents;
    readonly DispatcherTimer deviceTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    Task? readingDevices;
    bool rescan, scanFailed;
    long refreshedAt;

    void StartDeviceWatch()
    {
        deviceTimer.Tick += (_, _) =>
        {
            deviceTimer.Stop();
            _ = RefreshDevices(true);
        };
        try
        {
            watcher = new MMDeviceEnumerator();
            endpointEvents = new EndpointEvents(() => Dispatcher.InvokeAsync(PlanDeviceScan));
            Marshal.ThrowExceptionForHR(watcher.RegisterEndpointNotificationCallback(endpointEvents));
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        _ = RefreshDevices();
    }

    void PlanDeviceScan()
    {
        if (closing) return;
        deviceTimer.Stop();
        deviceTimer.Start();
    }

    void StopDeviceWatch()
    {
        deviceTimer.Stop();
        if (watcher == null) return;
        try
        {
            if (endpointEvents != null) watcher.UnregisterEndpointNotificationCallback(endpointEvents);
        }
        catch (Exception ex) { Debug.WriteLine(ex); }
        watcher.Dispose();
    }

    Task RefreshDevices(bool force = false)
    {
        if (closing) return Task.CompletedTask;
        if (readingDevices is { IsCompleted: false })
        {
            rescan |= force;
            return readingDevices;
        }
        if (!force && !scanFailed && devices != null && Environment.TickCount64 - refreshedAt < 30000)
            return Task.CompletedTask;
        return readingDevices = ScanDevices();
    }

    async Task ScanDevices()
    {
        do
        {
            rescan = false;
            DeviceCatalog snapshot;
            try { snapshot = await Task.Run(DeviceCatalog.Read); }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                scanFailed = true;
                if (!closing) syncDevices?.Invoke();
                continue;
            }
            if (closing) return;
            refreshedAt = Environment.TickCount64;
            bool changed = scanFailed || devices == null || devices.Installed != snapshot.Installed ||
                !devices.Inputs.SequenceEqual(snapshot.Inputs) || !devices.Outputs.SequenceEqual(snapshot.Outputs);
            scanFailed = false;
            if (changed) ApplyDevices(snapshot);
        } while (rescan && !closing);
    }

    void ApplyDevices(DeviceCatalog snapshot)
    {
        devices = snapshot;
        string previous = micName;
        micName = snapshot.Bound?.Name.Replace("麦克风 (", "").TrimEnd(')') ?? "未绑定麦克风";
        syncDevices?.Invoke();
        if (micName != previous)
        {
            Navigate();
            RefreshVoiceUi();
        }
    }

    TextBlock DeviceLabel(double size, string color, bool bold = false, bool shorten = false)
    {
        var label = Txt("", size, color, bold);
        void Sync() => label.Text = shorten ? micName.Replace(" Podcast Microphone", "") : micName;
        syncDevices += Sync;
        Sync();
        return label;
    }
}
