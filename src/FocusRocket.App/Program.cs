using FocusRocket.App.Platform;

namespace FocusRocket.App;

/// <param name="Speed">Only for tests: how many times faster the time of a flight goes.</param>
/// <param name="Mute">Only for tests: no sounds and the clipboard stays untouched.</param>
/// <param name="Trace">Only for tests: writes down what Chrome says and what was decided. Has full addresses, so it does not exist in the release.</param>
/// <param name="Port">Only for tests: other ports, so that the person's own Chrome does not talk to a test.</param>
/// <param name="Quiet">Only for tests: the mini window is drawn out of sight and the keys are left alone, so a long flight does not disturb anyone.</param>
/// <param name="Key">Only for tests: the key pressed together with Ctrl and Alt. It belongs to one program on the whole laptop, and the person may be flying right now.</param>
/// <param name="Door">Only for tests: see TestDoor.</param>
/// <param name="Still">Only for tests: «Ты на месте?» comes as for a person. Otherwise it would come in every test, because nobody touches the mouse there.</param>
/// <param name="Only">Only for tests: watch the windows of these processes and leave the person's own windows alone.</param>
public sealed record Options(string Folder, bool Resume, int Restarts, double Speed, IReadOnlySet<uint>? Only = null, bool Mute = false, bool Trace = false, int Port = 47811, bool Quiet = false, uint Key = 0x08, bool Door = false, bool Still = false)
{
    public static Options Parse(string[] a)
    {
        string folder = Data.Store.DefaultFolder; bool resume = false; int restarts = 0; double speed = 1; HashSet<uint>? only = null; bool mute = false, trace = false, quiet = false, door = false, still = false; int port = 47811; uint key = 0x08;
#if DEBUG
        // Tests pass their limits this way too, so that a program restarted by the watchdog keeps them
        a = [.. a, .. (Environment.GetEnvironmentVariable("FOCUS_ROCKET_TEST") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)];
#endif
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "--data" && i + 1 < a.Length) folder = Path.GetFullPath(a[++i]);
            else if (a[i] == "--resume" && i + 2 < a.Length) { resume = true; folder = a[++i]; restarts = int.Parse(a[++i]); }
#if DEBUG
            else if (a[i] == "--only" && i + 1 < a.Length) only = [.. a[++i].Split(',').Select(uint.Parse)];
            else if (a[i] == "--mute") mute = true;
            else if (a[i] == "--trace") trace = true;
            else if (a[i] == "--quiet") quiet = true;
            else if (a[i] == "--door") door = true;
            else if (a[i] == "--still") still = true;
            else if (a[i] == "--key" && i + 1 < a.Length) key = uint.Parse(a[++i]);
            else if (a[i] == "--port" && i + 1 < a.Length) port = int.Parse(a[++i]);
            else if (a[i] == "--speed" && i + 1 < a.Length) speed = double.Parse(a[++i], global::System.Globalization.CultureInfo.InvariantCulture);
#endif
        }
        return new(folder, resume, restarts, speed, only, mute, trace, port, quiet, key, door, still);
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        // The watchdog must stay small, so it leaves before anything of the interface is loaded
        if (args is ["--spawn-watch", ..]) { Watchdog.Spawn(args); return 0; }
        if (args is ["--watch", ..]) { Watchdog.Watch(args); return 0; }
        return RunInterface(args);
    }

    static int RunInterface(string[] args)
    {
        // Small pixel pictures do not need the graphics card, and its driver alone takes 70 MB: 204 MB in a flight instead of 278
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        var app = new App(Options.Parse(args));
        app.InitializeComponent();
        return app.Run();
    }
}
