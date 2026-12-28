using System.Runtime.InteropServices;

namespace FocusRocket.App.Platform;

/// <summary>
/// Which programs can be heard now: a player with a lecture or a call. For Chrome the extension tells the same about every tab.
/// It is asked only when nobody has touched the laptop for long, so the sound system of Windows is not loaded for nothing.
/// </summary>
static class Listener
{
    const float Silence = .0005f;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceList;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceList { void _1(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IDevice device); }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(ref Guid what, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object got); }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessionManager { void _1(); void _2(); [PreserveSig] int GetSessionEnumerator(out ISessions sessions); }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions { [PreserveSig] int GetCount(out int count); [PreserveSig] int GetSession(int number, [MarshalAs(UnmanagedType.IUnknown)] out object session); }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession { void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); [PreserveSig] int GetProcessId(out uint process); }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { [PreserveSig] int GetPeakValue(out float peak); }

    /// <summary>True when one of these programs plays sound, itself or through a helper process with the same file.</summary>
    public static bool Hears(IReadOnlyCollection<uint> programs)
    {
        if (programs.Count == 0) return false;
        try
        {
            var loud = Loud();
            if (loud.Overlaps(programs)) return true;
            var files = programs.Select(FileOf).Where(f => f.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return loud.Any(p => files.Contains(FileOf(p)));
        }
        catch (Exception e) when (e is COMException or InvalidCastException) { return false; } // no sound device, or it is being changed right now
    }

    static HashSet<uint> Loud()
    {
        var res = new HashSet<uint>();
        var manager = typeof(ISessionManager).GUID;
        if (((IDeviceList)new DeviceList()).GetDefaultAudioEndpoint(0, 1, out var device) != 0 || device.Activate(ref manager, 23, 0, out object m) != 0 || ((ISessionManager)m).GetSessionEnumerator(out var all) != 0 || all.GetCount(out int count) != 0) return res;
        for (int i = 0; i < count; i++)
            if (all.GetSession(i, out object s) == 0 && ((IMeter)s).GetPeakValue(out float peak) == 0 && peak > Silence && ((ISession)s).GetProcessId(out uint process) >= 0 && process != 0) res.Add(process);
        return res;
    }

    static string FileOf(uint process)
    {
        IntPtr p = Native.OpenProcess(0x1000, false, process);
        if (p == 0) return "";
        try { return Native.ImagePath(p); } finally { Native.CloseHandle(p); }
    }
}
