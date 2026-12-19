using System.Runtime.InteropServices;

namespace MorpheX.Services;

/// <summary>
/// Ultra-lightweight Windows CoreAudio WASAPI peak meter.
/// Reads the default multimedia audio endpoint peak level.
/// The IMMDeviceEnumerator vtable starts after IUnknown's 3 slots,
/// so EnumAudioEndpoints is slot[3] and GetDefaultAudioEndpoint is slot[4].
/// We model this by including a dummy EnumAudioEndpoints first.
/// </summary>
public sealed class AudioPeakMeter : IDisposable
{
    private IAudioMeterInformation? _meter;
    private bool _initialized;

    public float GetPeak()
    {
        try
        {
            if (!_initialized || _meter == null)
                InitializeMeter();

            if (_meter != null && _meter.GetPeakValue(out float peak) == 0)
                return Math.Clamp(peak, 0f, 1f);
        }
        catch
        {
            // Audio device changed or unavailable — reset so we re-init next tick
            if (_meter != null) { Marshal.ReleaseComObject(_meter); _meter = null; }
            _initialized = false;
        }
        return 0f;
    }

    private void InitializeMeter()
    {
        _initialized = true;
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            // eRender=0, eMultimedia=1
            enumerator.GetDefaultAudioEndpoint(0, 1, out IMMDevice dev);
            if (dev != null)
            {
                var iid = typeof(IAudioMeterInformation).GUID;
                // CLSCTX_ALL = 23
                dev.Activate(ref iid, 23, IntPtr.Zero, out object meterObj);
                _meter = meterObj as IAudioMeterInformation;
            }
        }
        catch
        {
            _meter = null;
        }
    }

    public void Dispose()
    {
        if (_meter != null) { Marshal.ReleaseComObject(_meter); _meter = null; }
    }

    // Endpoint peaks include our own wallpapers. Check individual sessions only
    // when wallpaper audio is enabled, and leave the visualizer meter untouched.
    internal static bool IsExternalSession(int result, uint pid, int state) =>
        // AUDCLNT_S_NO_SINGLE_PROCESS only identifies the creator of a shared
        // session. It cannot tell us whether the wallpaper is the sound source.
        result == 0 && pid != 0 && pid != Environment.ProcessId && state == 1;

    internal static uint AudibleAppId()
    {
        IMMDeviceEnumerator? devices = null;
        IMMDevice? output = null;
        object? manager = null;
        ISessionList? sessions = null;
        try
        {
            devices = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            if (devices.GetDefaultAudioEndpoint(0, 1, out output) < 0) return 0;
            var id = typeof(ISessionManager).GUID;
            if (output.Activate(ref id, 23, IntPtr.Zero, out manager) < 0) return 0;
            ((ISessionManager)manager).GetSessionEnumerator(out sessions);
            sessions.GetCount(out int count);
            for (int i = 0; i < count; i++)
            {
                object? session = null;
                try
                {
                    sessions.GetSession(i, out session);
                    if (session is not ISessionControl control || control.GetState(out int state) != 0 ||
                        !IsExternalSession(control.GetProcessId(out uint pid), pid, state)) continue;

                    // Session peaks can include sound before the Windows mixer
                    // applies mute or attenuation. Check both before ducking.
                    if (session is IAudioMeterInformation meter && meter.GetPeakValue(out float peak) == 0 &&
                        peak > .005f && session is ISimpleAudioVolume volume &&
                        volume.GetMute(out bool muted) == 0 && !muted && volume.GetMasterVolume(out float level) == 0 &&
                        peak * level > .005f) return pid;
                }
                catch (COMException) { /* A session closed while the list was being sampled. */ }
                finally { if (session != null) Marshal.ReleaseComObject(session); }
            }
        }
        catch (COMException) { /* The output device can disappear mid-sample. */ }
        finally
        {
            if (sessions != null) Marshal.ReleaseComObject(sessions);
            if (manager != null) Marshal.ReleaseComObject(manager);
            if (output != null) Marshal.ReleaseComObject(output);
            if (devices != null) Marshal.ReleaseComObject(devices);
        }
        return 0;
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionManager
    {
        void GetAudioSessionControl();
        void GetSimpleAudioVolume();
        void GetSessionEnumerator(out ISessionList sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionList
    {
        void GetCount(out int count);
        void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISessionControl
    {
        [PreserveSig] int GetState(out int state);
        void GetDisplayName();
        void SetDisplayName();
        void GetIconPath();
        void SetIconPath();
        void GetGroupingParam();
        void SetGroupingParam();
        void RegisterAudioSessionNotification();
        void UnregisterAudioSessionNotification();
        void GetSessionIdentifier();
        void GetSessionInstanceIdentifier();
        [PreserveSig] int GetProcessId(out uint processId);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, IntPtr context);
        [PreserveSig] int GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, IntPtr context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }

    #region COM Interfaces

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    // Full IMMDeviceEnumerator vtable (post-IUnknown slots):
    //   [0] EnumAudioEndpoints
    //   [1] GetDefaultAudioEndpoint
    //   [2] GetDevice
    //   [3] RegisterEndpointNotificationCallback
    //   [4] UnregisterEndpointNotificationCallback
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string pwstrId, out IMMDevice ppDevice);
        int RegisterEndpointNotificationCallback(IntPtr pClient);
        int UnregisterEndpointNotificationCallback(IntPtr pClient);
    }

    // IMMDevice vtable (post-IUnknown):
    //   [0] Activate
    //   [1] OpenPropertyStore
    //   [2] GetId
    //   [3] GetState
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        int OpenPropertyStore(int stgmAccess, out IntPtr ppProperties);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
        int GetState(out int pdwState);
    }

    // IAudioMeterInformation vtable (post-IUnknown):
    //   [0] GetPeakValue
    //   [1] GetMeteringChannelCount
    //   [2] GetChannelsPeakValues
    //   [3] QueryHardwareSupport
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioMeterInformation
    {
        [PreserveSig] int GetPeakValue(out float pfPeak);
        int GetMeteringChannelCount(out int pnChannelCount);
        int GetChannelsPeakValues(int u32ChannelCount, [Out] float[] afPeakValues);
        int QueryHardwareSupport(out int pdwHardwareSupportMask);
    }

    #endregion
}
