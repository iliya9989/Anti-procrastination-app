// The installer and the uninstaller of Focus Rocket. One source, two programs: with the packed program inside it installs, without it it removes.
// It needs nothing but Windows 11: .NET Framework 4.8 is a part of it. Built by setup.sh.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Focus Rocket")]
[assembly: AssemblyProduct("Focus Rocket")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

/// <summary>Something the person has to know: the text goes to the screen as it is.</summary>
sealed class Stop : Exception { public Stop(string text) : base(text) { } }

/// <summary>Where everything lies. A person never sees these options; the checks use them to stay away from the real program.</summary>
sealed class Options
{
    static string Local(string path) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), path);

    public string Folder, Data = Local("FocusRocket"), Key = "FocusRocket";
    /// <summary>Where the quiet installer writes what has gone wrong.</summary>
    public string Log = Path.Combine(Path.GetTempPath(), "FocusRocketSetup.log"), Temp = Path.GetTempPath();
    public string Menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs), Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public string Pins = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
    public bool Quiet, NoDesktop, WithData, Everyone;
    /// <summary>A check with folders of its own: the program and the data of the person are left alone.</summary>
    public bool Own;
    /// <summary>The uninstaller that has made this copy of itself: a program cannot delete its own file.</summary>
    public int Parent;
    /// <summary>For the checks: the folder the person «chooses», without the window of Windows.</summary>
    public string Picked;
    /// <summary>For the checks: how high the screen is without the taskbar.</summary>
    public double? Screen;
    public string[] Args;

    public static Options Read(string[] a)
    {
        var o = new Options { Args = a };
        for (int i = 0; i < a.Length; i++)
        {
            string Next() => i + 1 < a.Length ? a[++i] : "";
            switch (a[i])
            {
                case "--quiet": o.Quiet = true; break;
                case "--no-desktop": o.NoDesktop = true; break;
                case "--with-data": o.WithData = true; break;
                case "--everyone": o.Everyone = true; break;
                case "--folder": o.Folder = Path.GetFullPath(Next()); o.Own = true; break;
                case "--data": o.Data = Path.GetFullPath(Next()); o.Own = true; break;
                case "--menu": o.Menu = Path.GetFullPath(Next()); break;
                case "--desktop": o.Desktop = Path.GetFullPath(Next()); break;
                case "--pins": o.Pins = Path.GetFullPath(Next()); break;
                case "--key": o.Key = Next(); break;
                case "--log": o.Log = Path.GetFullPath(Next()); break;
                case "--temp": o.Temp = Path.GetFullPath(Next()); break;
                case "--parent": int.TryParse(Next(), out o.Parent); break;
                case "--pick": o.Picked = Next(); break;
                case "--screen": o.Screen = double.Parse(Next()); break;
                case "--windows": CultureInfo.CurrentUICulture = new CultureInfo(Next()); Language.Now = Language.OfWindows; break; // a check of another Windows
                case "--language": Language.Now = Language.Find(Next()) ?? Language.Now; break;
            }
        }
        o.Folder = o.Folder ?? Installed(o) ?? Local(@"Programs\Focus Rocket");
        return o;
    }

    /// <summary>Where the program lies already, or null. An update has to go there, and not to the usual place. After an update that was cut off it may stand aside for the moment.</summary>
    public static string Installed(Options o)
    {
        using (var k = Registry.CurrentUser.OpenSubKey(o.RegistryPath)) return k?.GetValue("InstallLocation") is string folder && (Place.HasProgram(folder) || Place.HasProgram(folder + Work.Old)) ? folder : null;
    }

    public string Exe => Path.Combine(Folder, "FocusRocket.exe");
    public string MenuLink => Path.Combine(Menu, "Focus Rocket.lnk");
    public string DesktopLink => Path.Combine(Desktop, "Focus Rocket.lnk");
    public string RegistryPath => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Key;
}

/// <summary>Which folder the program may take. An installation replaces the whole folder, so it never takes one with other files.</summary>
static class Place
{
    const long Needed = 350L << 20; // the old version and the new one lie side by side for a moment

    /// <summary>The program, or what is left of it: an antivirus or a person may have taken some of its files.</summary>
    public static bool HasProgram(string folder) => new[] { "FocusRocket.exe", "FocusRocket.dll", "FocusRocket.Core.dll" }.Any(f => File.Exists(Path.Combine(folder, f)));
    /// <summary>It was put there by an installer, so all of the folder belongs to it. One file with a familiar name proves nothing.</summary>
    public static bool IsOurs(string folder) => HasProgram(folder) && File.Exists(Path.Combine(folder, Work.Remover));
    static bool IsOurs(Options o, string folder) => IsOurs(folder) || folder.Equals(Options.Installed(o), StringComparison.OrdinalIgnoreCase);
    static bool IsEmpty(string folder) => !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any();

    /// <summary>The program gets a folder of its own inside the chosen one.</summary>
    public static string Inside(Options o, string chosen)
    {
        chosen = Path.GetFullPath(chosen);
        bool own = IsOurs(o, chosen) || Path.GetFileName(chosen.TrimEnd('\\')).Equals("Focus Rocket", StringComparison.OrdinalIgnoreCase);
        return own ? chosen : Path.Combine(chosen, "Focus Rocket");
    }

    static bool Within(string folder, string other) => other != null && folder.StartsWith(other.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    /// <returns>What the person has to know, or null when everything is fine.</returns>
    public static string Trouble(Options o, string folder)
    {
        try
        {
            // After a move the old folder goes away with everything in it, and the folder with the data may be removed as well
            foreach (string outer in new[] { Options.Installed(o), o.Data }) if (Within(folder, outer)) return Texts.T("setup.folderTaken", outer);
            string disk = Path.GetPathRoot(folder);
            if (disk.StartsWith(@"\\") || new DriveInfo(disk).DriveType == DriveType.Network) return Texts.T("setup.folderNet", folder);
            if (!IsOurs(o, folder) && !IsEmpty(folder)) return Texts.T("setup.folderTaken", folder);
            // Windows alone knows who may write there, so a small folder is made for a moment beside the place of the program
            string near = Path.GetDirectoryName(folder); while (near != null && !Directory.Exists(near)) near = Path.GetDirectoryName(near);
            string trial = Path.Combine(near ?? disk, "FocusRocket-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(trial); Directory.Delete(trial);
            return new DriveInfo(disk).AvailableFreeSpace < Needed ? Texts.T("setup.diskFull") : null;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is System.Security.SecurityException) { return Texts.T("setup.folderClosed", folder); }
    }
}

/// <summary>The window of Windows where a folder is chosen or a new one is made.</summary>
static class FolderWindow
{
    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class Dialog { }
    [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDialog
    {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(uint count, IntPtr types); void SetFileTypeIndex(uint n); void GetFileTypeIndex(out uint n); void Advise(IntPtr events, out uint cookie); void Unadvise(uint cookie);
        void SetOptions(uint options); void GetOptions(out uint options); void SetDefaultFolder(IItem item); void SetFolder(IItem item); void GetFolder(out IItem item); void GetCurrentSelection(out IItem item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name); void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text); void GetResult(out IItem item);
    }
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IItem { void BindToHandler(IntPtr context, ref Guid handler, ref Guid id, out IntPtr result); void GetParent(out IItem parent); void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name); }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, out IItem item);

    /// <returns>Null when the person has changed their mind.</returns>
    public static string Ask(IntPtr owner, string title, string from)
    {
        try { return Choose(owner, title, from); } catch (COMException) { return null; } // a place that is not a real folder, a library for example
    }

    static string Choose(IntPtr owner, string title, string from)
    {
        var d = (IDialog)new Dialog();
        d.GetOptions(out uint options); d.SetOptions(options | 0x20 | 0x40); // folders only, and only those that lie on a disk
        d.SetTitle(title);
        while (from != null && !Directory.Exists(from)) from = Path.GetDirectoryName(from);
        var id = typeof(IItem).GUID;
        if (from != null && SHCreateItemFromParsingName(from, IntPtr.Zero, ref id, out var start) == 0) d.SetFolder(start);
        if (d.Show(owner) != 0) return null;
        d.GetResult(out var item); item.GetDisplayName(0x80058000, out string path);
        return path;
    }
}

/// <summary>What is done with files, shortcuts and the registry. It knows nothing about windows.</summary>
static class Work
{
    public const string Remover = "Uninstall.exe";
    /// <summary>Folders that stand aside while the work goes on, and then are deleted. Nobody names a folder of their own like this: a copy of the data made by hand may well be called «FocusRocket.old».</summary>
    public const string New = ".setup-new", Old = ".setup-old";
    static readonly Assembly Me = Assembly.GetExecutingAssembly();
    public static readonly string Version = FileVersionInfo.GetVersionInfo(Me.Location).FileVersion;
    public static bool Installs => Me.GetManifestResourceInfo("payload.zip") != null;

    // ---- the running program ----

    /// <summary>All copies of the program, wherever they lie, because they share the data. Only the checks look at one folder.</summary>
    static List<Process> Running(Options o)
    {
        var mine = new[] { o.Folder, Options.Installed(o) ?? o.Folder }.Select(d => Path.Combine(d, "FocusRocket.exe")).ToList(); // the program may be moving from one folder to another
        return Process.GetProcessesByName("FocusRocket").Where(p => !o.Own || o.Everyone || mine.Contains(FileOf(p), StringComparer.OrdinalIgnoreCase)).ToList();
    }

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder path, ref uint size);

    /// <summary>Empty when the process is just ending: .NET itself falls on such ones.</summary>
    public static string FileOf(Process p)
    {
        IntPtr h = OpenProcess(0x1000, false, p.Id);
        if (h == IntPtr.Zero) return "";
        try { uint n = 2048; var path = new StringBuilder((int)n); return QueryFullProcessImageNameW(h, 0, path, ref n) ? path.ToString() : ""; } finally { CloseHandle(h); }
    }

    /// <summary>During a flight there is a second process, the watchdog.</summary>
    public static bool Flying(Options o) => Running(o).Count > 1;
    public static bool Open(Options o) => Running(o).Count > 0;

    public static void CloseProgram(Options o)
    {
        if (Flying(o)) throw new Stop(Texts.T("setup.flying"));
        foreach (var p in Running(o)) { AskToClose(p); if (!p.WaitForExit(8000)) throw new Stop(Texts.T("setup.stillOpen")); }
    }

    delegate bool EachWindow(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow each, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint message, IntPtr w, IntPtr l);

    /// <summary>The same as the cross of the window. Its title tells it from small windows that other programs put into every process.</summary>
    static void AskToClose(Process p) => EnumWindows((h, l) =>
    {
        GetWindowThreadProcessId(h, out uint process); var title = new StringBuilder(64); GetWindowTextW(h, title, 64);
        if (process == p.Id && title.ToString() == "Focus Rocket") PostMessageW(h, 0x10, IntPtr.Zero, IntPtr.Zero);
        return true;
    }, IntPtr.Zero);

    // ---- installing ----

    public static string InstalledVersion(Options o) { using (var k = Registry.CurrentUser.OpenSubKey(o.RegistryPath)) return k?.GetValue("DisplayVersion") as string; }

    /// <summary>The new files are unpacked beside the old ones and take their place in one move, so a failure in the middle leaves the old program whole.</summary>
    public static void Install(Options o, bool desktop, Action<double> tell) => Alone(o, () => PutIn(o, desktop, tell));
    public static void Remove(Options o, bool data, Action<double> tell) => Alone(o, () => TakeOut(o, data, tell));

    /// <summary>A double click too many opens two installers: only one of them works at a time, the other waits.</summary>
    static void Alone(Options o, Action work)
    {
        using (var one = new Mutex(false, @"Local\FocusRocketSetup-" + o.Key))
        {
            try { one.WaitOne(TimeSpan.FromMinutes(3)); } catch (AbandonedMutexException) { } // the other one was ended by force
            try { work(); } finally { try { one.ReleaseMutex(); } catch (ApplicationException) { } }
        }
    }

    static void PutIn(Options o, bool desktop, Action<double> tell)
    {
        if (Place.Trouble(o, o.Folder) is string trouble) throw new Stop(trouble); // the window has asked already, but a folder with other files must never be lost
        CloseProgram(o);
        string before = Options.Installed(o), fresh = o.Folder + Work.New, old = o.Folder + Work.Old;
        try
        {
            if (!Place.HasProgram(o.Folder) && Place.IsOurs(old)) Patiently(() => Carry(old, o.Folder)); // the last update was cut off at its worst moment: the only whole program stands aside
            Clear(fresh); Clear(old);
            Unpack(fresh, tell);
            File.WriteAllText(Path.Combine(fresh, "language.txt"), Language.Now.Code); // the program starts in the language of its installer
            if (Directory.Exists(o.Folder)) Patiently(() => Carry(o.Folder, old));
            try { Patiently(() => Carry(fresh, o.Folder)); } catch { if (Directory.Exists(old)) Patiently(() => Carry(old, o.Folder)); throw; }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Forget(fresh); throw new Stop(Full(e) ? Texts.T("setup.diskFull") : Busy(e, o.Folder)); }
        Forget(old); Forget(fresh);

        bool moves = before != null && !before.Equals(o.Folder, StringComparison.OrdinalIgnoreCase);
        Shortcut.Make(o.MenuLink, o.Exe);
        if (desktop) Shortcut.Make(o.DesktopLink, o.Exe); else if (File.Exists(o.DesktopLink) && Shortcut.Target(o.DesktopLink).StartsWith(before ?? o.Folder, StringComparison.OrdinalIgnoreCase)) File.Delete(o.DesktopLink);
        if (moves) Follow(o, before);
        using (var k = Registry.CurrentUser.CreateSubKey(o.RegistryPath))
        {
            string remover = "\"" + Path.Combine(o.Folder, Remover) + "\"";
            k.SetValue("DisplayName", "Focus Rocket"); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "Focus Rocket"); k.SetValue("DisplayIcon", o.Exe); k.SetValue("InstallLocation", o.Folder);
            k.SetValue("UninstallString", remover); k.SetValue("QuietUninstallString", remover + " --quiet"); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("EstimatedSize", (int)(new DirectoryInfo(o.Folder).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
    }

    /// <summary>The program has moved: the icon the person has put on the taskbar goes with it, and the old folder is no longer needed.</summary>
    static void Follow(Options o, string before)
    {
        if (Directory.Exists(o.Pins))
            foreach (string pin in Directory.GetFiles(o.Pins, "*.lnk"))
                if (Shortcut.Target(pin).Equals(Path.Combine(before, "FocusRocket.exe"), StringComparison.OrdinalIgnoreCase)) Shortcut.Make(pin, o.Exe);
        try { TakeAway(before); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // something holds it: the program works from its new place anyway
    }

    /// <summary>An antivirus looks into new files and holds them for a moment, and a program that has just been closed lets go of its own not at once.</summary>
    static void Patiently(Action move)
    {
        for (int i = 0; ; i++)
            try { move(); return; }
            catch (Exception e) when (i < 10 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(300); }
    }

    /// <summary>
    /// Moves a folder, all or nothing. When somebody stands in it, a console for example, Windows does not let the folder itself go:
    /// then its contents are moved one by one, and they come back if one of them is in use.
    /// </summary>
    static void Carry(string from, string to)
    {
        try { Directory.Move(from, to); return; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        var moved = new List<string>();
        Directory.CreateDirectory(to);
        try { foreach (string x in Directory.GetFileSystemEntries(from)) { string name = Path.GetFileName(x); Directory.Move(x, Path.Combine(to, name)); moved.Add(name); } }
        catch { foreach (string name in moved) Patiently(() => Directory.Move(Path.Combine(to, name), Path.Combine(from, name))); throw; }
    }

    /// <summary>What to tell when something is in use: the name of the program that holds it, if Windows knows it.</summary>
    static string Busy(Exception e, params string[] folders) => Holders.Of(folders) is string who ? Texts.T("setup.heldBy", who) : Texts.T("setup.filesBusy", e.Message);

    static bool Full(Exception e) => (e.HResult & 0xFFFF) == 112 || (e.HResult & 0xFFFF) == 39;
    static void Clear(string folder)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var f in new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories)) if (f.IsReadOnly) f.IsReadOnly = false; // Windows does not delete such files
        Directory.Delete(folder, true);
    }
    /// <summary>What nobody needs any more. If something still holds it, the next installation will clear it.</summary>
    static void Forget(string folder) { try { Clear(folder); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
    /// <summary>All or nothing: half of a program can neither work nor be removed once more. Everything is put aside first and deleted only when all of it could be moved.</summary>
    static void TakeAway(params string[] folders)
    {
        var aside = new List<string>();
        try { foreach (string d in folders.Where(Directory.Exists)) { Patiently(() => { Clear(d + Work.Old); Carry(d, d + Work.Old); }); aside.Add(d); } }
        catch { foreach (string d in aside) Patiently(() => Carry(d + Work.Old, d)); throw; }
        foreach (string d in aside) { Forget(d + Work.Old); Forget(d); } // if somebody stands in the folder, it stays there empty
    }

    static void Unpack(string folder, Action<double> tell)
    {
        using (var packed = Me.GetManifestResourceStream("payload.zip"))
        {
            // A file that was spoiled on the way would make a program that falls for no visible reason
            using (var sha = SHA256.Create()) using (var expected = new StreamReader(Me.GetManifestResourceStream("payload.sha")))
                if (!BitConverter.ToString(sha.ComputeHash(packed)).Replace("-", "").Equals(expected.ReadToEnd().Trim(), StringComparison.OrdinalIgnoreCase)) throw new Stop(Texts.T("setup.spoiled"));
            packed.Position = 0;
            using (var zip = new ZipArchive(packed, ZipArchiveMode.Read))
            {
                string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar; double all = Math.Max(1, zip.Entries.Sum(e => e.Length)), done = 0;
                foreach (var e in zip.Entries)
                {
                    string to = Path.GetFullPath(Path.Combine(root, e.FullName));
                    if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase) || e.FullName.EndsWith("/")) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    e.ExtractToFile(to, true);
                    done += e.Length; tell(done / all);
                }
            }
        }
    }

    // ---- removing ----

    /// <summary>The uninstaller goes on from a copy in the folder for temporary files, and its own file becomes free.</summary>
    public static void Relocate(Options o)
    {
        foreach (var gone in Directory.GetDirectories(o.Temp, "FocusRocketUninstall-*")) Forget(gone);
        string there = Path.Combine(Directory.CreateDirectory(Path.Combine(o.Temp, "FocusRocketUninstall-" + Guid.NewGuid().ToString("N"))).FullName, Remover);
        File.Copy(Me.Location, there);
        var args = o.Args.ToList();
        if (!args.Contains("--folder")) args.AddRange(new[] { "--folder", Path.GetDirectoryName(Me.Location) }); // it removes the folder it lies in, and no other
        if (!o.Own) args.Add("--everyone");
        args.AddRange(new[] { "--parent", Process.GetCurrentProcess().Id.ToString() });
        using (var p = Process.Start(new ProcessStartInfo(there, string.Join(" ", args.Select(a => a.StartsWith("--") ? a : "\"" + a + "\""))) { UseShellExecute = false })) { } // it waits for this process to end
    }

    public static void WaitForParent(Options o) { if (o.Parent > 0) try { using (var p = Process.GetProcessById(o.Parent)) p.WaitForExit(10000); } catch (ArgumentException) { } }

    static void TakeOut(Options o, bool data, Action<double> tell)
    {
        if (Directory.Exists(o.Folder) && Directory.EnumerateFileSystemEntries(o.Folder).Any() && !Place.HasProgram(o.Folder)) throw new Stop(Texts.T("setup.notHere", o.Folder)); // never deletes a folder that is not ours
        CloseProgram(o);
        // The record in the list of programs goes last: until then a removal that was stopped in the middle can be repeated
        var folders = data ? new[] { o.Folder, o.Data } : new[] { o.Folder };
        tell(.2);
        try { TakeAway(folders); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Stop(Busy(e, folders)); }
        tell(.8);
        foreach (string link in new[] { o.MenuLink, o.DesktopLink }) if (File.Exists(link) && Shortcut.Target(link).Equals(o.Exe, StringComparison.OrdinalIgnoreCase)) File.Delete(link);
        Registry.CurrentUser.DeleteSubKey(o.RegistryPath, false);
        tell(1);
    }
}

/// <summary>Asks Windows which programs hold the files of some folders.</summary>
static class Holders
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Holder
    {
        public int Process; public System.Runtime.InteropServices.ComTypes.FILETIME Started;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Service;
        public int Kind; public uint Status, Session; public int Restartable;
    }
    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint session, int flags, StringBuilder key);
    [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmRegisterResources(uint session, uint files, string[] names, uint apps, IntPtr app, uint services, IntPtr service);
    [DllImport("rstrtmgr.dll")] static extern int RmGetList(uint session, out uint needed, ref uint count, [In, Out] Holder[] list, out uint reasons);
    [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint session);

    /// <returns>«Word, Windows Explorer», or null when nobody was found.</returns>
    public static string Of(params string[] folders)
    {
        if (RmStartSession(out uint session, 0, new StringBuilder(64)) != 0) return null;
        try
        {
            var files = folders.Where(Directory.Exists).SelectMany(d => Directory.GetFiles(d, "*", SearchOption.AllDirectories)).ToArray();
            if (RmRegisterResources(session, (uint)files.Length, files, 0, IntPtr.Zero, 0, IntPtr.Zero) != 0) return null;
            uint count = 32; var list = new Holder[count];
            if (RmGetList(session, out _, ref count, list, out _) != 0) return null;
            string all = string.Join(", ", list.Take((int)count).Where(h => h.Process != Process.GetCurrentProcess().Id && !string.IsNullOrWhiteSpace(h.Name)).Select(h => h.Name).Distinct());
            return all == "" ? null : all;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        finally { RmEndSession(session); }
    }
}

/// <summary>Shortcuts through Windows itself: the usual way through scripts spoils names with letters of another alphabet.</summary>
static class Shortcut
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class Link { }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ILink
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr data, uint flags); void GetIDList(out IntPtr id); void SetIDList(IntPtr id);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string path);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out short key); void SetHotkey(short key); void GetShowCmd(out int how); void SetShowCmd(int how);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, out int number); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int number);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved); void Resolve(IntPtr window, uint flags); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }

    public static void Make(string file, string exe)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var link = (ILink)new Link();
        link.SetPath(exe); link.SetWorkingDirectory(Path.GetDirectoryName(exe)); link.SetIconLocation(exe, 0); link.SetDescription(Texts.T("setup.about"));
        ((IPersistFile)link).Save(file, true);
    }

    public static string Target(string file)
    {
        try { var link = (ILink)new Link(); ((IPersistFile)link).Load(file, 0); var path = new StringBuilder(1024); link.GetPath(path, path.Capacity, IntPtr.Zero, 4); return path.ToString(); }
        catch (COMException) { return ""; }
    }
}

/// <summary>Reads one setting of the program with the SQLite that is a part of Windows.</summary>
static class Saved
{
    [DllImport("winsqlite3")] static extern int sqlite3_open_v2(byte[] file, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3")] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int size, out IntPtr query, IntPtr tail);
    [DllImport("winsqlite3")] static extern int sqlite3_step(IntPtr query);
    [DllImport("winsqlite3")] static extern IntPtr sqlite3_column_text(IntPtr query, int column);
    [DllImport("winsqlite3")] static extern int sqlite3_finalize(IntPtr query);
    [DllImport("winsqlite3")] static extern int sqlite3_close(IntPtr db);

    /// <returns>Null when there are no data yet or they cannot be read.</returns>
    public static string Language(string data)
    {
        string file = Path.Combine(data, "focus-rocket.db");
        if (!File.Exists(file)) return null;
        IntPtr db = IntPtr.Zero, query = IntPtr.Zero;
        try
        {
            if (sqlite3_open_v2(Encoding.UTF8.GetBytes(file + "\0"), out db, 2, IntPtr.Zero) != 0 || sqlite3_prepare_v2(db, Encoding.UTF8.GetBytes("SELECT value FROM settings WHERE key = 'language'\0"), -1, out query, IntPtr.Zero) != 0 || sqlite3_step(query) != 100) return null;
            return Marshal.PtrToStringAnsi(sqlite3_column_text(query, 0));
        }
        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { return null; }
        finally { if (query != IntPtr.Zero) sqlite3_finalize(query); if (db != IntPtr.Zero) sqlite3_close(db); }
    }
}

/// <summary>The languages are the files of the program itself, so a new one appears here by itself.</summary>
sealed class Language
{
    public string Code { get; private set; }
    public string Name => All["@name"];
    public ImageSource Flag { get; private set; }
    readonly Dictionary<string, string> All = new Dictionary<string, string>();

    static readonly Dictionary<char, string> Colours = new Dictionary<char, string> { ['w'] = "#fbf6ec", ['r'] = "#d9363e", ['b'] = "#2f62cf", ['n'] = "#21418f", ['c'] = "#63b4e6", ['g'] = "#2f9a5c", ['y'] = "#ffcf4d", ['o'] = "#f08a3c", ['k'] = "#1d1a22" };

    public static readonly List<Language> Known = Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.EndsWith(".json")).Select(n => new Language(n)).OrderBy(l => l.Name, StringComparer.InvariantCulture).ToList();
    public static Language Find(string code) => Known.Find(l => l.Code == code);
    /// <summary>That of Windows, and English when there is no such translation.</summary>
    public static Language OfWindows => Find(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) ?? Find("en");
    public static Language Now = OfWindows;

    Language(string file)
    {
        Code = Path.GetFileNameWithoutExtension(file);
        using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(file), Encoding.UTF8))
            foreach (var p in new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(r.ReadToEnd()))
                if (p.Value is string text) All[p.Key] = text;
                else if (p.Key == "@flag") Flag = Draw(((System.Collections.IEnumerable)p.Value).Cast<string>().ToList());
    }

    static ImageSource Draw(List<string> rows)
    {
        int w = rows[0].Length, h = rows.Count; var d = new byte[w * h * 4];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            if ((x == 0 || x == w - 1) && (y == 0 || y == h - 1)) continue; // round corners
            var c = (Color)ColorConverter.ConvertFromString(Colours[rows[y][x]]); int i = (y * w + x) * 4;
            d[i] = c.B; d[i + 1] = c.G; d[i + 2] = c.R; d[i + 3] = 255;
        }
        var p = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, d, w * 4); p.Freeze(); return p;
    }

    public string this[string key] => All[key];
    public override string ToString() => Name;
}

static class Texts { public static string T(string key, params object[] v) => string.Format(Language.Now[key], v); }

/// <summary>The only window: it asks, shows how far the work is and tells how it has ended.</summary>
sealed class SetupWindow
{
    const string Look = @"
<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Title='Focus Rocket' Width='636' SizeToContent='Height' ResizeMode='CanMinimize' WindowStartupLocation='CenterScreen' Background='#1D1026' Foreground='#FFF3DF' FontSize='16' FontWeight='SemiBold' UseLayoutRounding='True' TextOptions.TextFormattingMode='Display'>
  <Window.Resources>
    <Style x:Key='Main' TargetType='Button'><Setter Property='Foreground' Value='#2A1230'/><Setter Property='FontSize' Value='18'/><Setter Property='FontWeight' Value='ExtraBold'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Grid><Border Background='#A83F3F' CornerRadius='14' Margin='0,5,0,-5'/><Border x:Name='Face' Background='#FF8A66' CornerRadius='14' Padding='26,14'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border></Grid>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='#FF9F80'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Face' Property='Background' Value='#FF9F80'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
    <Style x:Key='Second' TargetType='Button'><Setter Property='Foreground' Value='#FFF3DF'/><Setter Property='FontWeight' Value='ExtraBold'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='Face' Background='#38203F' BorderBrush='#7D4A66' BorderThickness='2' CornerRadius='12' Padding='20,13'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
        <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='#4A2C52'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Face' Property='BorderBrush' Value='#FFD27A'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
    <DataTemplate x:Key='Tongue'><StackPanel Orientation='Horizontal'><Image Source='{Binding Flag}' Width='36' Height='24' RenderOptions.BitmapScalingMode='NearestNeighbor' Margin='0,0,12,0'/><TextBlock Text='{Binding Name}' VerticalAlignment='Center'/></StackPanel></DataTemplate>
    <Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='#FFF3DF'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='Face' Background='Transparent' CornerRadius='8' Padding='12,9'><ContentPresenter/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Face' Property='Background' Value='#4A2C52'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='#FFD27A'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
    <Style TargetType='ComboBox'><Setter Property='Foreground' Value='#FFF3DF'/><Setter Property='Cursor' Value='Hand'/><Setter Property='MaxDropDownHeight' Value='340'/><Setter Property='ItemTemplate' Value='{StaticResource Tongue}'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>
        <ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border x:Name='Face' Background='#38203F' BorderBrush='#7D4A66' BorderThickness='2' CornerRadius='12'><Path Data='M0,0 L6,6 L12,0' Stroke='#F0CFAE' StrokeThickness='2.5' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,2,14,0'/></Border>
          <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='#4A2C52'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template></ToggleButton>
        <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='12,0,36,0' VerticalAlignment='Center' IsHitTestVisible='False'/>
        <Popup IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Placement='Bottom' VerticalOffset='4' Focusable='False'><Border Background='#1D1026' BorderBrush='#7D4A66' BorderThickness='2' CornerRadius='12' Padding='4' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></Popup>
      </Grid></ControlTemplate></Setter.Value></Setter></Style>
    <Style TargetType='CheckBox'><Setter Property='Foreground' Value='#FFF3DF'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent'><Border x:Name='Box' Width='26' Height='26' CornerRadius='8' Background='#38203F' BorderBrush='#7D4A66' BorderThickness='2'><Path x:Name='Mark' Visibility='Collapsed' Data='M1,5h2v2h-2z M3,7h2v2h-2z M5,5h2v2h-2z M7,3h2v2h-2z M9,1h2v2h-2z' Fill='#2A1230' Width='14' Height='14' Stretch='Uniform'/></Border><ContentPresenter VerticalAlignment='Center' Margin='10,0,0,0'/></StackPanel>
        <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Mark' Property='Visibility' Value='Visible'/><Setter TargetName='Box' Property='Background' Value='#FFD27A'/><Setter TargetName='Box' Property='BorderBrush' Value='#FFD27A'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#FFF3DF'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  </Window.Resources>
  <StackPanel><Grid x:Name='Top' Height='200' ClipToBounds='True'><Image x:Name='Banner' Width='620' Height='200' VerticalAlignment='Top' RenderOptions.BitmapScalingMode='NearestNeighbor'/>
      <ComboBox x:Name='Languages' Width='200' Height='46' HorizontalAlignment='Right' VerticalAlignment='Top' Margin='0,14,14,0' AutomationProperties.AutomationId='Languages' AutomationProperties.Name='Language'/></Grid>
    <StackPanel Margin='32,20,32,32'>
      <TextBlock x:Name='Head' FontSize='34' TextWrapping='Wrap' AutomationProperties.AutomationId='Head'/>
      <TextBlock x:Name='Text' Foreground='#F0CFAE' TextWrapping='Wrap' Margin='0,8,0,0' LineHeight='23' AutomationProperties.AutomationId='Text'/>
      <StackPanel x:Name='Where'><DockPanel Margin='0,16,0,0'><Button x:Name='Pick' DockPanel.Dock='Right' Style='{StaticResource Second}' Margin='10,0,0,0' AutomationProperties.AutomationId='Pick'/>
          <Border Background='#2A1735' CornerRadius='12' Padding='14,5'><StackPanel VerticalAlignment='Center'><TextBlock x:Name='FolderTitle' FontSize='13' Foreground='#F0CFAE'/><TextBlock x:Name='Folder' TextTrimming='CharacterEllipsis' AutomationProperties.AutomationId='Folder'/></StackPanel></Border></DockPanel>
        <TextBlock x:Name='FolderNote' TextWrapping='Wrap' FontSize='15' Margin='2,8,0,0' AutomationProperties.AutomationId='FolderNote'/></StackPanel>
      <CheckBox x:Name='Tick' Margin='0,18,0,0' HorizontalAlignment='Left' AutomationProperties.AutomationId='Tick'/><TextBlock x:Name='TickNote' Foreground='#F0CFAE' FontSize='15' TextWrapping='Wrap' Margin='36,4,0,0'/>
      <Border x:Name='Bar' Height='10' CornerRadius='5' Background='#38203F' Margin='0,26,0,20'><Border x:Name='Done' HorizontalAlignment='Left' Width='0' CornerRadius='5' Background='#FFD27A'/></Border>
      <StackPanel x:Name='Buttons' Orientation='Horizontal' Margin='0,24,0,0'><Button x:Name='Yes' Style='{StaticResource Main}' AutomationProperties.AutomationId='Yes'/><Button x:Name='No' Style='{StaticResource Second}' Margin='14,0,0,0' AutomationProperties.AutomationId='No'/></StackPanel>
    </StackPanel></StackPanel>
</Window>";

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);

    readonly Options _o;
    readonly bool _install;
    readonly Window _w;
    readonly string _before, _beforeIn;
    /// <summary>The extension has been in Chrome since an earlier installation: it does not have to be added again.</summary>
    readonly bool _known;
    string _trouble;
    Action _yes, _no;

    T Part<T>(string name) where T : class => (T)_w.FindName(name);

    public SetupWindow(Options o, bool install)
    {
        _o = o; _install = install; _before = Work.InstalledVersion(o); _beforeIn = Options.Installed(o); _known = Directory.Exists(Path.Combine(o.Data, "extension"));
        _w = (Window)XamlReader.Parse(Look);
        _w.FontFamily = Font("Nunito"); Part<TextBlock>("Head").FontFamily = Font("Pixelify Sans");
        Part<Image>("Banner").Source = BitmapFrame.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("banner.png"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        _w.Icon = BitmapFrame.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("rocket.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        // On a low screen the picture gives way, so that the buttons can always be seen
        double high = Math.Max(80, Math.Min(200, (o.Screen ?? SystemParameters.WorkArea.Height) - 450));
        Part<Grid>("Top").Height = high; Part<Image>("Banner").Margin = new Thickness(0, (high - 200) * .4, 0, 0); // the rocket stays in the middle
        _w.SourceInitialized += (s, e) => { var h = new WindowInteropHelper(_w).Handle; int on = 1, colour = 0x00190A13; DwmSetWindowAttribute(h, 20, ref on, 4); DwmSetWindowAttribute(h, 35, ref colour, 4); };
        Part<Button>("Yes").Click += (s, e) => _yes(); Part<Button>("No").Click += (s, e) => _no();
        Part<Button>("Pick").Click += (s, e) => Pick();
        var languages = Part<ComboBox>("Languages"); languages.ItemsSource = Language.Known; languages.SelectedItem = Language.Now;
        languages.SelectionChanged += (s, e) => { Language.Now = (Language)languages.SelectedItem; _trouble = null; bool tick = Part<CheckBox>("Tick").IsChecked == true; First(); Part<CheckBox>("Tick").IsChecked = tick; };
        _w.Closing += (s, e) => e.Cancel = _busy; // half of a program is worse than none
        First();
    }

    bool _busy;
    public void Run() => new Application().Run(_w);

    /// <summary>The fonts lie inside this file, and WPF can read them only from a folder.</summary>
    static FontFamily Font(string name)
    {
        string folder = Path.Combine(Path.GetTempPath(), "FocusRocketFonts-" + Work.Version);
        try
        {
            Directory.CreateDirectory(folder);
            foreach (string f in Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.EndsWith(".ttf")))
            {
                string to = Path.Combine(folder, f); var font = new MemoryStream();
                using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream(f)) from.CopyTo(font);
                if (!File.Exists(to) || !File.ReadAllBytes(to).SequenceEqual(font.ToArray())) File.WriteAllBytes(to, font.ToArray());
            }
            return new FontFamily(new Uri(folder + Path.DirectorySeparatorChar), "./#" + name);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new FontFamily("Segoe UI"); }
    }

    void Show(string head, string text, string yes, Action onYes, string no, Action onNo, string tick = null, string tickNote = null)
    {
        Part<ComboBox>("Languages").Visibility = tick == null ? Visibility.Collapsed : Visibility.Visible; // only on the first page
        Part<StackPanel>("Where").Visibility = tick == null || !_install ? Visibility.Collapsed : Visibility.Visible;
        Part<TextBlock>("Head").Text = head; Part<TextBlock>("Text").Text = text;
        Part<Button>("Yes").Content = yes; _yes = onYes; Part<Button>("No").Content = no; _no = onNo;
        Part<Button>("Yes").Visibility = yes == null ? Visibility.Collapsed : Visibility.Visible; Part<Button>("No").Visibility = no == null ? Visibility.Collapsed : Visibility.Visible;
        Part<StackPanel>("Buttons").Visibility = yes == null && no == null ? Visibility.Collapsed : Visibility.Visible;
        Part<Border>("Bar").Visibility = _busy ? Visibility.Visible : Visibility.Collapsed;
        Part<CheckBox>("Tick").Visibility = tick == null ? Visibility.Collapsed : Visibility.Visible; Part<TextBlock>("TickNote").Visibility = tickNote == null ? Visibility.Collapsed : Visibility.Visible;
        if (tick != null) Part<CheckBox>("Tick").Content = tick;
        if (tickNote != null) Part<TextBlock>("TickNote").Text = tickNote;
        if (yes != null) _w.Dispatcher.BeginInvoke(new Action(() => Part<Button>("Yes").Focus()), System.Windows.Threading.DispatcherPriority.Input);
    }

    void First()
    {
        if (!_install) { Show(Texts.T("setup.remove"), Texts.T("setup.removeText"), Texts.T("setup.doRemove"), Next, Texts.T("common.cancel"), _w.Close, Texts.T("setup.withData"), Texts.T("setup.keepsData")); return; }
        Part<CheckBox>("Tick").IsChecked = _before == null || File.Exists(_o.DesktopLink);
        ShowFolder();
        if (_before == null) Show(Texts.T("setup.ready"), Texts.T("setup.readyText", Work.Version) + (File.Exists(Path.Combine(_o.Data, "focus-rocket.db")) ? "\n" + Texts.T("setup.dataFound") : ""), Texts.T("setup.install"), Next, Texts.T("common.cancel"), _w.Close, Texts.T("setup.desktop"));
        else if (_before == Work.Version) Show(Texts.T("setup.same"), Texts.T("setup.sameText", _before), Texts.T("setup.doAgain"), Next, Texts.T("common.cancel"), _w.Close, Texts.T("setup.desktop"));
        else Show(Texts.T("setup.update", Work.Version), Texts.T("setup.updateText", _before), Texts.T("setup.doUpdate"), Next, Texts.T("common.cancel"), _w.Close, Texts.T("setup.desktop"));
    }

    /// <summary>Where the program will be, and what is wrong with the folder that was chosen last.</summary>
    void ShowFolder()
    {
        bool moves = _beforeIn != null && !_beforeIn.Equals(_o.Folder, StringComparison.OrdinalIgnoreCase); var note = Part<TextBlock>("FolderNote");
        Part<TextBlock>("FolderTitle").Text = Texts.T("setup.folder"); Part<TextBlock>("Folder").Text = _o.Folder; Part<TextBlock>("Folder").ToolTip = _o.Folder; Part<Button>("Pick").Content = Texts.T("setup.pick");
        note.Text = _trouble ?? (moves ? Texts.T("setup.folderMoves") : ""); note.Visibility = note.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        note.Foreground = (Brush)new BrushConverter().ConvertFromString(_trouble == null ? "#F0CFAE" : "#FF8A66");
    }

    void Pick()
    {
        string chosen = _o.Picked ?? FolderWindow.Ask(new WindowInteropHelper(_w).Handle, Texts.T("setup.pickTitle"), Path.GetDirectoryName(_o.Folder));
        if (chosen == null) return;
        string folder = Place.Inside(_o, chosen);
        _trouble = Place.Trouble(_o, folder);
        if (_trouble == null) _o.Folder = folder; // otherwise the good one stays
        ShowFolder();
    }

    void Next()
    {
        if (Work.Flying(_o)) Show(Texts.T("setup.flyingTitle"), Texts.T("setup.flying"), Texts.T("setup.again"), Next, Texts.T("common.close"), _w.Close);
        else if (Work.Open(_o)) Show(Texts.T("setup.open"), Texts.T(_install ? "setup.openText" : "setup.openRemove"), Texts.T("setup.closeAndGo"), Go, Texts.T("common.cancel"), _w.Close);
        else Go();
    }

    async void Go()
    {
        bool tick = Part<CheckBox>("Tick").IsChecked == true;
        _busy = true;
        Show(Texts.T(_install ? "setup.working" : "setup.removing"), "", null, null, null, null);
        var bar = Part<Border>("Done"); bar.Width = 0;
        void Tell(double share) => _w.Dispatcher.BeginInvoke(new Action(() => bar.Width = Math.Max(0, Part<Border>("Bar").ActualWidth * share)));
        string wrong = null;
        try { await Task.Run(() => { if (_install) Work.Install(_o, tick, Tell); else Work.Remove(_o, tick, Tell); }); }
        catch (Stop e) { wrong = e.Message; }
        catch (Exception e) { wrong = e.Message; }
        _busy = false;
        if (wrong != null) Show(Texts.T("setup.failed"), wrong, Texts.T("setup.again"), Next, Texts.T("common.close"), _w.Close);
        else if (!_install) Show(Texts.T("setup.removed"), Texts.T("setup.removedText"), Texts.T("common.close"), _w.Close, null, null);
        else Show(Texts.T("setup.done"), _before == null && !_known ? Texts.T("setup.doneText") : Texts.T("setup.doneUpdate", Work.Version), Texts.T("setup.launch"), () => { Process.Start(new ProcessStartInfo(_o.Exe, _o.Own ? "--data \"" + _o.Data + "\"" : "") { WorkingDirectory = _o.Folder, UseShellExecute = false })?.Dispose(); _w.Close(); }, Texts.T("common.close"), _w.Close);
    }
}

/// <summary>
/// Everything that is started from some programs, the Claude app for one, gets its own copies of the system folders. Installed from there,
/// Focus Rocket would exist only for that program. So the installer asks Explorer to open it once more, and Explorer sees the real folders.
/// </summary>
static class Outside
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetFinalPathNameByHandleW(IntPtr file, StringBuilder path, uint size, uint flags);

    /// <summary>Writes a small file and asks Windows where it really lies.</summary>
    public static bool Needed()
    {
        string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FocusRocketSetup-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var f = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
                var real = new StringBuilder(1024);
                return GetFinalPathNameByHandleW(f.SafeFileHandle.DangerousGetHandle(), real, 1024, 0) > 0 && real.ToString().IndexOf(@"\AppData\Local\Packages\", StringComparison.OrdinalIgnoreCase) >= 0;
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
    }

    /// <returns>True when Explorer opens the installer again and this one has nothing more to do.</returns>
    public static bool Go()
    {
        if (!Needed()) return false;
        string mark = Path.Combine(Path.GetTempPath(), "FocusRocketSetup.again"); // if it has not helped, one try is enough
        if (File.Exists(mark) && DateTime.UtcNow - File.GetLastWriteTimeUtc(mark) < TimeSpan.FromSeconds(20)) return false;
        File.WriteAllText(mark, "");
        using (Process.Start("explorer.exe", "\"" + Assembly.GetExecutingAssembly().Location + "\"")) { }
        return true;
    }
}

static class Program
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how);

    /// <summary>The same file was opened twice, by an impatient double click for example: the first window comes to the front, and there is no second one.</summary>
    static bool ShowFirst()
    {
        var me = Process.GetCurrentProcess(); string file = Assembly.GetExecutingAssembly().Location;
        foreach (var p in Process.GetProcessesByName(me.ProcessName))
        {
            try
            {
                if (p.Id == me.Id || p.SessionId != me.SessionId || !Work.FileOf(p).Equals(file, StringComparison.OrdinalIgnoreCase) || p.StartTime > me.StartTime || p.StartTime == me.StartTime && p.Id > me.Id) continue;
                for (int i = 0; i < 30 && !p.HasExited && p.MainWindowHandle == IntPtr.Zero; i++) { Thread.Sleep(200); p.Refresh(); } // it may be only just opening
                if (p.HasExited || p.MainWindowHandle == IntPtr.Zero) continue;
                ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle);
                return true;
            }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { } // it has just ended
        }
        return false;
    }

    /// <returns>0 when it is done, 1 when it is not.</returns>
    [STAThread] static int Main(string[] args)
    {
        var o = Options.Read(args);
        // Started by a double click in the folder of the program, this one stands in that folder, and nobody can remove a folder somebody stands in
        Directory.SetCurrentDirectory(Path.GetTempPath());
        if (args.Contains("--where")) return Outside.Needed() ? 3 : 0; // for a check
        if (!o.Quiet && !o.Own && Outside.Go()) return 0;
        if (!Work.Installs && o.Parent == 0) { Work.Relocate(o); return 0; }
        if (!o.Quiet && !o.Own && ShowFirst()) return 0;
        Work.WaitForParent(o);
        // The installer speaks the language of Windows. The uninstaller is a part of the program, so it speaks as the program does
        if (!Work.Installs && !args.Contains("--language")) Language.Now = Language.Find(Saved.Language(o.Data) ?? "") ?? Language.Now;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; // a still picture does not need the graphics card and its driver
        if (!o.Quiet) { new SetupWindow(o, Work.Installs).Run(); return 0; }
        try { if (Work.Installs) Work.Install(o, !o.NoDesktop, _ => { }); else Work.Remove(o, o.WithData, _ => { }); return 0; }
        catch (Exception e) { File.WriteAllText(o.Log, e.ToString()); return 1; }
    }
}
