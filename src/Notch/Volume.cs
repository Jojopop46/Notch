using System.Runtime.InteropServices;

namespace Notch;

/// <summary>Volumen general de Windows (altavoz predeterminado), vía Core Audio.</summary>
static class Volume
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        int NotImpl1();
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object endpoint);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        int NotImpl1(); int NotImpl2(); int NotImpl3(); int NotImpl4(); // Register/Unregister notify, GetChannelCount, SetMasterVolumeLevel
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        int NotImpl5(); // GetMasterVolumeLevel
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        int NotImpl6(); int NotImpl7(); int NotImpl8(); int NotImpl9(); // canales
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    // Se pide el dispositivo cada vez: si cambias de altavoz a audífonos, sigue al predeterminado.
    static IAudioEndpointVolume? Endpoint()
    {
        try
        {
            var e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            if (e.GetDefaultAudioEndpoint(0, 1, out var device) != 0) return null; // eRender, eMultimedia
            var iid = typeof(IAudioEndpointVolume).GUID;
            return device.Activate(ref iid, 23, IntPtr.Zero, out var o) == 0 ? (IAudioEndpointVolume)o : null; // CLSCTX_ALL
        }
        catch (COMException) { return null; } // sin dispositivo de audio
    }

    /// <summary>0–1, o null si no hay dispositivo de salida.</summary>
    public static double? Level => Endpoint() is { } v && v.GetMasterVolumeLevelScalar(out var l) == 0 ? l : null;

    public static bool Muted => Endpoint() is { } v && v.GetMute(out var m) == 0 && m;

    public static void SetLevel(double level)
    {
        var ctx = Guid.Empty;
        if (Endpoint() is { } v) { v.SetMasterVolumeLevelScalar((float)Math.Clamp(level, 0, 1), ref ctx); v.SetMute(false, ref ctx); }
    }

    public static void SetMuted(bool mute)
    {
        var ctx = Guid.Empty;
        Endpoint()?.SetMute(mute, ref ctx);
    }
}
