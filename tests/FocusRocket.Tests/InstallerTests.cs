using System.Diagnostics;
using System.IO;
using System.Windows.Automation;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;
using Microsoft.Win32;

namespace FocusRocket.Tests;

/// <summary>
/// The real installer in folders of its own: it never comes near the program and the data of the person. setup.sh has to have built it.
/// The folder has spaces and Russian letters, as the name of a person may have.
/// </summary>
[Trait("kind", "setup"), Collection("screen")]
public sealed class InstallerTests : IDisposable
{
    static readonly string Setup = Environment.GetEnvironmentVariable("FOCUS_ROCKET_SETUP") ?? Directory.GetFiles(Path.Combine(AppDriver.Root, "publish"), "FocusRocketSetup-*.exe").OrderByDescending(File.GetLastWriteTime).First();
    static readonly string Version = FileVersionInfo.GetVersionInfo(Setup).FileVersion!;

    readonly string _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "focus-rocket-setup-" + Guid.NewGuid().ToString("N"))).FullName, _key = "FocusRocketTest" + Guid.NewGuid().ToString("N");
    string Folder => Path.Combine(_dir, "Программы Ильи", "Focus Rocket"); string Exe => Path.Combine(Folder, "FocusRocket.exe"); string Data => Path.Combine(_dir, "data"); string Menu => Path.Combine(_dir, "menu", "Focus Rocket.lnk"); string Desktop => Path.Combine(_dir, "desktop", "Focus Rocket.lnk");
    /// <summary>All places except the folder of the program: the installer finds that one by itself when the program is there already.</summary>
    string Places => $"--data \"{Data}\" --menu \"{Path.GetDirectoryName(Menu)}\" --desktop \"{Path.GetDirectoryName(Desktop)}\" --pins \"{Path.Combine(_dir, "pins")}\" --key {_key} --log \"{Log}\" --temp \"{_dir}\"";
    string Where => $"--folder \"{Folder}\" {Places}"; string Log => Path.Combine(_dir, "log.txt");
    RegistryKey? Record => Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _key);

    static int Run(string exe, string args) { using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false })!; Assert.True(p.WaitForExit(60000), "the installer has hung"); return p.ExitCode; }
    int Install(string more = "") => Run(Setup, $"--quiet {Where} {more}");
    void Remove(string more = "") { Assert.Equal(0, Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where} {more}")); AppDriver.Until(() => Record is null && !Directory.Exists(Folder), "it is removed", 20); }
    List<Process> Mine => [.. Process.GetProcessesByName("FocusRocket").Where(p => { try { return p.MainModule?.FileName.StartsWith(_dir, StringComparison.OrdinalIgnoreCase) == true; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } })];
    /// <summary>The uninstallers of this check and of no other: several checks may go at the same time.</summary>
    IEnumerable<Process> Removers => Process.GetProcessesByName("Uninstall").Where(p => { try { return p.MainModule?.FileName.StartsWith(_dir, StringComparison.OrdinalIgnoreCase) == true; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } });
    void Start() { using var p = Process.Start(new ProcessStartInfo(Exe, $"--data \"{Data}\"") { UseShellExecute = false })!; AppDriver.Until(() => Mine.Exists(x => x.MainWindowHandle != 0), "the program is open", 20); }

    public void Dispose()
    {
        foreach (var p in Mine.OrderBy(p => p.MainWindowHandle != 0).Concat(Removers)) try { p.Kill(); p.WaitForExit(3000); } catch (InvalidOperationException) { }
        Registry.CurrentUser.DeleteSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _key, false); try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static string Target(string link) { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!; return shell.NameSpace(Path.GetDirectoryName(link)).ParseName(Path.GetFileName(link)).GetLink.Path; }

    [Fact] public void Installs_opens_and_removes_and_the_data_stay()
    {
        Assert.Equal(0, Install()); Assert.Equal(Version, FileVersionInfo.GetVersionInfo(Exe).FileVersion![..Version.Length]); Assert.Equal(Exe, Target(Menu)); Assert.Equal(Exe, Target(Desktop)); Assert.False(Directory.Exists(Folder + ".new"));
        using (var r = Record!) { Assert.Equal(("Focus Rocket", Version, Folder, Exe), ((string)r.GetValue("DisplayName")!, (string)r.GetValue("DisplayVersion")!, (string)r.GetValue("InstallLocation")!, (string)r.GetValue("DisplayIcon")!)); Assert.InRange((int)r.GetValue("EstimatedSize")!, 100_000, 250_000); Assert.Equal($"\"{Path.Combine(Folder, "Uninstall.exe")}\"", r.GetValue("UninstallString")); }
        using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); Start(); AppDriver.Until(() => Directory.Exists(Path.Combine(Data, "extension")), "the extension is prepared"); Assert.False(File.Exists(Path.Combine(Data, "errors.log")));
        Remove(); /* the open program is closed first */ Assert.Empty(Mine); Assert.False(File.Exists(Menu)); Assert.False(File.Exists(Desktop)); using (var s = new Store(Data)) Assert.Equal("Fyzika", s.Subjects()[1].Name);
        Assert.Equal(0, Install("--no-desktop")); Assert.False(File.Exists(Desktop)); Remove("--with-data"); Assert.False(Directory.Exists(Data)); Assert.False(File.Exists(Menu));
    }

    [Fact] public void An_update_takes_the_place_of_the_old_version()
    {
        Assert.Equal(0, Install()); File.WriteAllText(Path.Combine(Folder, "left-from-the-old-version.dll"), ""); using (var r = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _key)) r.SetValue("DisplayVersion", "0.9");
        Start(); Assert.Equal(0, Install()); Assert.Empty(Mine); Assert.False(File.Exists(Path.Combine(Folder, "left-from-the-old-version.dll"))); Assert.False(Directory.Exists(Folder + ".old")); using (var r = Record!) Assert.Equal(Version, r.GetValue("DisplayVersion")); Start();
    }

    /// <summary>Seen in the checks: the removal fell when another copy of the program was just ending. Here copies come and go all the time, and the installer is asked again and again; in a flight it answers at once.</summary>
    [Fact] public void Other_copies_that_come_and_go_do_no_harm()
    {
        Assert.Equal(0, Install()); string other = Path.Combine(_dir, "other"); foreach (var d in Directory.GetDirectories(Folder, "*", SearchOption.AllDirectories).Prepend(Folder)) { string to = d.Replace(Folder, other); Directory.CreateDirectory(to); foreach (var f in Directory.GetFiles(d)) File.Copy(f, Path.Combine(to, Path.GetFileName(f))); }
        using (var s = new Store(Data, "ru")) s.SaveCurrent(Core.Flight.Start(1, "Algebra", 50, false, DateTimeOffset.Now).Data); /* the watchdog stays as long as there is an unfinished flight */ Start(); using (var second = Process.Start(new ProcessStartInfo(Exe, $"--watch {Mine[0].Id} \"{Data}\" 0") { UseShellExecute = false })!) { } AppDriver.Until(() => Mine.Count == 2, "the watchdog"); using var stop = new CancellationTokenSource();
        var noise = Enumerable.Range(0, 6).Select(_ => Task.Run(() => { while (!stop.IsCancellationRequested) using (var p = Process.Start(new ProcessStartInfo(Path.Combine(other, "FocusRocket.exe"), $"--watch 4000000 \"{Data}\" 9") { UseShellExecute = false, CreateNoWindow = true })!) p.WaitForExit(5000); })).ToList(); // a watchdog without a flight leaves at once
        try { for (int i = 0; i < 40; i++) { Assert.Equal(1, Install()); Assert.StartsWith("Stop: ", File.ReadAllText(Log)); } } finally { stop.Cancel(); Task.WaitAll([.. noise], 10000); }
    }

    /// <summary>An antivirus holds a file for a second: the installer waits. When it is held for good, the old program stays whole.</summary>
    [Fact] public void A_file_that_is_held_for_a_moment_is_waited_for()
    {
        Assert.Equal(0, Install()); string held = Path.Combine(Folder, "FocusRocket.dll"); var hold = File.Open(held, FileMode.Open, FileAccess.Read, FileShare.Read); var later = Task.Run(async () => { await Task.Delay(4000); hold.Dispose(); }); Assert.Equal(0, Install()); later.Wait(); File.WriteAllText(Path.Combine(Folder, "mark"), "");
        using (File.Open(held, FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.Equal(1, Install()); Assert.StartsWith("Stop: ", File.ReadAllText(Log)); Assert.True(File.Exists(Path.Combine(Folder, "mark"))); Assert.False(Directory.Exists(Folder + ".new")); Start();
    }

    /// <summary>Half of a program can neither work nor be removed once more. So with a file that is held the removal does nothing, and later it can be repeated.</summary>
    [Fact] public void A_removal_takes_everything_or_nothing()
    {
        Assert.Equal(0, Install()); using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); int files = Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Length; File.Delete(Log);
        using (File.Open(Path.Combine(Folder, "hostfxr.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) { Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where}"); AppDriver.Until(() => File.Exists(Log), "the removal has given up", 20); } Assert.Equal(files, Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Length); Assert.NotNull(Record); Assert.True(File.Exists(Menu)); Start(); Remove("--with-data"); Assert.False(Directory.Exists(Data)); Assert.Empty(Directory.GetDirectories(_dir, "*.old", SearchOption.AllDirectories));
    }

    /// <summary>In a flight there are two processes, the program and its watchdog.</summary>
    [Fact] public void Nothing_is_touched_in_the_middle_of_a_flight()
    {
        Assert.Equal(0, Install()); Start(); using (var second = Process.Start(new ProcessStartInfo(Exe, $"--watch {Mine[0].Id} \"{Data}\" 0") { UseShellExecute = false })!) { } AppDriver.Until(() => Mine.Count == 2, "the watchdog"); var made = File.GetLastWriteTime(Exe); File.WriteAllText(Path.Combine(Folder, "mark"), "");
        Assert.Equal(1, Install()); Assert.True(File.Exists(Path.Combine(Folder, "mark"))); Assert.Equal(2, Mine.Count); Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where}"); Thread.Sleep(2500); Assert.True(File.Exists(Exe)); Assert.NotNull(Record);
    }

    [Fact] public void A_spoiled_installer_leaves_the_old_program_whole()
    {
        Assert.Equal(0, Install()); File.WriteAllText(Path.Combine(Folder, "mark"), ""); string bad = Path.Combine(_dir, "bad.exe"); File.Copy(Setup, bad); using (var f = File.Open(bad, FileMode.Open)) { f.Position = f.Length / 2; var b = new byte[64]; f.ReadExactly(b); f.Position -= 64; f.Write([.. b.Select(x => (byte)~x)]); }
        Assert.Equal(1, Run(bad, $"--quiet {Where}")); Assert.True(File.Exists(Path.Combine(Folder, "mark"))); Assert.False(Directory.Exists(Folder + ".new")); Start();
    }

    [Fact] public void A_folder_without_the_program_is_not_deleted()
    {
        Assert.Equal(0, Install()); string other = Directory.CreateDirectory(Path.Combine(_dir, "photos")).FullName; File.WriteAllText(Path.Combine(other, "cat.jpg"), ""); Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet --folder \"{other}\" --key {_key}"); Thread.Sleep(2500); Assert.True(File.Exists(Path.Combine(other, "cat.jpg"))); Assert.True(File.Exists(Exe));
    }

    // ---- the folder and the language ----

    /// <summary>An installation replaces its folder. So a folder with other files is never taken, whoever asks for it.</summary>
    [Fact] public void A_folder_with_other_files_is_refused()
    {
        Directory.CreateDirectory(Folder); string mine = Path.Combine(Folder, "diploma.docx"); File.WriteAllText(mine, "a year of work"); Assert.Equal(1, Install()); Assert.StartsWith("Stop: ", File.ReadAllText(Log)); Assert.Equal("a year of work", File.ReadAllText(mine)); Assert.Null(Record); Assert.False(Directory.Exists(Folder + ".new")); Assert.False(Directory.Exists(Folder + ".old"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "FocusRocket.dll"), Path.Combine(Folder, "FocusRocket.exe")); Assert.Equal(1, Install()); Assert.True(File.Exists(mine)); /* a copy that was not installed is not ours either */ Directory.Delete(Folder, true); Directory.CreateDirectory(Folder); Assert.Equal(0, Install()); // an empty folder is fine
    }

    [Fact] public void An_update_finds_the_program_where_it_is_and_can_move_it()
    {
        Assert.Equal(0, Install()); File.WriteAllText(Path.Combine(Folder, "mark"), ""); Assert.Equal(0, Run(Setup, $"--quiet {Places}")); Assert.True(File.Exists(Exe)); Assert.False(File.Exists(Path.Combine(Folder, "mark"))); // the same folder, although nobody has named it
        using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); string pins = Directory.CreateDirectory(Path.Combine(_dir, "pins")).FullName; File.Copy(Menu, Path.Combine(pins, "Focus Rocket.lnk")); Start(); // it is open while it moves
        string there = Path.Combine(_dir, "Другой диск", "Focus Rocket"), exe = Path.Combine(there, "FocusRocket.exe"); Assert.Equal(0, Run(Setup, $"--quiet --folder \"{there}\" {Places}")); Assert.Empty(Mine); Assert.True(File.Exists(exe)); Assert.False(Directory.Exists(Folder)); Assert.False(Directory.Exists(Folder + ".old"));
        Assert.All(new[] { Menu, Desktop, Path.Combine(pins, "Focus Rocket.lnk") }, l => Assert.Equal(exe, Target(l))); using (var r = Record!) Assert.Equal((there, $"\"{Path.Combine(there, "Uninstall.exe")}\""), ((string)r.GetValue("InstallLocation")!, (string)r.GetValue("UninstallString")!));
        foreach (string inside in new[] { Path.Combine(there, "runtimes", "Focus Rocket"), Path.Combine(Data, "Focus Rocket") }) { Assert.Equal(1, Run(Setup, $"--quiet --folder \"{inside}\" {Places}")); Assert.False(Directory.Exists(inside)); } Assert.True(File.Exists(exe)); // it would be deleted together with the old folder or with the data
        Assert.Equal(0, Run(Path.Combine(there, "Uninstall.exe"), $"--quiet {Places}")); AppDriver.Until(() => Record is null && !Directory.Exists(there), "it is removed from its new place", 20); Assert.False(File.Exists(Menu)); Assert.False(File.Exists(Desktop)); using (var s = new Store(Data)) Assert.Equal("Fyzika", s.Subjects()[1].Name);
    }

    /// <summary>The first start speaks the language of the installer. A person who already has data keeps their own language.</summary>
    [Fact] public void The_first_start_speaks_the_language_of_the_installer()
    {
        string code = Language.Codes.First(c => c != Loc.ForSystem()); Assert.Equal(0, Install("--language " + code)); Start(); AppDriver.Until(() => { try { using var s = new Store(Data); return s.Setting("language") == code; } catch (Microsoft.Data.Sqlite.SqliteException) { return false; } }, "the language is " + code); foreach (var p in Mine) { p.Kill(); p.WaitForExit(3000); }
        using (var s = new Store(Data)) { Assert.Equal(new Language(code).T("lists.first"), s.Subjects()[0].Name); s.SetSetting("language", Loc.ForSystem()); } string other = Language.Codes.Last(c => c != Loc.ForSystem()); Assert.Equal(0, Install("--language " + other)); Start(); Thread.Sleep(1200); using (var s = new Store(Data)) Assert.Equal(Loc.ForSystem(), s.Setting("language"));
    }

    // ---- the window ----

    static AutomationElement? Find(int process, string id) => Windows(process).Select(w => w.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id))).FirstOrDefault(e => e is not null);
    static IEnumerable<AutomationElement> Windows(int process) => AutomationElement.RootElement.FindAll(TreeScope.Children, new AndCondition(new PropertyCondition(AutomationElement.ProcessIdProperty, process), new PropertyCondition(AutomationElement.NameProperty, "Focus Rocket"))).Cast<AutomationElement>();
    static string Text(int process, string id) => AppDriver.Wait(() => Find(process, id) is { Current.IsOffscreen: false } e ? e.Current.Name : null, id, 20);
    static void Press(int process, string id) => ((InvokePattern)AppDriver.Wait(() => Find(process, id) is { Current: { IsOffscreen: false, IsEnabled: true } } e ? e : null, id, 20).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    static void Shot(int process, string name) { Native.SetThreadDpiAwarenessContext(-4); Thread.Sleep(400); AppDriver.Shot(Windows(process).First().Current.NativeWindowHandle, name); }

    static void Choose(int process, string line)
    {
        var list = AppDriver.Wait(() => Find(process, "Languages"), "the languages", 20); ((ExpandCollapsePattern)list.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand();
        var item = AppDriver.Wait(() => list.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.NameProperty, line), new PropertyCondition(AutomationElement.IsSelectionItemPatternAvailableProperty, true))), line, 10); ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select(); ((ExpandCollapsePattern)list.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Collapse();
    }
    static string Say(string code, string key, params object[] v) => new Language(code).T("setup." + key, v);
    void CloseMine() { AppDriver.Until(() => Mine.Exists(x => x.MainWindowHandle != 0), "the program is open", 20); foreach (var x in Mine) { AppDriver.CloseWindow(Windows(x.Id).First().Current.NativeWindowHandle); x.WaitForExit(8000); } }

    [Fact] public void A_person_presses_two_buttons_to_install_and_one_to_remove()
    {
        using (var s = new Store(Data, "ru")) { }
        using (var p = Process.Start(new ProcessStartInfo(Setup, Where) { UseShellExecute = false })!)
        {
            // The language of Windows, whatever the program speaks; the person can choose another one
            Assert.Equal(Say(Loc.ForSystem(), "ready"), Text(p.Id, "Head")); foreach (string code in Language.Codes) { Choose(p.Id, new Language(code).Name); AppDriver.Until(() => Text(p.Id, "Head") == Say(code, "ready"), code); Assert.Equal(Say(code, "readyText", Version), Text(p.Id, "Text")); Assert.Equal(Folder, Text(p.Id, "Folder")); Shot(p.Id, "setup-1-" + code); }
            Choose(p.Id, "Русский"); Press(p.Id, "Yes"); AppDriver.Until(() => Text(p.Id, "Head") == "Готово к полёту", "it is installed", 40); Shot(p.Id, "setup-2"); Press(p.Id, "Yes"); Assert.True(p.WaitForExit(15000));
        }
        CloseMine(); using (var again = Process.Start(new ProcessStartInfo(Setup, Places + " --language ru") { UseShellExecute = false })!) { Assert.Equal("Focus Rocket уже стоит", Text(again.Id, "Head")); Assert.Contains(Version, Text(again.Id, "Text")); Assert.Equal(Folder, Text(again.Id, "Folder")); Shot(again.Id, "setup-3"); Press(again.Id, "No"); Assert.True(again.WaitForExit(15000)); }
        Run(Path.Combine(Folder, "Uninstall.exe"), Where); var gone = AppDriver.Wait(() => Removers.FirstOrDefault(p => !p.MainModule!.FileName.StartsWith(Folder, StringComparison.OrdinalIgnoreCase)), "the uninstaller", 15); Assert.Equal("Удалить Focus Rocket?", Text(gone.Id, "Head")); /* as the program speaks */ Shot(gone.Id, "setup-4"); Press(gone.Id, "Yes"); AppDriver.Until(() => !Directory.Exists(Folder) && Record is null, "it is removed", 30); AppDriver.Until(() => Text(gone.Id, "Text").Contains("chrome://extensions"), "the last words"); Shot(gone.Id, "setup-5"); Press(gone.Id, "Yes"); Assert.True(gone.WaitForExit(15000)); Assert.True(Directory.Exists(Data));
    }

    /// <summary>The person chooses a folder: the program gets its own one inside it. When the choice does not fit, the reason is shown and the good folder stays.</summary>
    [Fact] public void A_person_chooses_the_folder()
    {
        string photos = Directory.CreateDirectory(Path.Combine(_dir, "photos")).FullName; File.WriteAllText(Path.Combine(photos, "cat.jpg"), ""); string own = Path.Combine(photos, "Focus Rocket");
        void Try(string pick, Action<int> then) { using var p = Process.Start(new ProcessStartInfo(Setup, $"{Where} --language ru --pick \"{pick}\"") { UseShellExecute = false })!; Text(p.Id, "Folder"); Press(p.Id, "Pick"); then(p.Id); if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); } }
        string busy = Directory.CreateDirectory(Path.Combine(_dir, "busy", "Focus Rocket")).FullName; File.WriteAllText(Path.Combine(busy, "x.txt"), ""); Try(busy, p => { AppDriver.Until(() => Text(p, "FolderNote") == Say("ru", "folderTaken", busy), "the reason"); Assert.Equal(Folder, Text(p, "Folder")); Shot(p, "setup-6"); });
        Try(Environment.GetFolderPath(Environment.SpecialFolder.System), p => AppDriver.Until(() => Text(p, "FolderNote").Contains("без прав администратора"), "the reason")); Try(@"\\localhost\nowhere", p => AppDriver.Until(() => Text(p, "FolderNote").Contains("не на этом компьютере"), "the reason"));
        Try(photos, p => { AppDriver.Until(() => Text(p, "Folder") == own, "the folder inside"); Assert.Null(Find(p, "FolderNote")); Press(p, "Yes"); AppDriver.Until(() => Text(p, "Head") == "Готово к полёту", "it is installed", 40); }); Assert.True(File.Exists(Path.Combine(own, "FocusRocket.exe"))); Assert.True(File.Exists(Path.Combine(photos, "cat.jpg"))); Assert.False(Directory.Exists(Folder)); Assert.Equal(Path.Combine(own, "FocusRocket.exe"), Target(Menu));
        // The next time it starts from there and offers to move
        using var again = Process.Start(new ProcessStartInfo(Setup, $"{Places} --language ru --pick \"{Path.Combine(_dir, "Программы Ильи")}\"") { UseShellExecute = false })!; Assert.Equal(own, Text(again.Id, "Folder")); Press(again.Id, "Pick"); AppDriver.Until(() => Text(again.Id, "Folder") == Folder, "the new folder"); Assert.Equal("Программа переедет сюда из прежней папки.", Text(again.Id, "FolderNote")); Press(again.Id, "Yes"); AppDriver.Until(() => Text(again.Id, "Head") == "Готово к полёту", "it has moved", 40); Assert.True(File.Exists(Exe)); Assert.False(Directory.Exists(own)); Assert.True(File.Exists(Path.Combine(photos, "cat.jpg"))); again.Kill();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, uint message, IntPtr w, string l);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint message, IntPtr w, IntPtr l);

    /// <summary>The window of Windows itself: the person writes or chooses a folder there and presses its button.</summary>
    [Fact] public void The_window_of_Windows_gives_the_folder()
    {
        string there = Directory.CreateDirectory(Path.Combine(_dir, "chosen")).FullName; using var p = Process.Start(new ProcessStartInfo(Setup, $"{Where} --language en") { UseShellExecute = false })!; Text(p.Id, "Folder"); _ = Task.Run(() => Press(p.Id, "Pick"));
        var window = AppDriver.Wait(() => AutomationElement.RootElement.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.ProcessIdProperty, p.Id), new PropertyCondition(AutomationElement.NameProperty, "Where to install Focus Rocket"))), "the window of Windows", 25);
        var box = AppDriver.Wait(() => window.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit), new PropertyCondition(AutomationElement.AutomationIdProperty, "1152"))), "the box for the folder", 15); SendMessageW(box.Current.NativeWindowHandle, 0x0C, 0, there); // on a desktop nobody sees there is no keyboard to take
        var button = AppDriver.Wait(() => window.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.AutomationIdProperty, "1")), "its button", 10); Thread.Sleep(400); PostMessageW(button.Current.NativeWindowHandle, 0xF5, 0, 0); AppDriver.Until(() => Text(p.Id, "Folder") == Path.Combine(there, "Focus Rocket"), "the folder", 15); p.Kill();
    }
}
