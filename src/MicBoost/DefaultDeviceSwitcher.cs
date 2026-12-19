using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace MicBoost;

/// <summary>
/// Switches the system default CAPTURE device to the virtual microphone so applications
/// pick up the boosted signal without the user manually selecting CABLE Output.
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

    /// <summary>Records the current default capture device for all roles before switching.</summary>
    public static Dictionary<int, string> CaptureDefaults()
    {
        var result = new Dictionary<int, string>();
        using var enumerator = new MMDeviceEnumerator();
        foreach (int role in Roles)
        {
            try
            {
                var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, (Role)role);
                if (device != null) result[role] = device.ID;
            }
            catch { /* role may have no default */ }
        }
        return result;
    }

    /// <summary>Sets the given capture device as default for all roles. Returns true if all succeeded.</summary>
    public static bool SetDefaultCapture(string deviceId)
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

    /// <summary>Restores previously recorded default capture devices.</summary>
    public static void RestoreCaptureDefaults(Dictionary<int, string> saved)
    {
        foreach (var pair in saved)
            SetDefaultCaptureForRole(pair.Value, pair.Key);
    }

    private static void SetDefaultCaptureForRole(string deviceId, int role)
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
