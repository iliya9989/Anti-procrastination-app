using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace FocusRocket.App.Platform;

/// <summary>
/// Tells when the laptop falls asleep. With Modern Standby the processor is not switched off, and a program hears about sleep
/// only if it has asked for it. So it is asked in two ways: about sleep itself and about the screen that goes dark first.
/// </summary>
public sealed class PowerWatch : IDisposable
{
    const int Message = 0x218, Suspend = 4, ResumeByPerson = 7, Resume = 0x12, SettingChanged = 0x8013;
    static readonly Guid Display = new("2b84c20e-ad23-4ddf-93db-05ffbd7efca5"); // the screen of this session: for a person who works from another computer it is not the screen of the laptop

    readonly HwndSource _window;
    readonly IntPtr _sleep, _display;
    bool _asleep, _dark, _told;

    /// <summary>During a flight the screen does not go dark by itself, so a dark one means sleep or a closed lid.</summary>
    public bool Asleep => _asleep || _dark;
    public event Action? Changed;

    internal IntPtr Handle => _window.Handle;
    internal bool Listens => _sleep != 0 && _display != 0 && _told;

    public PowerWatch()
    {
        // A window nobody sees: Windows sends these messages only to windows
        _window = new(new HwndSourceParameters("Focus Rocket power " + Environment.ProcessId) { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 });
        _window.AddHook(Hook);
        _sleep = Native.RegisterSuspendResumeNotification(_window.Handle, 0);
        var display = Display;
        _display = Native.RegisterPowerSettingNotification(_window.Handle, ref display, 0);
    }

    IntPtr Hook(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
    {
        if (message != Message) return 0;
        bool was = Asleep;
        switch ((int)w)
        {
            case Suspend: _asleep = true; break;
            case Resume or ResumeByPerson: _asleep = false; break;
            // After the number of the setting and the length comes the state: 0 is dark, 1 is bright, 2 is dimmed.
            // A bright screen also ends a sleep whose end nobody reported, otherwise the flight would stand forever
            case SettingChanged when l != 0 && Marshal.PtrToStructure<Guid>(l) == Display: _told = true; _dark = Marshal.ReadInt32(l, 20) == 0; if (!_dark) _asleep = false; break;
        }
        if (was != Asleep) Changed?.Invoke();
        return 0;
    }

    public void Dispose()
    {
        if (_sleep != 0) Native.UnregisterSuspendResumeNotification(_sleep);
        if (_display != 0) Native.UnregisterPowerSettingNotification(_display);
        _window.Dispose();
    }
}
