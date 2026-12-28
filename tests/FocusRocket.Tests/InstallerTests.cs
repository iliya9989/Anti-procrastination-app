using System.Diagnostics;
using System.IO;
using System.Windows.Automation;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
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
    string Where => $"--folder \"{Folder}\" --data \"{Data}\" --menu \"{Path.GetDirectoryName(Menu)}\" --desktop \"{Path.GetDirectoryName(Desktop)}\" --key {_key} --log \"{Log}\" --temp \"{_dir}\""; string Log => Path.Combine(_dir, "log.txt");
    RegistryKey? Record => Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + _key);

    static int Run(string exe, string args) { using var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false })!; Assert.True(p.WaitForExit(60000), "the installer has hung"); return p.ExitCode; }
    int Install(string more = "") => Run(Setup, $"--quiet {Where} {more}");
    void Remove(string more = "") { Assert.Equal(0, Run(Path.Combine(Folder, "Uninstall.exe"), $"--quiet {Where} {more}")); AppDriver.Until(() => Record is null && !Directory.Exists(Folder), "it is removed", 20); }
    List<Process> Mine => [.. Process.GetProcessesByName("FocusRocket").Where(p => { try { return p.MainModule?.FileName == Exe; } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { return false; } })];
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

    // ---- the window ----

    static AutomationElement? Find(int process, string id) => Windows(process).Select(w => w.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, id))).FirstOrDefault(e => e is not null);
    static IEnumerable<AutomationElement> Windows(int process) => AutomationElement.RootElement.FindAll(TreeScope.Children, new AndCondition(new PropertyCondition(AutomationElement.ProcessIdProperty, process), new PropertyCondition(AutomationElement.NameProperty, "Focus Rocket"))).Cast<AutomationElement>();
    static string Text(int process, string id) => AppDriver.Wait(() => Find(process, id) is { Current.IsOffscreen: false } e ? e.Current.Name : null, id, 20);
    static void Press(int process, string id) => ((InvokePattern)AppDriver.Wait(() => Find(process, id) is { Current: { IsOffscreen: false, IsEnabled: true } } e ? e : null, id, 20).GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    static void Shot(int process, string name) { Native.SetThreadDpiAwarenessContext(-4); Thread.Sleep(400); AppDriver.Shot(Windows(process).First().Current.NativeWindowHandle, name); }

    [Fact] public void A_person_presses_two_buttons_to_install_and_one_to_remove()
    {
        using (var s = new Store(Data, "ru")) { } // the program already speaks Russian here, whatever Windows speaks
        using (var p = Process.Start(new ProcessStartInfo(Setup, Where) { UseShellExecute = false })!)
        {
            Assert.StartsWith("Установить", Text(p.Id, "Head")); Press(p.Id, "Tongue"); Assert.Equal("Install Focus Rocket", Text(p.Id, "Head")); Press(p.Id, "Tongue"); Assert.StartsWith("Версия " + Version, Text(p.Id, "Text")); Shot(p.Id, "setup-1"); Press(p.Id, "Yes"); AppDriver.Until(() => Text(p.Id, "Head") is "Ready for liftoff" or "Готово к полёту", "it is installed", 40); Shot(p.Id, "setup-2"); Press(p.Id, "Yes"); Assert.True(p.WaitForExit(15000));
        }
        AppDriver.Until(() => Mine.Exists(x => x.MainWindowHandle != 0), "the program is open", 20); foreach (var x in Mine) { AppDriver.CloseWindow(Windows(x.Id).First().Current.NativeWindowHandle); x.WaitForExit(8000); }
        using (var again = Process.Start(new ProcessStartInfo(Setup, Where) { UseShellExecute = false })!) { Assert.Contains(Version, Text(again.Id, "Text")); Shot(again.Id, "setup-3"); Press(again.Id, "No"); Assert.True(again.WaitForExit(15000)); }
        Run(Path.Combine(Folder, "Uninstall.exe"), Where); var gone = AppDriver.Wait(() => Removers.FirstOrDefault(p => !p.MainModule!.FileName.StartsWith(Folder, StringComparison.OrdinalIgnoreCase)), "the uninstaller", 15); Assert.Contains("Focus Rocket", Text(gone.Id, "Head")); Shot(gone.Id, "setup-4"); Press(gone.Id, "Yes"); AppDriver.Until(() => !Directory.Exists(Folder) && Record is null, "it is removed", 30); AppDriver.Until(() => Text(gone.Id, "Text").Contains("chrome://extensions"), "the last words"); Shot(gone.Id, "setup-5"); Press(gone.Id, "Yes"); Assert.True(gone.WaitForExit(15000)); Assert.True(Directory.Exists(Data));
    }
}
