using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Automation;
using FocusRocket.App.Platform;
using FocusRocket.Core;
using Microsoft.Win32;

namespace FocusRocket.Tests;

/// <summary>
/// The installation as the person does it, in the real place and through the real windows of Windows: Explorer, a double click, the page of installed
/// programs. It changes what is installed on this laptop, so it runs only when it is asked for, one step after another: FOCUS_ROCKET_REAL=1.
/// The program is never opened here, and the data of the person must stay as they were to the last byte.
/// </summary>
[Trait("kind", "real"), Trait("needs", "nobody"), Collection("screen")]
public class RealInstallTests : IDisposable
{
    /// <summary>The windows of Windows this check has opened. It closes them itself and touches no window of the person.</summary>
    readonly List<IntPtr> _opened = [];
    public void Dispose() { foreach (var h in _opened) AppDriver.CloseWindow(h); }

    static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder = Path.Combine(Local, "Programs", "Focus Rocket"), Data = Path.Combine(Local, "FocusRocket"), Publish = Path.Combine(AppDriver.Root, "publish");
    static readonly string Menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Focus Rocket.lnk"), Desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Focus Rocket.lnk");
    static string Setup => Directory.GetFiles(Publish, "FocusRocketSetup-*.exe").Single(); static string New => FileVersionInfo.GetVersionInfo(Setup).FileVersion![..5];
    static string? Version { get { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\FocusRocket"); return (k?.GetValue("DisplayVersion") as string)?[..5]; } }
    static string OnDisk => File.Exists(Path.Combine(Folder, "FocusRocket.dll")) ? FileVersionInfo.GetVersionInfo(Path.Combine(Folder, "FocusRocket.dll")).FileVersion![..5] : "none";

    static bool Asked { get { if (Environment.GetEnvironmentVariable("FOCUS_ROCKET_REAL") is null) return false; Native.SetThreadDpiAwarenessContext(-4); Assert.Empty(Process.GetProcessesByName("FocusRocket")); return true; } }
    static string Print(string folder) => string.Join("\n", Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order().Select(f => Path.GetRelativePath(folder, f) + " " + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))));

    // ---- the hands ----

    static void Click(AutomationElement e, bool twice = false) { var r = e.Current.BoundingRectangle; int x = (int)(r.X + Math.Min(r.Width / 2, 120)), y = (int)(r.Y + r.Height / 2); Keys.Hover(x, y); Thread.Sleep(250); if (twice) Keys.DoubleClick(x, y); else Keys.Click(x, y); Thread.Sleep(250); }
    static PropertyCondition Is(AutomationProperty p, object v) => new(p, v);
    static AutomationElement? In(AutomationElement where, params Condition[] all) => where.FindFirst(TreeScope.Descendants, all.Length == 1 ? all[0] : new AndCondition(all));

    /// <summary>Opens a folder in a window of Explorer and presses a file there twice.</summary>
    void DoubleClickInExplorer(string file, bool impatient = false)
    {
        string folder = Path.GetDirectoryName(file)!, name = Path.GetFileNameWithoutExtension(file); Assert.True(Folders().Count == 0, "close the windows of Explorer first: this check touches only its own"); using (Process.Start("explorer.exe", $"/select,\"{file}\"")) { } // it scrolls to the file by itself
        var window = AppDriver.Wait(() => Folders().Select(AutomationElement.FromHandle).FirstOrDefault(w => w.Current.Name.StartsWith(Path.GetFileName(folder), StringComparison.OrdinalIgnoreCase)), "the window of Explorer", 15); IntPtr h = window.Current.NativeWindowHandle; _opened.Add(h); Native.SetWindowPos(h, 0, 0, 0, 0, 0, 0x43); Thread.Sleep(900);
        var item = AppDriver.Wait(() => window.FindAll(TreeScope.Descendants, Is(AutomationElement.ControlTypeProperty, ControlType.ListItem)).Cast<AutomationElement>().FirstOrDefault(x => x.Current.Name == name || x.Current.Name == Path.GetFileName(file)), "the file in Explorer: " + name, 15);
        if (item.TryGetCurrentPattern(ScrollItemPattern.Pattern, out var s)) ((ScrollItemPattern)s).ScrollIntoView(); Thread.Sleep(400); Click(item, true); if (impatient) { Thread.Sleep(300); Click(item, true); }
    }
    static List<IntPtr> Folders() { var res = new List<IntPtr>(); Native.EnumWindows((h, _) => { if (Native.ClassName(h) == "CabinetWClass" && Native.IsWindowVisible(h)) res.Add(h); return true; }, 0); return res; }

    /// <summary>Our installer or uninstaller, whichever is open.</summary>
    static List<AutomationElement> Ours() => [.. Process.GetProcesses().Where(p => p.ProcessName.StartsWith("FocusRocketSetup") || p.ProcessName == "Uninstall").SelectMany(p => AutomationElement.RootElement.FindAll(TreeScope.Children, new AndCondition(Is(AutomationElement.ProcessIdProperty, p.Id), Is(AutomationElement.NameProperty, "Focus Rocket"))).Cast<AutomationElement>())];
    static string? Text(string id) => Ours().Select(w => In(w, Is(AutomationElement.AutomationIdProperty, id))).FirstOrDefault(e => e is { Current.IsOffscreen: false })?.Current.Name;
    /// <summary>The installer speaks as Windows does, and the uninstaller as the program does: here it is Russian.</summary>
    static void Head(string key, params object[] v) { var want = Language.All.Select(l => l.T("setup." + key, v)).ToList(); AppDriver.Until(() => want.Contains(Text("Head") ?? ""), want[0], 40); }
    static void Press(string id) { Thread.Sleep(300); Click(AppDriver.Wait(() => Ours().Select(w => In(w, Is(AutomationElement.AutomationIdProperty, id))).FirstOrDefault(e => e is { Current: { IsOffscreen: false, IsEnabled: true } }), id, 20)); }
    static void Shot(string name) { Thread.Sleep(300); AppDriver.Shot(Ours()[0].Current.NativeWindowHandle, name); }
    static void AllClosed() => AppDriver.Until(() => Ours().Count == 0 && Process.GetProcessesByName("Uninstall").Length == 0, "the window is closed", 15);

    static void IsThere(string version)
    {
        Assert.Equal((version, version), (OnDisk, Version)); Assert.True(File.Exists(Menu)); Assert.True(File.Exists(Desktop)); Assert.True(File.Exists(Path.Combine(Folder, "Uninstall.exe"))); Assert.False(Directory.Exists(Folder + ".setup-new")); Assert.False(Directory.Exists(Folder + ".setup-old"));
    }
    static void IsGone() { Assert.False(Directory.Exists(Folder)); Assert.False(Directory.Exists(Folder + ".setup-old")); Assert.Null(Version); Assert.False(File.Exists(Menu)); Assert.False(File.Exists(Desktop)); Assert.True(File.Exists(Path.Combine(Data, "focus-rocket.db"))); }

    /// <summary>Windows Settings → Apps → Installed apps: the way the person was advised to go.</summary>
    void RemoveThroughSettings(string version)
    {
        AutomationElement? Settings() => AutomationElement.RootElement.FindFirst(TreeScope.Children, new AndCondition(Is(AutomationElement.NameProperty, "Settings"), Is(AutomationElement.ClassNameProperty, "ApplicationFrameWindow")));
        Assert.True(Settings() is null, "close the settings of Windows first: this check touches only its own window"); using (Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true })) { }
        var window = AppDriver.Wait(Settings, "the settings of Windows", 20); _opened.Add(window.Current.NativeWindowHandle); Thread.Sleep(2500);
        var search = AppDriver.Wait(() => window.FindAll(TreeScope.Descendants, Is(AutomationElement.ControlTypeProperty, ControlType.Edit)).Cast<AutomationElement>().FirstOrDefault(e => e.Current.Name == "Search" || e.Current.Name.Contains("Search apps", StringComparison.OrdinalIgnoreCase)), "the search among the programs", 20); Click(search); Keys.Type("Focus Rocket"); Thread.Sleep(1800);
        var row = AppDriver.Wait(() => window.FindAll(TreeScope.Descendants, Is(AutomationElement.ControlTypeProperty, ControlType.Group)).Cast<AutomationElement>().Where(g => g.Current.Name.StartsWith("Focus Rocket, " + version) && !g.Current.IsOffscreen).ToList() is { Count: 1 } one ? one[0] : null, "one program with this name and version", 15); var more = AppDriver.Wait(() => In(row, Is(AutomationElement.NameProperty, "More options")) ?? TreeWalker.ControlViewWalker.GetNextSibling(row), "More options", 5); Click(more); Thread.Sleep(900);
        // The menu and the question of Windows live in the same window as the page. The button in the question is the one that was not there before
        List<AutomationElement> Buttons() => [.. window.FindAll(TreeScope.Descendants, Is(AutomationElement.NameProperty, "Uninstall")).Cast<AutomationElement>().Concat(AutomationElement.RootElement.FindAll(TreeScope.Children, System.Windows.Automation.Condition.TrueCondition).Cast<AutomationElement>().Where(w => w.Current.ClassName is "Xaml_WindowedPopupClass" or "Windows.UI.Core.CoreWindow").SelectMany(w => w.FindAll(TreeScope.Descendants, Is(AutomationElement.NameProperty, "Uninstall")).Cast<AutomationElement>())).Where(e => !e.Current.BoundingRectangle.IsEmpty && !e.Current.IsOffscreen)];
        var log = new List<string>(); void Note(string when) { log.Add(when + ": " + string.Join(" | ", Buttons().Select(e => $"{e.Current.ControlType.ProgrammaticName} {e.Current.ClassName} {e.Current.AutomationId} {e.Current.IsEnabled} {e.Current.BoundingRectangle}"))); File.WriteAllLines(Path.Combine(AppDriver.Shots, "real-settings.txt"), log); }
        // This menu does not take the presses a program makes with the mouse, so it is pressed as a screen reader does it
        static void Invoke(AutomationElement e) => ((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Note("menu"); Invoke(AppDriver.Wait(() => Buttons().FirstOrDefault(e => e.Current.ControlType == ControlType.MenuItem), "Uninstall in the menu", 10)); Thread.Sleep(1200); Note("question"); if (Ours().Count == 0) Invoke(AppDriver.Wait(() => Buttons().FirstOrDefault(e => e.Current.IsEnabled && e.Current.ControlType == ControlType.Button), "Uninstall in the question", 10)); Thread.Sleep(1500); Note("after");
    }

    // ---- the steps ----

    [Fact] public void Step_1_the_old_version_goes_away_through_the_settings_of_Windows()
    {
        if (!Asked) return; string data = Print(Data); string version = Version!; IsThere(version); RemoveThroughSettings(version); Head("remove"); Shot("real-1"); Press("Yes"); Head("removed"); Press("Yes"); AllClosed(); IsGone(); Assert.Equal(data, Print(Data));
    }

    [Fact] public void Step_2_the_new_version_is_installed_with_a_double_click()
    {
        if (!Asked) return; string data = Print(Data); DoubleClickInExplorer(Setup, impatient: true); Head("ready"); Thread.Sleep(2500); Assert.Single(Ours()); /* pressed twice, opened once */ Assert.Equal(Folder, Text("Folder")); Assert.Contains(Language.All, l => Text("Text")!.EndsWith(l.T("setup.dataFound"))); Shot("real-2");
        Press("Yes"); Head("done"); Assert.Contains(Language.All, l => Text("Text") == l.T("setup.doneUpdate", New)); /* the extension is in Chrome already */ Shot("real-3"); Press("No"); AllClosed(); IsThere(New); Assert.Equal(data, Print(Data));
    }

    [Fact] public void Step_3_it_is_removed_with_a_double_click_in_its_own_folder()
    {
        if (!Asked) return; string data = Print(Data); DoubleClickInExplorer(Path.Combine(Folder, "Uninstall.exe")); Head("remove"); Press("Yes"); Head("removed"); Shot("real-4"); Press("Yes"); AllClosed(); IsGone(); Assert.Equal(data, Print(Data));
    }

    [Fact] public void Step_4_it_updates_a_previous_version()
    {
        if (!Asked) return; string data = Print(Data); using (var p = Process.Start("explorer.exe", $"\"{Path.Combine(Publish, "old", "FocusRocketSetup-1.0.0.exe")}\"")) { } AppDriver.Until(() => Text("Yes") is not null || Ours().Count > 0, "the installer of 1.0.0", 30); Thread.Sleep(1500); Press("Yes"); AppDriver.Until(() => Version == "1.0.0" && OnDisk == "1.0.0", "1.0.0 is installed", 60); Thread.Sleep(1500); Press("No"); AllClosed(); IsThere("1.0.0");
        DoubleClickInExplorer(Setup); Head("update", New); Shot("real-5"); Press("Yes"); Head("done"); Press("No"); AllClosed(); IsThere(New); Assert.Equal(data, Print(Data));
    }

    /// <summary>Started from an app that has its own copies of the system folders, as this check is, the installer asks Explorer to open it once more. Otherwise the program would exist only for that app.</summary>
    [Fact] public void Step_0_from_inside_another_app_it_opens_outside()
    {
        if (!Asked) return; using (var where = Process.Start(new ProcessStartInfo(Setup, "--where") { UseShellExecute = false })!) { where.WaitForExit(); if (where.ExitCode != 3) return; /* this check itself was started from an ordinary place */ }
        using var p = Process.Start(new ProcessStartInfo(Setup) { UseShellExecute = false })!; Assert.True(p.WaitForExit(15000)); Assert.Equal(0, p.ExitCode); AppDriver.Until(() => Ours().Count == 1, "Explorer has opened it", 30); var other = Process.GetProcessById(Ours()[0].Current.ProcessId); Assert.NotEqual(p.Id, other.Id); Shot("real-0"); Press("No"); AllClosed();
    }

    [Fact] public void Step_5_it_is_removed_through_the_settings_of_Windows() { if (!Asked) return; string data = Print(Data); RemoveThroughSettings(New); Head("remove"); Press("Yes"); Head("removed"); Press("Yes"); AllClosed(); IsGone(); Assert.Equal(data, Print(Data)); }
}
