using NAudio.CoreAudioApi;

namespace MicBoost;

/// <summary>
/// Device enumeration based on NAudio's MMDeviceEnumerator.
/// Only capture endpoints are exposed as microphone inputs so playback devices are never touched.
/// </summary>
internal static class CoreAudio
{
    public static List<MicrophoneDevice> EnumerateMicrophones()
    {
        var result = new List<MicrophoneDevice>();
        using var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
        for (int i = 0; i < devices.Count; i++)
        {
            var device = devices[i];
            result.Add(new MicrophoneDevice(device.ID, device.FriendlyName));
        }
        return result;
    }

    public static List<VirtualOutput> EnumerateVirtualOutputs()
    {
        var result = new List<VirtualOutput>();
        using var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        for (int i = 0; i < devices.Count; i++)
        {
            var device = devices[i];
            string name = device.FriendlyName ?? string.Empty;
            if (name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Virtual Cable", StringComparison.OrdinalIgnoreCase)
                || name.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Virtual Audio", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(new VirtualOutput(device.ID, name));
            }
        }
        return result;
    }

    /// <summary>Finds a real (non-virtual) active render device, preferring the current default.</summary>
    public static VirtualOutput? FindRealRenderDevice()
    {
        using var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        MMDevice? fallback = null;
        for (int i = 0; i < devices.Count; i++)
        {
            var d = devices[i];
            string name = d.FriendlyName ?? string.Empty;
            if (name.Contains("CABLE", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Virtual Cable", StringComparison.OrdinalIgnoreCase)
                || name.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase)
                || name.Contains("Virtual Audio", StringComparison.OrdinalIgnoreCase))
                continue;
            if (fallback == null) fallback = d;
            try
            {
                var def = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                if (def != null && def.ID == d.ID) return new VirtualOutput(d.ID, name);
            }
            catch { }
        }
        return fallback != null ? new VirtualOutput(fallback.ID, fallback.FriendlyName ?? "扬声器") : null;
    }

    public static bool IsVirtualCapture(string name) =>
        name.Contains("CABLE Output", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Virtual Cable", StringComparison.OrdinalIgnoreCase)
        || name.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Virtual Audio", StringComparison.OrdinalIgnoreCase);

    public readonly record struct VirtualOutput(string Id, string Name)
    {
        public override string ToString() => Name;
    }
}

internal sealed class MicrophoneDevice
{
    public MicrophoneDevice(string id, string name)
    {
        Id = id;
        Name = name;
    }

    public string Id { get; }
    public string Name { get; }
    public override string ToString() => Name;
}
