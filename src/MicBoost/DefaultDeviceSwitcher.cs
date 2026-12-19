using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace MicBoost;

/// <summary>
/// Switches the system default CAPTURE device to the virtual microphone so applications
/// pick up the boosted signal without manually selecting CABLE Output.
///
/// Windows sometimes links the default capture and render devices for the same ERole
/// (especially eCommunications). To avoid changing the user's speakers, we snapshot the
/// render defaults first and restore them right after switching the microphone.
///
/// Uses the undocumented IPolicyConfig interface via CoCreateInstance (never a ComImport
/// coclass, which would collide with NAudio's COM activation cache).
/// </summary>
internal static class DefaultDeviceSwitcher
{
    private const int CLSCTX_ALL_NATIVE = 0x17;
    private static readonly Guid CLSID_PolicyConfigClient = new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
    private static readonly Guid IID_IPolicyConfig = new("F8679F50-850A-41CF-9C72-430F290290C8");

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(ref Guid rclsid, IntPtr pUnkOuter, int dwClsContext, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);

    private const int EConsole = 0;
    private const int EMultimedia = 1;
    private const int ECommunications = 2;
    private static readonly int[] Roles = { EConsole, EMultimedia, ECommunications };

    /// <summary>Snapshot of default devices for one data flow, keyed by ERole.</summary>
    public sealed class Snapshot
    {
        public Dictionary<int, string> Devices { get; } = new();
    }

    /// <summary>Records the current default devices for the given data flow and all roles.</summary>
    public static Snapshot GetDefaults(DataFlow flow)
    {
        var snapshot = new Snapshot();
        using var enumerator = new MMDeviceEnumerator();
        foreach (int role in Roles)
        {
            try
            {
                var device = enumerator.GetDefaultAudioEndpoint(flow, (Role)role);
                if (device != null) snapshot.Devices[role] = device.ID;
            }
            catch { /* role may have no default */ }
        }
        return snapshot;
    }

    /// <summary>Backward-compatible helper: capture defaults as a dictionary.</summary>
    public static Dictionary<int, string> CaptureDefaults() => GetDefaults(DataFlow.Capture).Devices;

    /// <summary>Sets the given device as default for its data flow across all roles.</summary>
    public static bool SetDefault(string deviceId, DataFlow flow)
    {
        object? obj = null;
        try
        {
            var clsid = CLSID_PolicyConfigClient;
            var iid = IID_IPolicyConfig;
            int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL_NATIVE, ref iid, out obj);
            Marshal.ThrowExceptionForHR(hr);
            if (obj is not IPolicyConfig policy) return false;

            bool allOk = true;
            foreach (int role in Roles)
            {
                int result = policy.SetDefaultEndpoint(deviceId, role);
                if (result != 0) allOk = false;
            }
            return allOk;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (obj != null) Marshal.ReleaseComObject(obj);
        }
    }

    /// <summary>Sets the given capture device as default for all roles.</summary>
    public static bool SetDefaultCapture(string deviceId) => SetDefault(deviceId, DataFlow.Capture);

    /// <summary>
    /// Forces all render roles to the given device. Used to repair the eCommunications
    /// role that VB-CABLE's driver installer points at "CABLE Input".
    /// </summary>
    public static void SetRenderAllRoles(string deviceId) => SetDefault(deviceId, DataFlow.Render);

    /// <summary>Sets one render role to the given device.</summary>
    public static void SetRenderRole(string deviceId, int role) => SetDefaultForRole(deviceId, role);

    /// <summary>Restores a previously captured snapshot for its data flow.</summary>
    public static void Restore(Snapshot snapshot)
    {
        foreach (var pair in snapshot.Devices)
            SetDefaultForRole(pair.Value, pair.Key);
    }

    /// <summary>Backward-compatible helper: restore capture defaults.</summary>
    public static void RestoreCaptureDefaults(Dictionary<int, string> saved)
    {
        foreach (var pair in saved)
            SetDefaultForRole(pair.Value, pair.Key);
    }

    private static void SetDefaultForRole(string deviceId, int role)
    {
        object? obj = null;
        try
        {
            var clsid = CLSID_PolicyConfigClient;
            var iid = IID_IPolicyConfig;
            int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL_NATIVE, ref iid, out obj);
            if (hr != 0 || obj is not IPolicyConfig policy) return;
            policy.SetDefaultEndpoint(deviceId, role);
        }
        catch { }
        finally
        {
            if (obj != null) Marshal.ReleaseComObject(obj);
        }
    }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr ppFormat);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, int bDefault, IntPtr ppFormat);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr pEndpointFormat, IntPtr pMixFormat);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, int bDefault, IntPtr pmftDefaultPeriod, IntPtr pmftMinimumPeriod);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr pmftPeriod);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr pMode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr pMode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr key, IntPtr pv);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, IntPtr key, IntPtr pv);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, int eRole);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pwstrDeviceId, int bVisible);
    }
}
