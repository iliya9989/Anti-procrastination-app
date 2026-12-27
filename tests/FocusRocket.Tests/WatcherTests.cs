using System.Drawing;
using System.Windows.Forms;
using FocusRocket.App.Platform;

namespace FocusRocket.Tests;

/// <summary>What counts as visible, tried with real windows. They show coloured windows on the screen for a few seconds.</summary>
[Trait("kind", "screen"), Collection("screen")]
public class WatcherTests
{
    sealed record Spec(string Name, int X, int Y, int W, int H) { public bool Overlay, Own, Min, Cloak; }

    sealed class TestForm : Form
    {
        readonly Spec s;
        public TestForm(Spec spec) { s = spec; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true; AutoScaleMode = AutoScaleMode.None; BackColor = spec.Name == "A" ? Color.SteelBlue : Color.Firebrick; if (spec.Overlay) Opacity = .01; }
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80; if (s is { Overlay: true }) p.ExStyle |= 0x20; return p; } }
    }

    static string Seen = "";

    static bool Noticeable(params Spec[] specs)
    {
        var forms = new List<TestForm>(); var own = new HashSet<IntPtr>(); IntPtr target = 0;
        foreach (var s in specs) // from the bottom to the top
        {
            var f = new TestForm(s); f.Show();
            Native.SetWindowPos(f.Handle, -1, s.X, s.Y, s.W, s.H, 0x10 | 0x40);
            if (s.Cloak) { int one = 1; Native.DwmSetInt(f.Handle, 13, ref one, 4); }
            if (s.Min) Native.ShowWindowAsync(f.Handle, 7);
            if (s.Own) own.Add(f.Handle);
            if (s.Name == "A") target = f.Handle;
            forms.Add(f);
        }
        Application.DoEvents();
        // Moving to a screen with another scale makes WinForms resize the window, so the size is set once more
        for (int i = 0; i < specs.Length; i++) if (!specs[i].Min) Native.SetWindowPos(forms[i].Handle, -1, specs[i].X, specs[i].Y, specs[i].W, specs[i].H, 0x10);
        for (int i = 0; i < 8; i++) { Application.DoEvents(); Thread.Sleep(20); }
        bool res = new WindowWatcher().Scan(0, own.Contains).Any(w => w.Handle == target && w.Noticeable);
        Native.GetWindowRect(target, out var r); Native.DwmGetInt(target, 14, out int cloaked, 4);
        Seen = $"visible={Native.IsWindowVisible(target)} cloaked={cloaked} {r.Left},{r.Top} {r.Width}x{r.Height}";
        forms.ForEach(f => f.Close()); Application.DoEvents();
        return res;
    }

    [Fact]
    public void Sees_exactly_what_a_person_sees()
    {
        var wrong = new List<string>(); int count = 0;
        var t = new Thread(() =>
        {
            Native.SetThreadDpiAwarenessContext(-4); // real pixels on every screen, as in the program itself
            var p = Screen.PrimaryScreen!.Bounds; int x = p.X + 300, y = p.Y + 300;
            void Check(string name, bool want, params Spec[] s) { count++; if (Noticeable(s) != want) wrong.Add(name + " [" + Seen + "]"); }
            Check("single window", true, new Spec("A", x, y, 800, 600));
            Check("fully covered", false, new("A", x + 100, y + 100, 600, 400), new("B", x, y, 800, 600));
            Check("covered by two halves", false, new("A", x, y, 800, 600), new("B", x, y, 400, 600), new("C", x + 400, y, 400, 600));
            Check("half visible", true, new("A", x, y, 800, 600), new("B", x + 400, y, 400, 600));
            Check("narrow strip", false, new("A", x, y, 800, 600), new("B", x + 100, y, 700, 600));
            Check("corner 310x210", true, new("A", x, y, 800, 600), new("B", x + 310, y, 490, 600), new("C", x, y + 210, 310, 390));
            Check("corner 290x190", false, new("A", x, y, 800, 600), new("B", x + 290, y, 510, 600), new("C", x, y + 190, 290, 410));
            Check("hole in the middle", true, new("A", x, y, 800, 600), new("B", x + 350, y + 250, 100, 100));
            Check("minimised", false, new Spec("A", x, y, 800, 600) { Min = true });
            Check("another virtual desktop", false, new Spec("A", x, y, 800, 600) { Cloak = true });
            Check("under a transparent overlay", true, new Spec("A", x, y, 800, 600), new Spec("O", x - 50, y - 50, 900, 700) { Overlay = true });
            Check("under our own window", true, new Spec("A", x, y, 800, 600), new Spec("R", x, y, 800, 600) { Own = true });
            Check("half off the screen", true, new Spec("A", p.Right - 400, y, 800, 600));
            if (Screen.AllScreens.FirstOrDefault(s => !s.Primary) is { } o)
            {
                double k = Native.ScaleOf(Native.MonitorFromRect(ref Unsafe(new RECT(o.Bounds.X + 10, o.Bounds.Y + 10, o.Bounds.X + 20, o.Bounds.Y + 20)), 2));
                Check("second screen, big", true, new Spec("A", o.Bounds.X + 200, o.Bounds.Y + 200, (int)(400 * k), (int)(300 * k)));
                Check("second screen, small", false, new Spec("A", o.Bounds.X + 200, o.Bounds.Y + 200, (int)(250 * k), (int)(190 * k)));
                Check("across both screens", true, new Spec("A", Math.Max(p.X, o.Bounds.X) - 700, y, 1400, 700));
            }
        });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {count} wrong: {string.Join(", ", wrong)}"); Assert.True(count >= 13);
    }

    static RECT _r; static ref RECT Unsafe(RECT r) { _r = r; return ref _r; }
}
