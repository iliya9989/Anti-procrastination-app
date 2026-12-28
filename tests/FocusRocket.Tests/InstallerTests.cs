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

    static int Run(string exe, string args) => RunIn("", exe, args);
    static int RunIn(string folder, string exe, string args) { using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = folder })!; Assert.True(p.WaitForExit(60000), "the installer has hung"); return p.ExitCode; }
    int Install(string more = "") => Run(Setup, $"--quiet {Where} {more}");
    void Remove(string more = "") { Assert.Equal(0, Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where} {more}")); AppDriver.Until(() => Record is null && !Directory.Exists(Folder), "it is removed", 20); }
    List<Process> Mine => [.. Process.GetProcessesByName("FocusRocket").Where(p => { try { return p.MainModule?.FileName.StartsWith(_dir, StringComparison.OrdinalIgnoreCase) == true; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } })];
    /// <summary>The uninstallers of this check and of no other: several checks may go at the same time.</summary>
    IEnumerable<Process> Removers => Process.GetProcessesByName("Uninstall").Where(p => { try { return p.MainModule?.FileName.StartsWith(_dir, StringComparison.OrdinalIgnoreCase) == true; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } });
    /// <summary>The copy of the uninstaller that goes on from the folder for temporary files. A process that is just starting or ending does not tell its path.</summary>
    Process? Leaving => Process.GetProcessesByName("Uninstall").FirstOrDefault(p => { try { return p.MainModule?.FileName is { } file && file.StartsWith(_dir, StringComparison.OrdinalIgnoreCase) && !file.StartsWith(Folder, StringComparison.OrdinalIgnoreCase); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } });
    void Start() { using var p = Process.Start(new ProcessStartInfo(Exe, $"--data \"{Data}\"") { UseShellExecute = false })!; AppDriver.Until(() => Mine.Exists(x => x.MainWindowHandle != 0), "the program is open", 20); }

    public void Dispose()
    {
        foreach (var p in Mine.OrderBy(p => p.MainWindowHandle != 0).Concat(Removers)) try { p.Kill(); p.WaitForExit(3000); } catch (InvalidOperationException) { }
        Registry.CurrentUser.DeleteSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _key, false); try { Directory.Delete(_dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    static string Target(string link) { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!; return shell.NameSpace(Path.GetDirectoryName(link)).ParseName(Path.GetFileName(link)).GetLink.Path; }

    [Fact] public void Installs_opens_and_removes_and_the_data_stay()
    {
        Assert.Equal(0, Install()); Assert.Equal(Version, FileVersionInfo.GetVersionInfo(Exe).FileVersion![..Version.Length]); Assert.Equal(Exe, Target(Menu)); Assert.Equal(Exe, Target(Desktop)); Assert.False(Directory.Exists(Folder + ".setup-new"));
        using (var r = Record!) { Assert.Equal(("Focus Rocket", Version, Folder, Exe), ((string)r.GetValue("DisplayName")!, (string)r.GetValue("DisplayVersion")!, (string)r.GetValue("InstallLocation")!, (string)r.GetValue("DisplayIcon")!)); Assert.InRange((int)r.GetValue("EstimatedSize")!, 100_000, 250_000); Assert.Equal($"\"{Path.Combine(Folder, "Uninstall.exe")}\"", r.GetValue("UninstallString")); }
        using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); Start(); AppDriver.Until(() => Directory.Exists(Path.Combine(Data, "extension")), "the extension is prepared"); Assert.False(File.Exists(Path.Combine(Data, "errors.log")));
        Remove(); /* the open program is closed first */ Assert.Empty(Mine); Assert.False(File.Exists(Menu)); Assert.False(File.Exists(Desktop)); using (var s = new Store(Data)) Assert.Equal("Fyzika", s.Subjects()[1].Name);
        Assert.Equal(0, Install("--no-desktop")); Assert.False(File.Exists(Desktop)); Remove("--with-data"); Assert.False(Directory.Exists(Data)); Assert.False(File.Exists(Menu));
    }

    [Fact] public void An_update_takes_the_place_of_the_old_version()
    {
        Assert.Equal(0, Install()); File.WriteAllText(Path.Combine(Folder, "left-from-the-old-version.dll"), ""); using (var r = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _key)) r.SetValue("DisplayVersion", "0.9");
        Start(); Assert.Equal(0, Install()); Assert.Empty(Mine); Assert.False(File.Exists(Path.Combine(Folder, "left-from-the-old-version.dll"))); Assert.False(Directory.Exists(Folder + ".setup-old")); using (var r = Record!) Assert.Equal(Version, r.GetValue("DisplayVersion")); Start();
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
        using (File.Open(held, FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.Equal(1, Install()); Assert.StartsWith("Stop: ", File.ReadAllText(Log)); Assert.True(File.Exists(Path.Combine(Folder, "mark"))); Assert.False(Directory.Exists(Folder + ".setup-new")); Start();
    }

    /// <summary>Half of a program can neither work nor be removed once more. So with a file that is held the removal does nothing, and later it can be repeated.</summary>
    [Fact] public void A_removal_takes_everything_or_nothing()
    {
        Assert.Equal(0, Install()); using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); int files = Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Length; File.Delete(Log);
        using (File.Open(Path.Combine(Folder, "hostfxr.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) { Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet --with-data {Where}"); AppDriver.Until(() => File.Exists(Log), "the removal has given up", 20); using (var s = new Store(Data)) Assert.Equal("Fyzika", s.Subjects()[1].Name); /* the data do not go before the program */ Assert.Contains(Say("ru", "heldBy", "|").Split('|')[1], File.ReadAllText(Log)); /* it names the program that holds the file */ } Assert.Equal(files, Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Length); Assert.NotNull(Record); Assert.True(File.Exists(Menu)); File.Delete(Log);
        using (File.Open(Path.Combine(Data, "focus-rocket.db"), FileMode.Open, FileAccess.Read, FileShare.Read)) { Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet --with-data {Where}"); AppDriver.Until(() => File.Exists(Log), "the removal has given up again", 20); } Assert.Equal(files, Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).Length); Assert.NotNull(Record); /* and the program comes back when the data cannot go */ Start(); Remove("--with-data"); Assert.False(Directory.Exists(Data)); Assert.Empty(Directory.GetDirectories(_dir, "*.setup-old", SearchOption.AllDirectories));
    }

    static Process Standing(string folder) => Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 60 127.0.0.1 > nul") { WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true })!;

    /// <summary>
    /// Found by the person: a double click on Uninstall.exe in the folder of the program starts it «standing» in that folder, and then it held the folder itself.
    /// A console or another program may stand there too: then only an empty folder stays, and an update goes through as usual.
    /// </summary>
    [Fact] public void Nobody_who_stands_in_the_folder_stops_an_update_or_a_removal()
    {
        Assert.Equal(0, Install()); Assert.Equal(0, RunIn(Folder, Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where}")); AppDriver.Until(() => Record is null && !Directory.Exists(Folder), "it is removed although it was started from its own folder", 20);
        Assert.Equal(0, Install()); File.WriteAllText(Path.Combine(Folder, "mark"), ""); using var console = Standing(Folder);
        try
        {
            Assert.Equal(0, Install()); Assert.False(File.Exists(Path.Combine(Folder, "mark"))); Assert.True(File.Exists(Exe)); Assert.False(Directory.Exists(Folder + ".setup-new")); Assert.False(Directory.Exists(Folder + ".setup-old")); Start(); foreach (var p in Mine) { p.Kill(); p.WaitForExit(3000); }
            Assert.Equal(0, Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where}")); AppDriver.Until(() => Record is null && Directory.GetFileSystemEntries(Folder).Length == 0, "everything in the folder is gone", 20); Assert.False(File.Exists(Menu)); Assert.Equal(0, Install()); // and it can come back to the same place
        }
        finally { console.Kill(true); }
    }

    /// <summary>The folder is open in a window of Windows, as in Explorer, and the person looks at its files while they are replaced and removed.</summary>
    [Fact] public void A_window_that_shows_the_folder_does_no_harm()
    {
        Assert.Equal(0, Install()); string title = "files of the program " + _key; var view = new Thread(() => new Microsoft.Win32.OpenFileDialog { InitialDirectory = Folder, Title = title }.ShowDialog()) { IsBackground = true }; view.SetApartmentState(ApartmentState.STA); view.Start();
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindowW(string? name, string title); AppDriver.Until(() => FindWindowW("#32770", title) != 0, "the window with the files", 20);
        try
        {
            var window = AutomationElement.FromHandle(FindWindowW("#32770", title)); AppDriver.Until(() => window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, "FocusRocket.exe")) is not null || window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, "FocusRocket")) is not null, "the files can be seen", 20);
            File.WriteAllText(Path.Combine(Folder, "mark"), ""); Assert.Equal(0, Install()); Assert.False(File.Exists(Path.Combine(Folder, "mark"))); Thread.Sleep(1500); Assert.Equal(0, RunIn(Folder, Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where}")); AppDriver.Until(() => Record is null && (!Directory.Exists(Folder) || Directory.GetFileSystemEntries(Folder).Length == 0), "it is removed", 20);
        }
        finally { PostMessageW(FindWindowW("#32770", title), 0x10, 0, 0); view.Join(5000); }
    }

    /// <summary>A person may keep copies beside the program and beside the data under the most usual names. They are not ours to delete.</summary>
    [Fact] public void Copies_the_person_has_made_by_hand_are_left_alone()
    {
        Assert.Equal(0, Install()); using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); foreach (string mine in new[] { Folder + ".old", Folder + ".new", Folder + ".bak", Data + ".old", Data + " copy" }) { Directory.CreateDirectory(mine); File.WriteAllText(Path.Combine(mine, "mine.txt"), mine); }
        Assert.Equal(0, Install()); Remove("--with-data"); Assert.False(Directory.Exists(Data)); foreach (string mine in new[] { Folder + ".old", Folder + ".new", Folder + ".bak", Data + ".old", Data + " copy" }) Assert.Equal(mine, File.ReadAllText(Path.Combine(mine, "mine.txt")));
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
        Assert.Equal(1, Run(bad, $"--quiet {Where}")); Assert.True(File.Exists(Path.Combine(Folder, "mark"))); Assert.False(Directory.Exists(Folder + ".setup-new")); Start();
    }

    [Fact] public void A_folder_without_the_program_is_not_deleted()
    {
        Assert.Equal(0, Install()); string other = Directory.CreateDirectory(Path.Combine(_dir, "photos")).FullName; File.WriteAllText(Path.Combine(other, "cat.jpg"), ""); Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet --folder \"{other}\" --key {_key}"); Thread.Sleep(2500); Assert.True(File.Exists(Path.Combine(other, "cat.jpg"))); Assert.True(File.Exists(Exe));
    }

    // ---- what else may happen to a person ----

    static string Outer(string version) => Path.Combine(AppDriver.Root, "publish", "old", $"FocusRocketSetup-{version}.exe");

    /// <summary>The power goes off at any moment of an update. Either version may be there afterwards, but the next installation always puts everything right.</summary>
    [Fact] public void An_update_that_was_cut_off_is_put_right_by_the_next_one()
    {
        Assert.Equal(0, Install()); using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); var random = new Random(7); int whole = 0; for (int i = 0; i < 9; i++) { using var p = Process.Start(new ProcessStartInfo(Setup, $"--quiet {Where}") { UseShellExecute = false })!; Thread.Sleep(300 + i * 350 + random.Next(150)); if (!p.HasExited) p.Kill(); p.WaitForExit(3000); if (File.Exists(Exe) && File.Exists(Path.Combine(Folder, "Uninstall.exe"))) whole++; } Assert.InRange(whole, 6, 9);
        Assert.Equal(0, Install()); Start(); foreach (var p in Mine) { p.Kill(); p.WaitForExit(3000); }
        // The worst moment: the old version has stepped aside, and the new one is not in its place yet
        Directory.Move(Folder, Folder + ".setup-old"); Directory.CreateDirectory(Folder + ".setup-new"); File.WriteAllText(Path.Combine(Folder + ".setup-new", "half.dll"), ""); string bad = Path.Combine(_dir, "bad.exe"); File.Copy(Setup, bad); using (var f = File.Open(bad, FileMode.Open)) { f.Position = f.Length / 2; f.Write(new byte[64]); }
        Assert.Equal(1, Run(bad, $"--quiet {Places}")); Assert.True(File.Exists(Exe), "even an installer that cannot work brings the old version back"); Directory.Move(Folder, Folder + ".setup-old"); Assert.Equal(0, Run(Setup, $"--quiet {Places}")); Assert.True(File.Exists(Exe), "the update finds the place of the program"); Assert.False(Directory.Exists(Folder + ".setup-old")); Assert.False(Directory.Exists(Folder + ".setup-new")); using (var s = new Store(Data)) Assert.Equal("Fyzika", s.Subjects()[1].Name); Remove();
    }

    /// <summary>The program is open and shows a window of Windows, for example to choose a file.</summary>
    [Fact] public void A_program_with_an_open_dialog_is_closed_as_well()
    {
        Assert.Equal(0, Install()); using (var s = new Store(Data, "ru")) s.SetSetting("tour", "done"); Start(); int id = Mine[0].Id; T Pattern<T>(AutomationElement e, AutomationPattern p) => (T)e.GetCurrentPattern(p); AutomationElement Named(string name) => AppDriver.Wait(() => Windows(id).Select(w => w.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name))).FirstOrDefault(e => e is not null), name, 20);
        Pattern<SelectionItemPattern>(Named("Списки"), SelectionItemPattern.Pattern).Select(); _ = Task.Run(() => Pattern<InvokePattern>(Named("Выбрать файл программы…"), InvokePattern.Pattern).Invoke()); AppDriver.Until(() => AutomationElement.RootElement.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.ProcessIdProperty, id), new PropertyCondition(AutomationElement.NameProperty, "Выбери файл программы"))) is not null, "the window with files", 20);
        Assert.Equal(0, Install()); Assert.Empty(Mine); Assert.False(File.Exists(Path.Combine(Data, "errors.log")), "the program has closed without an error");
    }

    /// <summary>A double click too many opens two installers. One waits for the other, and nothing breaks.</summary>
    [Fact] public void Two_installers_at_once_do_not_fight()
    {
        var both = Enumerable.Range(0, 3).Select(_ => Process.Start(new ProcessStartInfo(Setup, $"--quiet {Where}") { UseShellExecute = false })!).ToList(); foreach (var p in both) { Assert.True(p.WaitForExit(90000)); Assert.Equal(0, p.ExitCode); } Start(); foreach (var p in Mine) { p.Kill(); p.WaitForExit(3000); }
        // By itself a removal takes less than half a second. Here it is held at its start, so that the installer comes in the middle of it for certain
        using var gate = new Mutex(true, @"Local\FocusRocketSetup-" + _key); using var remove = Process.Start(new ProcessStartInfo(Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where}") { UseShellExecute = false })!; var remover = AppDriver.Wait(() => Leaving, "the removal waits"); Thread.Sleep(1000);
        using var next = Process.Start(new ProcessStartInfo(Setup, $"--quiet {Where}") { UseShellExecute = false })!; Thread.Sleep(2000); Assert.False(remover.HasExited); Assert.False(next.HasExited); Assert.True(File.Exists(Exe), "nobody touches the program while another one is at work"); gate.ReleaseMutex();
        Assert.True(next.WaitForExit(60000)); Assert.Equal(0, next.ExitCode); Assert.True(remover.WaitForExit(20000)); Assert.True(File.Exists(Exe)); Assert.NotNull(Record); Start(); // the installer that was started during the removal comes after it
    }

    /// <summary>Somebody has deleted a part of the program by hand, or its files came with the mark «read-only».</summary>
    [Fact] public void What_was_spoiled_by_hand_can_still_be_removed()
    {
        Assert.Equal(0, Install()); File.Delete(Exe); foreach (var f in Directory.GetFiles(Folder).Take(20)) File.SetAttributes(f, FileAttributes.ReadOnly); Remove(); Assert.False(File.Exists(Menu)); Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(Folder)!)); /* nothing is left aside */ Assert.Equal(0, Install()); foreach (var f in Directory.GetFiles(Folder).Take(20)) File.SetAttributes(f, FileAttributes.ReadOnly); Assert.Equal(0, Install()); Assert.Equal([Folder], Directory.GetDirectories(Path.GetDirectoryName(Folder)!));
        // The remover alone in a folder of the person is not a reason to delete that folder
        string papers = Directory.CreateDirectory(Path.Combine(_dir, "papers")).FullName; File.WriteAllText(Path.Combine(papers, "diploma.docx"), ""); File.Copy(Path.Combine(Folder, "Uninstall.exe"), Path.Combine(papers, "Uninstall.exe")); RunIn(papers, Path.Combine(papers, "Uninstall.exe"), $"--quiet {Places}"); Thread.Sleep(2500); Assert.True(File.Exists(Path.Combine(papers, "diploma.docx"))); Assert.True(File.Exists(Exe));
    }

    /// <summary>The whole disk is chosen, not a folder: the program gets one of its own there.</summary>
    [Fact] public void Another_disk_can_be_chosen()
    {
        char letter = "XWVUQP".First(c => !DriveInfo.GetDrives().Any(d => d.Name[0] == c)); string root = Directory.CreateDirectory(Path.Combine(_dir, "disk")).FullName; Run("subst", $"{letter}: \"{root}\""); try
        {
            using var p = Process.Start(new ProcessStartInfo(Setup, $"{Where} --language ru --pick {letter}:\\") { UseShellExecute = false })!; Text(p.Id, "Folder"); Press(p.Id, "Pick"); AppDriver.Until(() => Text(p.Id, "Folder") == $"{letter}:\\Focus Rocket", "the folder on the other disk"); Press(p.Id, "Yes"); AppDriver.Until(() => Text(p.Id, "Head") == "Готово к полёту", "it is installed", 40); p.Kill(); Assert.True(File.Exists(Path.Combine(root, "Focus Rocket", "FocusRocket.exe"))); Assert.Equal(0, RunIn($"{letter}:\\Focus Rocket", $"{letter}:\\Focus Rocket\\Uninstall.exe", $"--quiet {Places}")); AppDriver.Until(() => Record is null && !Directory.Exists(Path.Combine(root, "Focus Rocket")), "it is removed from the other disk", 20);
        }
        finally { Run("subst", $"{letter}: /d"); }
    }

    /// <summary>A program without some of its files, taken by an antivirus for example, is repaired by the same installer.</summary>
    [Fact] public void A_broken_program_is_repaired()
    {
        foreach (string gone in new[] { "FocusRocket.exe", "FocusRocket.dll", "Uninstall.exe", "coreclr.dll" }) { Assert.Equal(0, Install()); File.Delete(Path.Combine(Folder, gone)); Assert.Equal(0, Run(Setup, $"--quiet {Places}")); Assert.True(File.Exists(Path.Combine(Folder, gone)), gone); }
        File.Delete(Exe); File.Delete(Path.Combine(Folder, "Uninstall.exe")); Assert.Equal(0, Run(Setup, $"--quiet {Places}")); Start(); foreach (var p in Mine) { p.Kill(); p.WaitForExit(3000); } Remove();
    }

    /// <summary>On a low screen the picture gives way and the buttons stay in sight. The longest page is the one with a refused folder.</summary>
    [Fact] public void Buttons_can_be_seen_on_a_low_screen()
    {
        string busy = Directory.CreateDirectory(Path.Combine(_dir, "a folder with a long name", "Focus Rocket")).FullName; File.WriteAllText(Path.Combine(busy, "x.txt"), ""); Native.SetThreadDpiAwarenessContext(-4);
        foreach (string code in Language.Codes) { using var p = Process.Start(new ProcessStartInfo(Setup, $"{Where} --language {code} --screen 552 --pick \"{busy}\"") { UseShellExecute = false })!; Text(p.Id, "Folder"); Press(p.Id, "Pick"); AppDriver.Until(() => Find(p.Id, "FolderNote") is not null, "the reason"); Thread.Sleep(300); IntPtr h = Windows(p.Id).First().Current.NativeWindowHandle; Native.DwmGetRect(h, 9, out RECT r, 16); double k = Native.ScaleOf(Native.MonitorFromWindow(h, 2)); Shot(p.Id, "setup-low-" + code); p.Kill(); Assert.InRange(r.Height / k, 200, 552); }
    }

    /// <summary>A Windows in a language nobody has translated yet gets English.</summary>
    [Theory] [InlineData("de-DE", "en")] [InlineData("sk-SK", "en")] [InlineData("en-GB", "en")] [InlineData("cs-CZ", "cs")] [InlineData("ru-RU", "ru")] public void The_installer_follows_the_language_of_Windows(string windows, string code)
    {
        using var p = Process.Start(new ProcessStartInfo(Setup, $"{Where} --windows {windows}") { UseShellExecute = false })!; Assert.Equal(Say(code, "ready"), Text(p.Id, "Head")); p.Kill();
    }

    /// <summary>The previous versions over the new one and back: the data stay, and every version can be removed.</summary>
    [Fact] public void Versions_replace_each_other_in_both_directions()
    {
        if (!File.Exists(Outer("1.0.0"))) return; string Now() => FileVersionInfo.GetVersionInfo(Exe).FileVersion![..5]; Assert.Equal(0, Run(Outer("1.0.0"), $"--quiet {Where}")); Assert.Equal("1.0.0", Now()); using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); Start(); foreach (var p in Mine) { p.Kill(); p.WaitForExit(3000); }
        foreach (string version in new[] { "1.0.1", "", "1.0.3", "", "1.0.0", "" }) { Assert.Equal(0, version == "" ? Run(Setup, $"--quiet {Places}") : Run(Outer(version), $"--quiet {Where}")); Assert.Equal(version == "" ? Version[..5] : version, Now()); Start(); Thread.Sleep(600); foreach (var p in Mine) { p.Kill(); p.WaitForExit(3000); } using var r = Record!; Assert.Equal(Now(), ((string)r.GetValue("DisplayVersion")!)[..5]); }
        Assert.False(File.Exists(Path.Combine(Data, "errors.log"))); using (var s = new Store(Data)) Assert.Equal("Fyzika", s.Subjects()[1].Name); RunIn(Folder, Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where}"); AppDriver.Until(() => Record is null && !Directory.Exists(Folder), "it is removed", 20);
    }

    // ---- the folder and the language ----

    /// <summary>An installation replaces its folder. So a folder with other files is never taken, whoever asks for it.</summary>
    [Fact] public void A_folder_with_other_files_is_refused()
    {
        Directory.CreateDirectory(Folder); string mine = Path.Combine(Folder, "diploma.docx"); File.WriteAllText(mine, "a year of work"); Assert.Equal(1, Install()); Assert.StartsWith("Stop: ", File.ReadAllText(Log)); Assert.Equal("a year of work", File.ReadAllText(mine)); Assert.Null(Record); Assert.False(Directory.Exists(Folder + ".setup-new")); Assert.False(Directory.Exists(Folder + ".setup-old"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "FocusRocket.dll"), Path.Combine(Folder, "FocusRocket.exe")); Assert.Equal(1, Install()); Assert.True(File.Exists(mine)); /* a copy that was not installed is not ours either */ Directory.Delete(Folder, true); Directory.CreateDirectory(Folder); Assert.Equal(0, Install()); // an empty folder is fine
    }

    [Fact] public void An_update_finds_the_program_where_it_is_and_can_move_it()
    {
        Assert.Equal(0, Install()); File.WriteAllText(Path.Combine(Folder, "mark"), ""); Assert.Equal(0, Run(Setup, $"--quiet {Places}")); Assert.True(File.Exists(Exe)); Assert.False(File.Exists(Path.Combine(Folder, "mark"))); // the same folder, although nobody has named it
        using (var s = new Store(Data, "ru")) s.AddSubject("Fyzika", "comet"); string pins = Directory.CreateDirectory(Path.Combine(_dir, "pins")).FullName; File.Copy(Menu, Path.Combine(pins, "Focus Rocket.lnk")); Start(); // it is open while it moves
        string there = Path.Combine(_dir, "Другой диск", "Focus Rocket"), exe = Path.Combine(there, "FocusRocket.exe"); Assert.Equal(0, Run(Setup, $"--quiet --folder \"{there}\" {Places}")); Assert.Empty(Mine); Assert.True(File.Exists(exe)); Assert.False(Directory.Exists(Folder)); Assert.False(Directory.Exists(Folder + ".setup-old"));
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
            Assert.Equal(Say(Loc.ForSystem(), "ready"), Text(p.Id, "Head")); foreach (string code in Language.Codes) { Choose(p.Id, new Language(code).Name); AppDriver.Until(() => Text(p.Id, "Head") == Say(code, "ready"), code); Assert.Equal(Say(code, "readyText", Version) + "\n" + Say(code, "dataFound"), Text(p.Id, "Text").Replace("\r", "")); Assert.Equal(Folder, Text(p.Id, "Folder")); Shot(p.Id, "setup-1-" + code); }
            Choose(p.Id, "Русский"); Press(p.Id, "Yes"); AppDriver.Until(() => Text(p.Id, "Head") == "Готово к полёту", "it is installed", 40); Shot(p.Id, "setup-2"); Press(p.Id, "Yes"); Assert.True(p.WaitForExit(15000));
        }
        CloseMine(); using (var again = Process.Start(new ProcessStartInfo(Setup, Places + " --language ru") { UseShellExecute = false })!) { Assert.Equal("Focus Rocket уже стоит", Text(again.Id, "Head")); Assert.Contains(Version, Text(again.Id, "Text")); Assert.Equal(Folder, Text(again.Id, "Folder")); Shot(again.Id, "setup-3"); Press(again.Id, "No"); Assert.True(again.WaitForExit(15000)); }
        RunIn(Folder, Path.Combine(Folder, "Uninstall.exe"), Where); /* a double click in the folder of the program */ var gone = AppDriver.Wait(() => Leaving, "the uninstaller", 15); Assert.Equal("Удалить Focus Rocket?", Text(gone.Id, "Head")); /* as the program speaks */ Shot(gone.Id, "setup-4"); Press(gone.Id, "Yes"); AppDriver.Until(() => !Directory.Exists(Folder) && Record is null, "it is removed", 30); AppDriver.Until(() => Text(gone.Id, "Text").Contains("chrome://extensions"), "the last words"); Shot(gone.Id, "setup-5"); Press(gone.Id, "Yes"); Assert.True(gone.WaitForExit(15000)); Assert.True(Directory.Exists(Data));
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

    void Flight() { using (var s = new Store(Data, "ru")) s.SaveCurrent(Core.Flight.Start(1, "Algebra", 50, false, DateTimeOffset.Now).Data); Start(); using (var second = Process.Start(new ProcessStartInfo(Exe, $"--watch {Mine[0].Id} \"{Data}\" 0") { UseShellExecute = false })!) { } AppDriver.Until(() => Mine.Count == 2, "the watchdog"); }
    void Land() { foreach (var p in Mine.OrderBy(p => p.MainWindowHandle != 0)) { p.Kill(); p.WaitForExit(3000); } }
    static void Head(int process, string head) => AppDriver.Until(() => Text(process, "Head") == head, head, 40);
    Process Remover() { RunIn(Folder, Path.Combine(Folder, "Uninstall.exe"), Where); return AppDriver.Wait(() => Leaving, "the uninstaller", 15); }

    /// <summary>What stands in the way is named in the window, and when it is gone, the same button goes on.</summary>
    [Fact] public void The_windows_lead_the_person_through_every_obstacle()
    {
        Assert.Equal(0, Install()); Flight(); using (var p = Process.Start(new ProcessStartInfo(Setup, $"{Where} --language ru") { UseShellExecute = false })!)
        {
            Head(p.Id, "Focus Rocket уже стоит"); Press(p.Id, "Yes"); Head(p.Id, "Идёт полёт"); Shot(p.Id, "setup-8"); Assert.Equal(2, Mine.Count); Press(p.Id, "Yes"); Head(p.Id, "Идёт полёт"); /* still */ Land(); using (var s = new Store(Data)) s.Finish(s.LoadCurrent()!, 0); Start(); Press(p.Id, "Yes"); Head(p.Id, "Focus Rocket сейчас открыта"); Shot(p.Id, "setup-9"); Press(p.Id, "Yes"); Head(p.Id, "Готово к полёту"); Assert.Empty(Mine); Press(p.Id, "No"); Assert.True(p.WaitForExit(8000));
        }
        Start(); using var gone = Remover(); Head(gone.Id, "Удалить Focus Rocket?"); Press(gone.Id, "Yes"); Head(gone.Id, "Focus Rocket сейчас открыта"); using (File.Open(Path.Combine(Folder, "hostfxr.dll"), FileMode.Open, FileAccess.Read, FileShare.Read)) { Press(gone.Id, "Yes"); Head(gone.Id, "Не получилось"); Assert.StartsWith("Файлы программы сейчас держит ", Text(gone.Id, "Text")); Shot(gone.Id, "setup-10"); Assert.True(File.Exists(Exe)); }
        Press(gone.Id, "Yes"); Head(gone.Id, "Focus Rocket удалена"); Assert.False(Directory.Exists(Folder)); Assert.Null(Record); Assert.True(Directory.Exists(Data)); Press(gone.Id, "Yes"); Assert.True(gone.WaitForExit(8000));
        // Installed anew, it tells that the lists are still here and does not ask to add the extension once more
        using var back = Process.Start(new ProcessStartInfo(Setup, $"{Where} --language ru") { UseShellExecute = false })!; Head(back.Id, "Установить Focus Rocket"); Assert.EndsWith(Say("ru", "dataFound"), Text(back.Id, "Text")); Shot(back.Id, "setup-11"); Press(back.Id, "Yes"); Head(back.Id, "Готово к полёту"); Assert.Equal(Say("ru", "doneUpdate", Version), Text(back.Id, "Text")); Press(back.Id, "No"); Assert.True(back.WaitForExit(8000));
    }

    /// <summary>Everything goes away, also the lists, while Chrome is open and works with the extension that lies among the data.</summary>
    [Fact] public void The_data_go_too_when_the_person_ticks_it_even_with_Chrome_open()
    {
        Assert.Equal(0, Install()); Start(); AppDriver.Until(() => File.Exists(Path.Combine(Data, "extension", "manifest.json")), "the extension is prepared"); Thread.Sleep(500); using var chrome = new ChromeDriver(extension: Path.Combine(Data, "extension")); chrome.Ready(chrome.Open("study/lesson")); Assert.StartsWith("0.1.", chrome.Worker("chrome.runtime.getManifest().version"));
        using var gone = Remover(); string code = Loc.ForSystem(); /* a new person has the language of Windows */ Head(gone.Id, Say(code, "remove")); var tick = AppDriver.Wait(() => Find(gone.Id, "Tick"), "the tick", 10); ((TogglePattern)tick.GetCurrentPattern(TogglePattern.Pattern)).Toggle(); Press(gone.Id, "Yes"); Head(gone.Id, Say(code, "open")); Press(gone.Id, "Yes"); Head(gone.Id, Say(code, "removed")); Assert.False(Directory.Exists(Folder)); Assert.False(Directory.Exists(Data)); Assert.False(Directory.Exists(Data + ".setup-old")); Press(gone.Id, "Yes"); Assert.True(gone.WaitForExit(8000));
        Assert.Equal(["desktop", "menu"], Directory.GetDirectories(_dir).Select(Path.GetFileName).Where(d => d is not null && !d.StartsWith("FocusRocketUninstall-") && Directory.GetFileSystemEntries(Path.Combine(_dir, d)).Length == 0).Where(d => d is "desktop" or "menu").Order()); // no shortcuts either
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
