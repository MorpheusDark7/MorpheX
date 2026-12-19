using System.Runtime.InteropServices;

namespace MorpheX.Core.Providers;

[ComVisible(true), Guid("fee7c112-e776-42b5-9bbf-0048524e2bd5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IMediaEngineNotify
{
    [PreserveSig] int EventNotify(uint code, nuint parameter, uint detail);
}

// Windows SDK mfmediaengine.h / mfobjects.h. Unused slots preserve COM method
// order. Only the playback HWND path is used, with no per-frame managed copies.
internal static class MediaEngineInterop
{
    internal static readonly Guid FactoryId = new("b44392da-499b-446b-a4cb-005fead0e6d5");
    internal static readonly Guid Callback = new("c60381b8-83a4-41f8-a3d0-de05076849a9");
    internal static readonly Guid PlaybackWindow = new("d988879b-67c9-4d92-baa7-6eadd446039d");

    [DllImport("mfplat.dll", ExactSpelling = true)]
    internal static extern int MFStartup(uint version = 0x20070, uint flags = 0);

    [DllImport("mfplat.dll", ExactSpelling = true)]
    internal static extern int MFShutdown();

    [DllImport("mfplat.dll", ExactSpelling = true)]
    internal static extern int MFCreateAttributes(out IAttributes attributes, uint size);

    [DllImport("ole32.dll", ExactSpelling = true)]
    internal static extern int PropVariantClear(ref Statistic value);

    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAttributes
    {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare();
        void GetUInt32(); void GetUInt64(); void GetDouble(); void GetGuid();
        void GetStringLength(); void GetString(); void GetAllocatedString();
        void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
        void SetItem(); void DeleteItem(); void DeleteAllItems(); void SetUInt32();
        void SetUInt64(in Guid key, ulong value);
        void SetDouble(); void SetGuid(); void SetString(); void SetBlob();
        void SetUnknown(in Guid key, [MarshalAs(UnmanagedType.IUnknown)] object value);
    }

    [ComImport, Guid("4d645ace-26aa-4688-9be1-df3516990b93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFactory
    {
        void CreateInstance(uint flags, IAttributes attributes, [MarshalAs(UnmanagedType.IUnknown)] out object engine);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Source { public float Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Destination { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    internal struct Statistic
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public uint Value;
    }

    [ComImport, Guid("83015ead-b1e6-40d0-a98a-37145ffe1ad1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IEngine
    {
        void GetError(); void SetErrorCode(); void SetSourceElements();
        void SetSource([MarshalAs(UnmanagedType.BStr)] string url);
        void GetCurrentSource(); void GetNetworkState(); void GetPreload(); void SetPreload();
        void GetBuffered(); void Load(); void CanPlayType();
        [PreserveSig] int GetReadyState();
        void IsSeeking();
        [PreserveSig] double GetCurrentTime();
        void SetCurrentTime(double time);
        void GetStartTime();
        [PreserveSig] double GetDuration();
        void IsPaused(); void GetDefaultPlaybackRate(); void SetDefaultPlaybackRate();
        void GetPlaybackRate();
        void SetPlaybackRate(double rate);
        void GetPlayed(); void GetSeekable(); void IsEnded(); void GetAutoPlay(); void SetAutoPlay();
        void GetLoop();
        void SetLoop([MarshalAs(UnmanagedType.Bool)] bool loop);
        void Play();
        void Pause();
        [PreserveSig] int GetMuted();
        void SetMuted([MarshalAs(UnmanagedType.Bool)] bool muted);
        [PreserveSig] double GetVolume();
        void SetVolume(double volume);
        void HasVideo(); void HasAudio();
        void GetNativeVideoSize(out uint width, out uint height);
        void GetVideoAspectRatio(out uint x, out uint y);
        void Shutdown();
        void TransferVideoFrame(); void OnVideoStreamTick();
        void SetSourceFromByteStream();
        void GetStatistics(int id, out Statistic statistic);
        void UpdateVideoStream(in Source source, in Destination destination, in uint border);
    }
}
