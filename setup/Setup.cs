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

    public string Folder = Local(@"Programs\Focus Rocket"), Data = Local("FocusRocket"), Key = "FocusRocket";
    /// <summary>Where the quiet installer writes what has gone wrong.</summary>
    public string Log = Path.Combine(Path.GetTempPath(), "FocusRocketSetup.log"), Temp = Path.GetTempPath();
    public string Menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs), Desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public bool Quiet, NoDesktop, WithData, Own, Everyone;
    /// <summary>The uninstaller that has made this copy of itself: a program cannot delete its own file.</summary>
    public int Parent;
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
                case "--data": o.Data = Path.GetFullPath(Next()); break;
                case "--menu": o.Menu = Path.GetFullPath(Next()); break;
                case "--desktop": o.Desktop = Path.GetFullPath(Next()); break;
                case "--key": o.Key = Next(); break;
                case "--log": o.Log = Path.GetFullPath(Next()); break;
                case "--temp": o.Temp = Path.GetFullPath(Next()); break;
                case "--parent": int.TryParse(Next(), out o.Parent); break;
            }
        }
        return o;
    }

    public string Exe => Path.Combine(Folder, "FocusRocket.exe");
    public string MenuLink => Path.Combine(Menu, "Focus Rocket.lnk");
    public string DesktopLink => Path.Combine(Desktop, "Focus Rocket.lnk");
    public string RegistryPath => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Key;
}

/// <summary>What is done with files, shortcuts and the registry. It knows nothing about windows.</summary>
static class Work
{
    const string Remover = "Uninstall.exe";
    static readonly Assembly Me = Assembly.GetExecutingAssembly();
    public static readonly string Version = FileVersionInfo.GetVersionInfo(Me.Location).FileVersion;
    public static bool Installs => Me.GetManifestResourceInfo("payload.zip") != null;

    // ---- the running program ----

    /// <summary>All copies of the program, wherever they lie, because they share the data. Only the checks look at one folder.</summary>
    static List<Process> Running(Options o) => Process.GetProcessesByName("FocusRocket").Where(p => !o.Own || o.Everyone || FileOf(p).Equals(o.Exe, StringComparison.OrdinalIgnoreCase)).ToList();

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int process);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder path, ref uint size);

    /// <summary>Empty when the process is just ending: .NET itself falls on such ones.</summary>
    static string FileOf(Process p)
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
        if (Flying(o)) throw new Stop(Texts.T("flying"));
        foreach (var p in Running(o)) { AskToClose(p); if (!p.WaitForExit(8000)) throw new Stop(Texts.T("stillOpen")); }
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
    public static void Install(Options o, bool desktop, Action<double> tell)
    {
        CloseProgram(o);
        string fresh = o.Folder + ".new", old = o.Folder + ".old";
        try
        {
            Clear(fresh); Clear(old);
            Unpack(fresh, tell);
            if (Directory.Exists(o.Folder)) Patiently(() => Directory.Move(o.Folder, old));
            try { Patiently(() => Directory.Move(fresh, o.Folder)); } catch { if (Directory.Exists(old) && !Directory.Exists(o.Folder)) Patiently(() => Directory.Move(old, o.Folder)); throw; }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Forget(fresh); throw new Stop(Texts.T(Full(e) ? "diskFull" : "filesBusy", e.Message)); }
        Forget(old);

        Shortcut.Make(o.MenuLink, o.Exe);
        if (desktop) Shortcut.Make(o.DesktopLink, o.Exe);
        using (var k = Registry.CurrentUser.CreateSubKey(o.RegistryPath))
        {
            string remover = "\"" + Path.Combine(o.Folder, Remover) + "\"";
            k.SetValue("DisplayName", "Focus Rocket"); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "Focus Rocket"); k.SetValue("DisplayIcon", o.Exe); k.SetValue("InstallLocation", o.Folder);
            k.SetValue("UninstallString", remover); k.SetValue("QuietUninstallString", remover + " --quiet"); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("EstimatedSize", (int)(new DirectoryInfo(o.Folder).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
        }
    }

    /// <summary>An antivirus looks into new files and holds them for a moment, and a program that has just been closed lets go of its own not at once.</summary>
    static void Patiently(Action move)
    {
        for (int i = 0; ; i++)
            try { move(); return; }
            catch (Exception e) when (i < 10 && (e is IOException || e is UnauthorizedAccessException)) { Thread.Sleep(300); }
    }

    static bool Full(Exception e) => (e.HResult & 0xFFFF) == 112 || (e.HResult & 0xFFFF) == 39;
    static void Clear(string folder) { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    /// <summary>What nobody needs any more. If something still holds it, the next installation will clear it.</summary>
    static void Forget(string folder) { try { Clear(folder); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
    /// <summary>All or nothing: a folder with a file that is in use cannot even be renamed, so half of it never disappears.</summary>
    static void TakeAway(string folder)
    {
        if (!Directory.Exists(folder)) return;
        string aside = folder + ".old";
        Patiently(() => { Clear(aside); Directory.Move(folder, aside); });
        Forget(aside);
    }

    static void Unpack(string folder, Action<double> tell)
    {
        using (var packed = Me.GetManifestResourceStream("payload.zip"))
        {
            // A file that was spoiled on the way would make a program that falls for no visible reason
            using (var sha = SHA256.Create()) using (var expected = new StreamReader(Me.GetManifestResourceStream("payload.sha")))
                if (!BitConverter.ToString(sha.ComputeHash(packed)).Replace("-", "").Equals(expected.ReadToEnd().Trim(), StringComparison.OrdinalIgnoreCase)) throw new Stop(Texts.T("spoiled"));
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
        if (!o.Own) args.AddRange(new[] { "--folder", Path.GetDirectoryName(Me.Location), "--everyone" });
        args.AddRange(new[] { "--parent", Process.GetCurrentProcess().Id.ToString() });
        using (var p = Process.Start(new ProcessStartInfo(there, string.Join(" ", args.Select(a => a.StartsWith("--") ? a : "\"" + a + "\""))) { UseShellExecute = false })) { } // it waits for this process to end
    }

    public static void WaitForParent(Options o) { if (o.Parent > 0) try { using (var p = Process.GetProcessById(o.Parent)) p.WaitForExit(10000); } catch (ArgumentException) { } }

    public static void Remove(Options o, bool data, Action<double> tell)
    {
        if (!File.Exists(o.Exe) && Directory.Exists(o.Folder)) throw new Stop(Texts.T("notHere", o.Folder)); // never deletes a folder that is not ours
        CloseProgram(o);
        // The record in the list of programs goes last: until then a removal that was stopped in the middle can be repeated
        try { if (data) TakeAway(o.Data); tell(.2); TakeAway(o.Folder); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new Stop(Texts.T("filesBusy", e.Message)); }
        tell(.8);
        foreach (string link in new[] { o.MenuLink, o.DesktopLink }) if (File.Exists(link) && Shortcut.Target(link).Equals(o.Exe, StringComparison.OrdinalIgnoreCase)) File.Delete(link);
        Registry.CurrentUser.DeleteSubKey(o.RegistryPath, false);
        tell(1);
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
        link.SetPath(exe); link.SetWorkingDirectory(Path.GetDirectoryName(exe)); link.SetIconLocation(exe, 0); link.SetDescription(Texts.T("about"));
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

static class Texts
{
    /// <summary>The language the program already speaks, otherwise that of Windows. The person can change it in the window.</summary>
    public static bool Russian = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru";
    public static void Follow(string data) { if (Saved.Language(data) is string known) Russian = known == "ru"; }
    static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
    {
        ["about"] = new[] { "Держит на экране только то, что нужно для учёбы", "Keeps only what you need for studying on the screen" },
        ["ready"] = new[] { "Установить Focus Rocket", "Install Focus Rocket" },
        ["readyText"] = new[] { "Версия {1}, займёт 160 МБ. Права администратора и интернет не нужны.\nПапка: {0}", "Version {1}, 160 MB. No administrator rights or internet needed.\nFolder: {0}" },
        ["update"] = new[] { "Обновить до {0}", "Update to {0}" },
        ["updateText"] = new[] { "Сейчас стоит версия {0}. Списки, полёты и очки останутся на месте.", "Version {0} is installed now. Your lists, flights and points stay." },
        ["desktop"] = new[] { "Значок на рабочем столе", "Desktop shortcut" },
        ["install"] = new[] { "Установить", "Install" }, ["doUpdate"] = new[] { "Обновить", "Update" }, ["cancel"] = new[] { "Отмена", "Cancel" }, ["close"] = new[] { "Закрыть", "Close" }, ["again"] = new[] { "Попробовать ещё раз", "Try again" },
        ["open"] = new[] { "Focus Rocket сейчас открыта", "Focus Rocket is open now" },
        ["openText"] = new[] { "Она закроется, а после установки её можно будет открыть снова.", "It will close, and you can open it again after the installation." },
        ["openRemove"] = new[] { "Она закроется и будет удалена.", "It will close and be removed." },
        ["closeAndGo"] = new[] { "Закрыть и продолжить", "Close it and go on" },
        ["flyingTitle"] = new[] { "Идёт полёт", "A flight is on" },
        ["flying"] = new[] { "Сейчас идёт полёт. Закончи его и нажми «Попробовать ещё раз»: иначе он сорвётся.", "A flight is on. Finish it and press “Try again”, otherwise it would be lost." },
        ["stillOpen"] = new[] { "Focus Rocket не закрывается. Закрой её вручную и попробуй ещё раз.", "Focus Rocket does not close. Close it yourself and try again." },
        ["working"] = new[] { "Устанавливаю…", "Installing…" }, ["removing"] = new[] { "Удаляю…", "Removing…" },
        ["done"] = new[] { "Готово к полёту", "Ready for liftoff" },
        ["doneText"] = new[] { "Focus Rocket теперь есть в меню «Пуск». Чтобы она видела вкладки Chrome, нужно расширение: программа сама расскажет, как его поставить.", "Focus Rocket is in the Start menu now. To see Chrome tabs it needs an extension: the program will tell you how to add it." },
        ["doneUpdate"] = new[] { "Версия {0} на месте. Расширение для Chrome обновится само.", "Version {0} is in place. The Chrome extension updates itself." },
        ["launch"] = new[] { "Открыть Focus Rocket", "Open Focus Rocket" },
        ["failed"] = new[] { "Не получилось", "It did not work" },
        ["filesBusy"] = new[] { "Файлы программы заняты или их нельзя менять. Закрой Focus Rocket и попробуй ещё раз.\n{0}", "The files of the program are in use or can't be changed. Close Focus Rocket and try again.\n{0}" },
        ["diskFull"] = new[] { "На диске не хватает места, нужно около 350 МБ.", "The disk is full, about 350 MB are needed." },
        ["spoiled"] = new[] { "Файл установщика повреждён. Скачай его ещё раз.", "The installer file is damaged. Download it again." },
        ["remove"] = new[] { "Удалить Focus Rocket?", "Remove Focus Rocket?" },
        ["removeText"] = new[] { "Программа и её значки исчезнут с этого компьютера.", "The program and its shortcuts will be gone from this computer." },
        ["withData"] = new[] { "Удалить и мои списки, полёты и очки", "Remove my lists, flights and points too" },
        ["keepsData"] = new[] { "Без галочки они останутся, и после новой установки всё будет на месте.", "Without the tick they stay, and after a new installation everything is back." },
        ["doRemove"] = new[] { "Удалить", "Remove" },
        ["removed"] = new[] { "Focus Rocket удалена", "Focus Rocket is removed" },
        ["removedText"] = new[] { "Расширение остаётся в Chrome. Чтобы убрать и его, открой chrome://extensions, найди Focus Rocket и нажми Remove.", "The extension stays in Chrome. To remove it too, open chrome://extensions, find Focus Rocket and press Remove." },
        ["notHere"] = new[] { "В папке {0} нет Focus Rocket, поэтому ничего не удалено.", "There is no Focus Rocket in the folder {0}, so nothing was removed." },
    };
    public static string T(string key, params object[] v) => string.Format(All[key][Russian ? 0 : 1], v);
}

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
    <Style x:Key='Quiet' TargetType='Button'><Setter Property='Foreground' Value='#F0CFAE'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='Face' Background='Transparent' CornerRadius='10' Padding='12,7'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='#38203F'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
    <Style TargetType='CheckBox'><Setter Property='Foreground' Value='#FFF3DF'/><Setter Property='Cursor' Value='Hand'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><StackPanel Orientation='Horizontal' Background='Transparent'><Border x:Name='Box' Width='26' Height='26' CornerRadius='8' Background='#38203F' BorderBrush='#7D4A66' BorderThickness='2'><Path x:Name='Mark' Visibility='Collapsed' Data='M1,5h2v2h-2z M3,7h2v2h-2z M5,5h2v2h-2z M7,3h2v2h-2z M9,1h2v2h-2z' Fill='#2A1230' Width='14' Height='14' Stretch='Uniform'/></Border><ContentPresenter VerticalAlignment='Center' Margin='10,0,0,0'/></StackPanel>
        <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='Mark' Property='Visibility' Value='Visible'/><Setter TargetName='Box' Property='Background' Value='#FFD27A'/><Setter TargetName='Box' Property='BorderBrush' Value='#FFD27A'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Box' Property='BorderBrush' Value='#FFF3DF'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  </Window.Resources>
  <StackPanel><Image x:Name='Banner' Width='620' Height='200' RenderOptions.BitmapScalingMode='NearestNeighbor'/>
    <StackPanel Margin='32,20,32,32'>
      <DockPanel><Button x:Name='Tongue' DockPanel.Dock='Right' VerticalAlignment='Top' Margin='12,2,0,0' Style='{StaticResource Quiet}' AutomationProperties.AutomationId='Tongue'/><TextBlock x:Name='Head' FontSize='34' TextWrapping='Wrap' AutomationProperties.AutomationId='Head'/></DockPanel>
      <TextBlock x:Name='Text' Foreground='#F0CFAE' TextWrapping='Wrap' Margin='0,8,0,0' LineHeight='23' AutomationProperties.AutomationId='Text'/>
      <CheckBox x:Name='Tick' Margin='0,18,0,0' HorizontalAlignment='Left' AutomationProperties.AutomationId='Tick'/><TextBlock x:Name='TickNote' Foreground='#F0CFAE' FontSize='15' TextWrapping='Wrap' Margin='36,4,0,0'/>
      <Border x:Name='Bar' Height='10' CornerRadius='5' Background='#38203F' Margin='0,26,0,20'><Border x:Name='Done' HorizontalAlignment='Left' Width='0' CornerRadius='5' Background='#FFD27A'/></Border>
      <StackPanel x:Name='Buttons' Orientation='Horizontal' Margin='0,24,0,0'><Button x:Name='Yes' Style='{StaticResource Main}' AutomationProperties.AutomationId='Yes'/><Button x:Name='No' Style='{StaticResource Second}' Margin='14,0,0,0' AutomationProperties.AutomationId='No'/></StackPanel>
    </StackPanel></StackPanel>
</Window>";

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);

    readonly Options _o;
    readonly bool _install;
    readonly Window _w;
    readonly string _before;
    Action _yes, _no;

    T Part<T>(string name) where T : class => (T)_w.FindName(name);

    public SetupWindow(Options o, bool install)
    {
        _o = o; _install = install; _before = Work.InstalledVersion(o);
        _w = (Window)XamlReader.Parse(Look);
        _w.FontFamily = Font("Nunito"); Part<TextBlock>("Head").FontFamily = Font("Pixelify Sans");
        Part<Image>("Banner").Source = BitmapFrame.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("banner.png"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        _w.Icon = BitmapFrame.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("rocket.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        _w.SourceInitialized += (s, e) => { var h = new WindowInteropHelper(_w).Handle; int on = 1, colour = 0x00190A13; DwmSetWindowAttribute(h, 20, ref on, 4); DwmSetWindowAttribute(h, 35, ref colour, 4); };
        Part<Button>("Yes").Click += (s, e) => _yes(); Part<Button>("No").Click += (s, e) => _no();
        Part<Button>("Tongue").Click += (s, e) => { Texts.Russian = !Texts.Russian; bool tick = Part<CheckBox>("Tick").IsChecked == true; First(); Part<CheckBox>("Tick").IsChecked = tick; };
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
                string to = Path.Combine(folder, f);
                if (File.Exists(to)) continue;
                using (var from = Assembly.GetExecutingAssembly().GetManifestResourceStream(f)) using (var file = File.Create(to)) from.CopyTo(file);
            }
            return new FontFamily(new Uri(folder + Path.DirectorySeparatorChar), "./#" + name);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return new FontFamily("Segoe UI"); }
    }

    void Show(string head, string text, string yes, Action onYes, string no, Action onNo, string tick = null, string tickNote = null)
    {
        var tongue = Part<Button>("Tongue"); tongue.Content = Texts.Russian ? "English" : "Русский"; tongue.Visibility = tick == null ? Visibility.Collapsed : Visibility.Visible; // only on the first page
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
        if (!_install) { Show(Texts.T("remove"), Texts.T("removeText"), Texts.T("doRemove"), Next, Texts.T("cancel"), _w.Close, Texts.T("withData"), Texts.T("keepsData")); return; }
        Part<CheckBox>("Tick").IsChecked = _before == null || File.Exists(_o.DesktopLink);
        if (_before == null) Show(Texts.T("ready"), Texts.T("readyText", _o.Folder, Work.Version), Texts.T("install"), Next, Texts.T("cancel"), _w.Close, Texts.T("desktop"));
        else Show(Texts.T("update", Work.Version), Texts.T("updateText", _before), Texts.T("doUpdate"), Next, Texts.T("cancel"), _w.Close, Texts.T("desktop"));
    }

    void Next()
    {
        if (Work.Flying(_o)) Show(Texts.T("flyingTitle"), Texts.T("flying"), Texts.T("again"), Next, Texts.T("close"), _w.Close);
        else if (Work.Open(_o)) Show(Texts.T("open"), Texts.T(_install ? "openText" : "openRemove"), Texts.T("closeAndGo"), Go, Texts.T("cancel"), _w.Close);
        else Go();
    }

    async void Go()
    {
        bool tick = Part<CheckBox>("Tick").IsChecked == true;
        _busy = true;
        Show(Texts.T(_install ? "working" : "removing"), "", null, null, null, null);
        var bar = Part<Border>("Done"); bar.Width = 0;
        void Tell(double share) => _w.Dispatcher.BeginInvoke(new Action(() => bar.Width = Math.Max(0, Part<Border>("Bar").ActualWidth * share)));
        string wrong = null;
        try { await Task.Run(() => { if (_install) Work.Install(_o, tick, Tell); else Work.Remove(_o, tick, Tell); }); }
        catch (Stop e) { wrong = e.Message; }
        catch (Exception e) { wrong = e.Message; }
        _busy = false;
        if (wrong != null) Show(Texts.T("failed"), wrong, Texts.T("again"), Next, Texts.T("close"), _w.Close);
        else if (!_install) Show(Texts.T("removed"), Texts.T("removedText"), Texts.T("close"), _w.Close, null, null);
        else Show(Texts.T("done"), _before == null ? Texts.T("doneText") : Texts.T("doneUpdate", Work.Version), Texts.T("launch"), () => { Process.Start(new ProcessStartInfo(_o.Exe, _o.Own ? "--data \"" + _o.Data + "\"" : "") { WorkingDirectory = _o.Folder, UseShellExecute = false })?.Dispose(); _w.Close(); }, Texts.T("close"), _w.Close);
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
    /// <returns>0 when it is done, 1 when it is not.</returns>
    [STAThread] static int Main(string[] args)
    {
        var o = Options.Read(args);
        if (args.Contains("--where")) return Outside.Needed() ? 3 : 0; // for a check
        if (!o.Quiet && !o.Own && Outside.Go()) return 0;
        if (!Work.Installs && o.Parent == 0) { Work.Relocate(o); return 0; }
        Work.WaitForParent(o);
        Texts.Follow(o.Data);
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; // a still picture does not need the graphics card and its driver
        if (!o.Quiet) { new SetupWindow(o, Work.Installs).Run(); return 0; }
        try { if (Work.Installs) Work.Install(o, !o.NoDesktop, _ => { }); else Work.Remove(o, o.WithData, _ => { }); return 0; }
        catch (Exception e) { File.WriteAllText(o.Log, e.ToString()); return 1; }
    }
}
