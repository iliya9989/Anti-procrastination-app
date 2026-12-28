using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>Everything that can be changed: language, sound, motion, keys; the copies of the data, the journal and the progress. A change works at once.</summary>
public partial class SettingsPage : UserControl
{
    Controller _c = null!;
    Question _ask = null!;
    readonly DispatcherTimer _looking = new() { Interval = TimeSpan.FromMilliseconds(700) };
    bool _filling, _catching, _linked;

    public event Action? TourAsked, ChromeHelpAsked;
    /// <summary>The Chrome extension has just answered for the first time: its help is no longer needed.</summary>
    public event Action? Linked;
    /// <summary>The data have been replaced by a copy, or the progress starts from scratch, so every page is out of date.</summary>
    public event Action? DataReplaced;

    public SettingsPage()
    {
        InitializeComponent();
        _looking.Tick += (_, _) => Look();
        IsVisibleChanged += (_, _) => { if (IsVisible) _looking.Start(); else _looking.Stop(); };
    }

    /// <param name="ask">The dialog of the main window.</param>
    public void Connect(Controller c, Question ask)
    {
        (_c, _ask) = (c, ask);
        Languages.Chosen += _c.UseLanguage;
    }

    public void Load()
    {
        _filling = true;
        Languages.Follow();
        SoundOn.IsChecked = _c.SoundOn; Volume.Value = _c.Volume; MotionOn.IsChecked = Motion.Allowed;
        _filling = false;
        Version.Text = "Focus Rocket " + typeof(App).Assembly.GetName().Version!.ToString(3);
        MotionNote.Text = Loc.T(SystemParameters.ClientAreaAnimation ? "set.motionNote" : "set.motionWindows");
        ShowLink();
        ShowSound();
        StopCatching(Loc.T("set.keysNote"));
        var last = _c.Store.LastCopy();
        CopiesNote.Text = last is { } at ? Loc.T("set.copiesNote", Texts.When(at)) : Loc.T("set.copiesNone");
        long lines = _c.Store.JournalLines();
        JournalNote.Text = lines == 0 ? Loc.T("set.journalEmpty") : Loc.N("set.journalNote", (int)lines);
        ClearJournal.IsEnabled = lines > 0;
        var now = _c.Store.Contents();
        ProgressNote.Text = now.Flights == 0 ? Loc.T("set.progressNone") : Tell(now);
        ResetProgress.IsEnabled = now.Flights > 0;
    }

    // ---- the Chrome extension ----

    void ShowLink() { _linked = _c.Chrome.Connected; ChromeNote.Text = Loc.T(_linked ? "set.linked" : "set.unlinked"); ChromeNote.Foreground = (System.Windows.Media.Brush)FindResource(_linked ? "Allow" : "Gold"); }
    internal void Look() { bool before = _linked; ShowLink(); if (_linked && !before) Linked?.Invoke(); }
    void OnChrome(object s, RoutedEventArgs e) => ChromeHelpAsked?.Invoke();

    // ---- sound and motion ----

    void ShowSound()
    {
        VolumeText.Text = Loc.T("set.percent", _c.Volume);
        Volume.IsEnabled = Listen.IsEnabled = _c.SoundOn;
        VolumeText.Opacity = _c.SoundOn ? 1 : .45;
    }

    void OnSound(object s, RoutedEventArgs e) { _c.SetSound(SoundOn.IsChecked == true, _c.Volume); ShowSound(); }
    void OnVolume(object s, RoutedPropertyChangedEventArgs<double> e) { if (_filling || _c is null) return; _c.SetSound(true, (int)Math.Round(Volume.Value)); ShowSound(); }
    void OnListen(object s, RoutedEventArgs e) => _c.Sounds.Play(Signal.Warning);
    void OnMotion(object s, RoutedEventArgs e) => _c.SetMotion(MotionOn.IsChecked == true);

    // ---- keys ----

    void OnKeys(object s, RoutedEventArgs e)
    {
        if (_catching) return;
        _catching = true;
        KeysButton.Content = Loc.T("set.press");
        KeysNote.Text = Loc.T("set.pressNote");
        KeysButton.Focus();
    }

    void OnKeysLeft(object s, RoutedEventArgs e) { if (_catching) StopCatching(Loc.T("set.keysNote")); }

    void StopCatching(string note)
    {
        _catching = false;
        KeysButton.Content = _c.Keys.Name;
        KeysNote.Text = note;
        KeysUsual.Visibility = _c.Keys == Hotkey.Usual ? Visibility.Collapsed : Visibility.Visible;
    }

    void OnUsualKeys(object s, RoutedEventArgs e) => Choose(Hotkey.Usual);

    void OnAnyKey(object s, KeyEventArgs e)
    {
        if (!_catching) return;
        e.Handled = true;
        Catch(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);
    }

    internal void Catch(Key key, ModifierKeys held)
    {
        if (key == Key.Escape) { StopCatching(Loc.T("set.keysNote")); return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None or Key.DeadCharProcessed or Key.ImeProcessed) return; // more is coming
        Choose(new((held.HasFlag(ModifierKeys.Alt) ? 1u : 0) | (held.HasFlag(ModifierKeys.Control) ? 2u : 0) | (held.HasFlag(ModifierKeys.Shift) ? 4u : 0), (uint)KeyInterop.VirtualKeyFromKey(key)));
    }

    /// <summary>Takes the keys if they can work at all and nobody else has them.</summary>
    internal void Choose(Hotkey h)
    {
        if (!h.Fits) { KeysNote.Text = Loc.T("set.needCtrl"); return; }
        if (h != _c.Keys && !h.IsFree()) { StopCatching(Loc.T("set.taken", h.Name)); return; }
        _c.SetKeys(h);
        StopCatching(Loc.T("set.keysNote"));
    }

    // ---- copies and journal ----

    void OnFolder(object s, RoutedEventArgs e) { if (!_c.Mute) Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_c.Store.Copies}\""))?.Dispose(); }

    void OnTake(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = Loc.T("set.takeTitle"), Filter = Loc.T("set.takeFilter") + " (*.db)|*.db", InitialDirectory = _c.Store.Copies };
        if (d.ShowDialog(Window.GetWindow(this)) == true) Offer(d.FileName);
    }

    /// <summary>Says what is in the copy and what will be lost, and replaces the data only after a yes.</summary>
    internal void Offer(string file)
    {
        if (_c.Store.Look(file) is not { } copy) { _ask(Loc.T("set.badTitle"), Loc.T("set.badText"), Loc.T("common.close"), "", _ => { }); return; }
        static string All(Contents x) => Loc.T("set.contents", Loc.N("set.lists", x.Lists), Loc.N("set.flights", x.Flights), Texts.Points(x.Points));
        _ask(Loc.T("set.takeAsk"), Loc.T("set.takeText", All(copy), All(_c.Store.Contents())), Loc.T("set.takeYes"), Loc.T("common.cancel"), yes =>
        {
            if (yes is null) return;
            _c.TakeCopy(file);
            DataReplaced?.Invoke();
        });
    }

    static string Tell(Contents x) => Loc.T("set.progressNote", Loc.N("set.flights", x.Flights), Texts.Points(x.Points));

    void OnClear(object s, RoutedEventArgs e) =>
        _ask(Loc.T("set.clearTitle"), Loc.T("set.clearText"), Loc.T("set.clear"), Loc.T("common.cancel"), yes => { if (yes is null) return; _c.Store.ClearJournal(); Load(); });

    void OnTour(object s, RoutedEventArgs e) => TourAsked?.Invoke();

    /// <summary>Nothing brings it back at once, so the person is asked twice.</summary>
    void OnReset(object s, RoutedEventArgs e) =>
        _ask(Loc.T("set.resetAsk"), Loc.T("set.resetText"), Loc.T("set.resetYes"), Loc.T("common.cancel"), yes =>
        {
            if (yes is null) return;
            _ask(Loc.T("set.resetSure"), Loc.T("set.resetSureText", Tell(_c.Store.Contents())), Loc.T("set.resetLast"), Loc.T("common.cancel"), sure =>
            {
                if (sure is null) return;
                if (_c.ResetProgress()) DataReplaced?.Invoke(); else _ask(Loc.T("set.resetBad"), Loc.T("set.resetBadText"), Loc.T("common.close"), "", _ => { });
            }, Risk.LastChance);
        }, Risk.Loss);
}
