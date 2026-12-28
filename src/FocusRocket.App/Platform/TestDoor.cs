#if DEBUG
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Interop;
using System.Windows.Threading;

namespace FocusRocket.App.Platform;

/// <summary>
/// Only for tests, does not exist in the release. On a desktop nobody sees Windows makes every press wait two seconds for the
/// keyboard that never comes, so the tests ask the program itself: the same thing is pressed, only without that road.
/// </summary>
static class TestDoor
{
    public const string Name = "Focus Rocket test door ";
    [StructLayout(LayoutKind.Sequential)] struct Message { public IntPtr Number; public int Size; public IntPtr Text; }
    static HwndSource? _door;
    /// <summary>How many times the person of the test has touched the mouse or the keyboard. The real person may be working now, and that must not count.</summary>
    public static uint? Touches { get; private set; }

    public static void Open()
    {
        Touches = 0;
        _door = new(new HwndSourceParameters(Name + Environment.ProcessId) { Width = 0, Height = 0, WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80 });
        _door.AddHook((IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (message != 0x4A) return 0; // the message that carries a text from one program to another
            handled = true;
            var m = Marshal.PtrToStructure<Message>(l);
            string what = Marshal.PtrToStringUni(m.Text, m.Size / 2);
            if (what != "touch") return Do((int)m.Number, what);
            Touches++;
            return 1;
        });
    }

    /// <returns>1 when it is done, 2 when there is no such thing any more, 3 when it cannot be pressed now.</returns>
    static int Do(int number, string what)
    {
        foreach (var s in PresentationSource.CurrentSources.OfType<HwndSource>().ToList())
        {
            if (s.RootVisual is not UIElement root || UIElementAutomationPeer.CreatePeerForElement(root) is not { } top || Find(top, number) is not { } p) continue;
            if (what == "focus") { (p as UIElementAutomationPeer)?.Owner.Focus(); return 1; }
            if (!p.IsEnabled()) return 3;
            if (what == "press" && p.GetPattern(PatternInterface.Invoke) is IInvokeProvider button) button.Invoke(); // it only stands in the queue, as always
            else if (what == "choose" && p.GetPattern(PatternInterface.SelectionItem) is ISelectionItemProvider line) line.Select();
            else if (what == "open" && p.GetPattern(PatternInterface.ExpandCollapse) is IExpandCollapseProvider closed) closed.Expand();
            else if (what == "close" && p.GetPattern(PatternInterface.ExpandCollapse) is IExpandCollapseProvider open) open.Collapse();
            else if (what.StartsWith("value ") && p.GetPattern(PatternInterface.Value) is IValueProvider box) box.SetValue(what["value ".Length..]);
            else return 2;
            return 1;
        }
        return 2;
    }

    static AutomationPeer? Find(AutomationPeer p, int number) => p.GetHashCode() == number ? p : p.GetChildren()?.Select(c => Find(c, number)).FirstOrDefault(x => x is not null);
}
#endif
