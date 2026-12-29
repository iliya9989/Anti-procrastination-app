using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;
using Canvas = System.Windows.Controls.Canvas;

namespace FocusRocket.App.Ui;

/// <summary>How much the answer «yes» takes away.</summary>
public enum Risk
{
    None,
    /// <summary>Something will be gone: the button is red, and Enter means «no».</summary>
    Loss,
    /// <summary>The second question about the same. The buttons change places, so a double click cannot answer both.</summary>
    LastChance,
}

public delegate void Question(string title, string text, string yes, string no, Action<string?> answer, Risk risk = Risk.None);

/// <summary>The space with the rocket: planning a flight, the check before it and its result. The lists are in MainWindow.Lists.cs.</summary>
public partial class MainWindow : Window
{
    /// <summary>A window found before the start and what to do with it.</summary>
    sealed class ExtraWindow(Finding finding) : INotifyPropertyChanged
    {
        static int _number;
        bool _keep;
        public Finding Finding { get; } = finding;
        /// <summary>The two buttons of one row. A name of their own, because buttons of two rows in one group would switch each other forever.</summary>
        public string Group { get; } = "extra" + Interlocked.Increment(ref _number);
        public string Key => Finding.Violator.Key;
        public string Name => Finding.Violator.Name;
        public string Why => Finding.Violator.Blocked ? Loc.T("why.blockedShort") : Finding.Violator.OnStop ? Loc.T("why.stopShort") : Finding.Violator.Why;
        public Visibility KeepVisible => Finding.Add is null ? Visibility.Collapsed : Visibility.Visible;
        public bool Keep { get => _keep; set { if (_keep == value) return; _keep = value; PropertyChanged?.Invoke(this, new(null)); Changed?.Invoke(); } }
        public bool Hide { get => !_keep; set => Keep = !value; }
        public event PropertyChangedEventHandler? PropertyChanged;
        public event Action? Changed;
        public override string ToString() => Name;
    }

    readonly Controller _c;
    readonly DispatcherTimer _checking = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly List<ExtraWindow> _extra = [];
    /// <summary>What was permitted during the flight. A class and not a record: see RuleItem.</summary>
    sealed class PermitItem(Rule rule) { public Rule Rule { get; } = rule; public string Title => Rule.Title; public override string ToString() => Title; }

    List<Rule> _permits = [];
    FlightResult? _result;
    int _rounds = 4, _tries;
    double _points; // where the rocket is in the picture
    bool _own, _ready, _switching, _saves;
    (Size Full, Size Given)? _shrunk; // the window had to shrink for a small screen: the size it had before and the size it got
    Action<string?>? _answer;

    /// <summary>The take-off animation is over and the flight has begun.</summary>
    public event Action? TakenOff;

    public MainWindow(Controller c)
    {
        InitializeComponent();
        _c = c;
        SourceInitialized += (_, _) =>
        {
            IntPtr h = new WindowInteropHelper(this).Handle;
            int on = 1; // a dark title
            Native.DwmSetInt(h, 20, ref on, 4);
            PaintTitle();
            if (Native.Place(_c.Store.Setting("main")) is { } p) Native.SetWindowPos(h, 0, p.X, p.Y, 0, 0, 0x1 | 0x4 | 0x10);
            Fit();
        };
        Closing += (_, _) => { Rename(); RememberPlace(); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnScreens;
        Closed += (_, _) => Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnScreens;
        HomePage.SizeChanged += (_, _) => { PlaceGoal(); FitTitle(); PlaceHints(); };
        Dock.SizeChanged += (_, _) => Space.Panel = Dock.ActualHeight + Dock.Margin.Bottom;
        Space.Arranged += PlaceHints;
        Closed += (_, _) => Space.Arranged -= PlaceHints;
        _checking.Tick += (_, _) => RefreshCheck();
        SettingsPage.Connect(c, Ask);
        SettingsPage.DataReplaced += OnDataReplaced;
        SettingsPage.TourAsked += Tour.Begin;
        SettingsPage.ChromeHelpAsked += () => OnChromeHelp(this, new());
        SettingsPage.Linked += CloseHelp;
        Tour.Connect(TourSteps());
        Tour.LanguageChosen += c.UseLanguage;
        Tour.Over += () => _c.Store.SetSetting("tour", "done");
        Loc.Changed += Translate;
        Closed += (_, _) => Loc.Changed -= Translate;
        BuildIcons();
        RecallPlan();
        _ready = true;
        LoadSubjects();
        ShowHome();
        Space.Fresh = c.Store.News; // a new version knows more achievements, and the flights so far may have earned some
        // Those who have already flown know everything, even if they have never seen it
        if (c.Store.Setting("tour") != "done" && c.Store.FlightCount() == 0 && c.Unfinished() is null) Tour.Begin();
    }

    // A screen was plugged in or out, and the one that is left may be smaller
    void OnScreens(object? s, EventArgs e) => Dispatcher.BeginInvoke(async () => { await Task.Delay(600); if (IsVisible && _c.Flight is null) Fit(); });

    /// <summary>On the laptop's own screen the whole window has to fit above the taskbar. Otherwise it keeps the size the person gave it.</summary>
    void Fit()
    {
        IntPtr h = new WindowInteropHelper(this).Handle;
        if (h == 0 || WindowState != WindowState.Normal) return;
        IntPtr monitor = Native.MonitorFromWindow(h, 2);
        var work = Native.WorkArea(monitor);
        double k = Native.ScaleOf(monitor);
        var now = ActualWidth > 0 ? new Size(ActualWidth, ActualHeight) : new Size(Width, Height);
        // A window that was shrunk gets its size back when there is room again, unless the person has chosen another size since then
        var want = _shrunk is { } s && Math.Abs(s.Given.Width - now.Width) < 2 && Math.Abs(s.Given.Height - now.Height) < 2 ? s.Full : now;
        Width = Math.Max(MinWidth, Math.Min(want.Width, work.Width / k)); Height = Math.Max(MinHeight, Math.Min(want.Height, work.Height / k));
        _shrunk = Width < want.Width || Height < want.Height ? (want, new(Width, Height)) : null;
        Native.GetWindowRect(h, out var r);
        int x = Math.Max(work.Left, Math.Min(r.Left, work.Right - r.Width)), y = Math.Max(work.Top, Math.Min(r.Top, work.Bottom - r.Height));
        Native.SetWindowPos(h, 0, x, y, 0, 0, 0x1 | 0x4 | 0x10);
    }

    public void RememberPlace() { IntPtr h = new WindowInteropHelper(this).Handle; if (h != 0 && WindowState == WindowState.Normal && Native.GetWindowRect(h, out var r)) _c.Store.SetSetting("main", $"{r.Left},{r.Top}"); }

    // ---- language ----

    /// <summary>The texts in XAML change by themselves, here are those that are put together in the code.</summary>
    void Translate()
    {
        static bool On(UIElement page) => page.Visibility == Visibility.Visible;
        if (On(HomePage)) ShowHome();
        if (On(ListsPage)) LoadLists();
        if (On(AwardsPage)) AwardsPage.Load(_c.Store);
        if (On(StatsPage)) StatsPage.Load(_c.Store);
        if (On(SettingsPage)) SettingsPage.Load();
        if (On(ResultPage) && _result is not null) FillResult(_result);
        if (On(Tour)) Tour.Refresh();
        foreach (FrameworkElement b in IconChoice.Children) b.ToolTip = Loc.T("icon." + (string)b.Tag);
    }

    /// <summary>Another set of lists and flights: everything is read anew.</summary>
    void OnDataReplaced()
    {
        _tab = null; _named = null;
        _ready = false; RecallPlan(); _ready = true;
        SubjectBox.SelectedItem = null; LoadSubjects();
        SetScene(_c.Store.Points(), null);
        SettingsPage.Load();
    }

    // ---- home ----

    bool Pomodoro => PomodoroMode.IsChecked == true;
    int Minutes => Pomodoro ? _rounds * Flight.RoundMinutes : _own ? Math.Clamp(int.TryParse(OwnBox.Text, out int m) ? m : 10, 10, 240) : Min25.IsChecked == true ? 25 : Min90.IsChecked == true ? 90 : 50;
    Subject? Chosen => SubjectBox.SelectedItem as Subject;

    /// <summary>The same plan as the last time.</summary>
    void RecallPlan()
    {
        if (int.TryParse(_c.Store.Setting("rounds"), out int r)) _rounds = Math.Clamp(r, 1, Flight.MaxRounds);
        if (int.TryParse(_c.Store.Setting("minutes"), out int m))
        {
            var button = m switch { 25 => Min25, 50 => Min50, 90 => Min90, _ => null };
            if (button is not null) button.IsChecked = true;
            else { _own = true; Min50.IsChecked = false; OwnBox.Text = m.ToString(); }
        }
        if (_c.Store.Setting("mode") == "pomodoro") PomodoroMode.IsChecked = true;
    }

    void RememberPlan()
    {
        _c.Store.SetSetting("mode", Pomodoro ? "pomodoro" : "plain");
        if (Pomodoro) _c.Store.SetSetting("rounds", _rounds.ToString()); else _c.Store.SetSetting("minutes", Minutes.ToString());
    }

    void LoadSubjects()
    {
        long? keep = Chosen?.Id ?? (long.TryParse(_c.Store.Setting("subject"), out long s) ? s : null);
        var all = _c.Store.Subjects();
        SubjectBox.ItemsSource = all;
        SubjectBox.SelectedItem = all.Find(x => x.Id == keep) ?? all.FirstOrDefault();
    }

    void Show(UIElement page)
    {
        if (page != HomePage && _past is not null) { _past = null; SetScene(_points, null); } // the other pages have the colours of the place where the rocket is
        foreach (var (p, tab) in Pages) p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        Hints.Visibility = HomePage.Visibility;
        _switching = true; (Pages.First(x => x.Page == page).Tab ?? NavFlight).IsChecked = true; _switching = false;
    }

    /// <summary>Every page and its button above. The result of a flight has none, it belongs to the flights.</summary>
    (UIElement Page, RadioButton? Tab)[] Pages => [(HomePage, NavFlight), (ResultPage, null), (ListsPage, NavLists), (AwardsPage, NavAwards), (StatsPage, NavStats), (SettingsPage, NavSettings)];

    void ShowHome()
    {
        if (ResultPage.Visibility == Visibility.Visible) Space.Fresh = Space.Fresh; // under the result they could hardly be seen, so now they sparkle once more
        _past = null;
        Show(HomePage);
        Dock.Visibility = Nav.Visibility = Goal.Visibility = Visibility.Visible;
        Caption();
        RefreshPlan();
    }

    /// <summary>The words over the picture: where the rocket is, or which way was flown here and when.</summary>
    void Caption()
    {
        double points = _c.Store.Points(); int here = Legs.At(points).Leg, leg = _past ?? here;
        var at = Route.At(points);
        if (_past is null)
        {
            WayTitle.Text = at.Next is null ? Loc.T("home.wayDone") : Loc.T("home.way", at.Next.To);
            WayKm.Text = Loc.T("home.km", Texts.Distance(at.Km));
            WayLeft.Text = at.Next is null ? Loc.T("home.total", Texts.Points(points)) : Loc.T("home.left", at.Next.Of, Texts.Duration(at.PointsLeft));
        }
        else
        {
            var goal = Legs.Goal(leg);
            WayTitle.Text = Legs.Name(leg);
            WayKm.Text = _c.Store.Awards().Find(a => a.Code == goal.Key) is { } reached ? Loc.T("home.flown", Texts.Day(reached.At)) : Loc.T("home.km", Texts.Round(goal.Km));
        }
        WayLeft.Visibility = _past is null ? Visibility.Visible : Visibility.Collapsed; ToRocket.Visibility = _past is null ? Visibility.Collapsed : Visibility.Visible;
        Pager.Visibility = here > 0 ? Visibility.Visible : Visibility.Collapsed;
        Earlier.IsEnabled = leg > 0; Later.IsEnabled = leg < here;
        Earlier.ToolTip = leg > 0 ? Loc.T("home.earlier") + "\n" + Legs.Name(leg - 1) : null; Later.ToolTip = leg < here ? Loc.T("home.later") + "\n" + Legs.Name(leg + 1) : Loc.T("home.noFurther");
        FitTitle();
    }

    /// <summary>The leg the person looks back at. Null: the one where the rocket is.</summary>
    int? _past;

    /// <summary>One screen back or forward, but never further than the rocket has flown: what is ahead stays a surprise.</summary>
    void OnPage(object s, RoutedEventArgs e)
    {
        int here = Legs.At(_c.Store.Points()).Leg, leg = Math.Clamp((_past ?? here) + (s == Later ? 1 : -1), 0, here);
        _past = leg < here ? leg : null;
        Caption();
        RefreshPlan();
        Space.Fresh = Space.Fresh; // a part of what the last flight has brought may stand here
    }

    void OnToRocket(object s, RoutedEventArgs e) { if (_past is not null) ShowHome(); }

    /// <summary>The names of far places are long, and the title may not lie over the place itself.</summary>
    void FitTitle()
    {
        const double full = 50, smallest = 28, margin = 28;
        Pager.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); double left = margin + Pager.DesiredSize.Width;
        double Wide(double size) { WayTitle.FontSize = size; WayTitle.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); return WayTitle.DesiredSize.Width; }
        double room = Space.GoalLeft - left - 10, wide = Wide(full);
        if (room > 0 && wide > room) wide = Wide(Math.Max(smallest, Math.Floor(full * room / wide)));
        Space.Title = left + wide;
    }

    void SetScene(double points, double? planned)
    {
        _points = points;
        var (here, position) = Legs.At(points); int leg = _past ?? here;
        var goal = Legs.Goal(leg);
        Skin.Use(leg);
        PaintTitle();
        Space.Leg = leg; Space.Position = _past is null ? position : null; Space.Ghost = planned is { } after ? Legs.Ghost(leg, after) : position; Space.Marks = Legs.Marks(leg, points);
        Space.Earned = [.. Route.Passed(points), .. _c.Store.Awards().Where(a => Legs.At(a.Points).Leg == leg).Select(a => a.Code)]; // every scene keeps what was earned there
        GoalName.Text = goal.Name; GoalKm.Text = goal.Key == "moon" ? Loc.T("home.moonKm") : Texts.Round(goal.Km);
        PlaceHints();
    }

    /// <summary>The title of the window has the colour of the space under it.</summary>
    void PaintTitle()
    {
        if (new WindowInteropHelper(this).Handle is not (var h and not 0)) return;
        var c = ((SolidColorBrush)FindResource("Space")).Color;
        int colour = c.B << 16 | c.G << 8 | c.R;
        Native.DwmSetInt(h, 35, ref colour, 4);
    }

    /// <summary>The circles and the things are a part of the picture, so over each of them stands something the mouse can feel.</summary>
    void PlaceHints()
    {
        const double size = Signs.Radius * 8 + 4;
        Hints.Children.Clear();
        foreach (var m in Space.Marks)
        {
            string text = m.Open ? Loc.T("home.open", m.Name, Texts.Round(Route.At(m.Points).Km)) + "\n" + Loc.T("fact." + m.Key) : Loc.T("home.closed", Texts.Duration(m.Points - _points));
            var hint = new Border { Width = size, Height = size, CornerRadius = new(size / 2), Background = Brushes.Transparent, ToolTip = text, Tag = m };
            ToolTipService.SetInitialShowDelay(hint, 150);
            var at = Space.PointOf(m.Position);
            Canvas.SetLeft(hint, at.X - size / 2); Canvas.SetTop(hint, at.Y - size / 2);
            Hints.Children.Add(hint);
        }
        foreach (var (tip, middle, room) in Space.Standing())
        {
            var hint = new Border { Width = room.Width, Height = room.Height, Background = Brushes.Transparent, ToolTip = tip() };
            hint.ToolTipOpening += (_, _) => hint.ToolTip = tip();
            ToolTipService.SetInitialShowDelay(hint, 150);
            Canvas.SetLeft(hint, middle.X - room.Width / 2); Canvas.SetTop(hint, middle.Y - room.Height / 2);
            Hints.Children.Insert(0, hint); // the checkpoints are more important
        }
    }

    void PlaceGoal() { Canvas.SetLeft(Goal, HomePage.ActualWidth * .815 - Goal.Width / 2); Canvas.SetTop(Goal, Math.Max(0, ActualHeight * .47 - 66)); }

    void RefreshPlan()
    {
        if (!_ready) return;
        double points = _c.Store.Points();
        long flown = _c.Store.FlightCount(); int trials = _c.Store.TrialFlights;
        PlanText.Inlines.Clear();
        PlanText.Inlines.Add(new Run((Pomodoro && _rounds > 1 ? Loc.N("plan.pomodoro", _rounds) : Loc.N("plan.pauses", Flight.PausesFor(Minutes))) + " ") { FontWeight = FontWeights.ExtraBold, Foreground = (Brush)FindResource("Light") });
        if (Pomodoro && _rounds > 1) PlanText.Inlines.Add(Loc.T("plan.roundPause") + " " + Loc.T("plan.whole", Texts.Duration(Flight.WholePomodoro(_rounds))) + " ");
        PlanText.Inlines.Add(Route.Forecast(points, Minutes));
        if (flown < trials) PlanText.Inlines.Add(new Run(" " + Loc.T("plan.trial", flown + 1, trials)) { Foreground = (Brush)FindResource("Gold") });
        SetScene(points, points + Minutes);

        MinutesPanel.Visibility = Pomodoro ? Visibility.Collapsed : Visibility.Visible; RoundsPanel.Visibility = Pomodoro ? Visibility.Visible : Visibility.Collapsed;
        RoundsText.Text = Loc.N("home.rounds", _rounds); Fewer.IsEnabled = _rounds > 1; More.IsEnabled = _rounds < Flight.MaxRounds;
        OwnFace.Background = _own ? (Brush)FindResource("Gold") : Brushes.Transparent;
        OwnColour.Foreground = (Brush)FindResource(_own ? "Ink" : "Light");
        TextElement.SetForeground(OwnFace, OwnColour.Foreground);
        StartButton.IsEnabled = Chosen is not null;
    }

    void OnPlanChanged(object s, RoutedEventArgs e) { if (_ready && Chosen is { } c) _c.Store.SetSetting("subject", c.Id.ToString()); RefreshPlan(); }
    void OnMode(object s, RoutedEventArgs e) => RefreshPlan();
    void OnRounds(object s, RoutedEventArgs e) { _rounds = Math.Clamp(_rounds + (s == More ? 1 : -1), 1, Flight.MaxRounds); RefreshPlan(); }
    void OnMinutes(object s, RoutedEventArgs e) { _own = false; RefreshPlan(); }
    void OnOwn(object s, RoutedEventArgs e) { if (_own) return; _own = true; Min25.IsChecked = Min50.IsChecked = Min90.IsChecked = false; RefreshPlan(); }
    void OnOwnLeft(object s, RoutedEventArgs e) { if (_own) OwnBox.Text = Math.Clamp(int.TryParse(OwnBox.Text, out int m) ? m : 10, 10, 240).ToString(); }

    void OnNavigate(object s, RoutedEventArgs e)
    {
        if (!_ready || _switching) return;
        if (s == NavLists) { ShowLists(); if (Tour.Now == "lists") Tour.Next(); return; } // the person has pressed what the arrow points at
        LeaveLists();
        if (s == NavAwards) { Show(AwardsPage); AwardsPage.Load(_c.Store); }
        else if (s == NavStats) { Show(StatsPage); StatsPage.Open(_c.Store); }
        else if (s == NavSettings) { Show(SettingsPage); SettingsPage.Load(); }
        else { LoadSubjects(); ShowHome(); }
    }

    /// <summary>The list that was open in the editor is the one to fly with.</summary>
    void LeaveLists()
    {
        if (ListsPage.Visibility != Visibility.Visible) return;
        Rename();
        if (Current is { } c) { SubjectBox.SelectedItem = null; _c.Store.SetSetting("subject", c.Id.ToString()); }
    }

    // ---- check before the start ----

    async void OnStart(object s, RoutedEventArgs e)
    {
        Tour.Finish(); // its last arrow points at this very button
        OnToRocket(s, e); // it takes off from the place where it is
        StartButton.IsEnabled = false;
        Keyboard.ClearFocus();
        _extra.Clear(); ExtraList.ItemsSource = null;
        _c.Chrome.Watch(true);
        bool trial = _c.Store.IsTrial;
        CheckTrial.Text = trial ? Loc.T("check.trial") : "";
        CheckTrial.Visibility = trial ? Visibility.Visible : Visibility.Collapsed;
        await Task.Delay(200); // Chrome answers in a moment, and until then its windows look unknown
        StartButton.IsEnabled = true;
        if (!HomePage.IsVisible) { _c.Chrome.Watch(false); return; } // the person has already gone to another page
        _saves = _c.Store.CanSave(); _tries = 0;
        RefreshCheck();
        CheckShade.Visibility = Visibility.Visible;
        _checking.Start();
        FlyButton.Focus();
    }

    void RefreshCheck()
    {
        if (Chosen is not { } subject) return;
        var rules = _c.Store.Rules(subject.Id);
        CheckList.Text = !rules.Exists(r => r.Rule.Allow) ? Loc.T("check.emptyList", subject.Name) : Loc.T("check.list", subject.Name, Apps(rules.Count(r => r.Rule.Allow && r.Rule.Kind == RuleKind.App)), Sites(rules.Count(r => r.Rule.Allow && r.Rule.Kind != RuleKind.App)));
        CheckIcon.Icon = subject.Icon;
        bool linked = _c.Chrome.Connected;
        CheckChrome.Text = Loc.T(linked ? "check.linked" : "check.unlinked");
        ChromeMark.Fill = (Brush)FindResource(linked ? "Teal" : "Gold"); ChromeMark.Data = Geometry.Parse(linked ? Tick : Alarm);
        ChromeHelp.Visibility = linked ? Visibility.Collapsed : Visibility.Visible;
        if (linked) CloseHelp();

        if (!_saves && ++_tries % 5 == 0) _saves = _c.Store.CanSave(); // perhaps there is room on the disk again
        CheckSave.Text = Loc.T(_saves ? "check.saves" : "check.notSaved");
        SaveMark.Fill = (Brush)FindResource(_saves ? "Teal" : "Gold"); SaveMark.Data = Geometry.Parse(_saves ? Tick : Alarm);
        FlyButton.IsEnabled = _saves;

        var found = _c.LookBeforeStart(subject.Id).Findings;
        bool same = found.Select(f => f.Violator.Key).ToHashSet().SetEquals(_extra.Select(x => x.Key));
        if (!same)
        {
            var keep = _extra.Where(x => x.Keep).Select(x => x.Key).ToHashSet();
            _extra.Clear();
            foreach (var f in found) { var x = new ExtraWindow(f) { Keep = keep.Contains(f.Violator.Key) }; x.Changed += SetFlyText; _extra.Add(x); }
            ExtraList.ItemsSource = _extra.ToList();
        }
        ExtraBox.Visibility = _extra.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SetFlyText();
    }

    // The marks of the check and of the cards, in whole pixels
    internal const string Tick = "M1,5h2v2h-2z M3,7h2v2h-2z M5,5h2v2h-2z M7,3h2v2h-2z M9,1h2v2h-2z", Cross = "M1,1h2v2h-2z M3,3h2v2h-2z M5,5h2v2h-2z M7,7h2v2h-2z M9,9h2v2h-2z M9,1h2v2h-2z M7,3h2v2h-2z M3,7h2v2h-2z M1,9h2v2h-2z", Alarm = "M4,0h3v7h-3z M4,8h3v3h-3z";
    static string Apps(int n) => Loc.N("count.apps", n);
    static string Sites(int n) => Loc.N("count.sites", n);
    void SetFlyText() => FlyButton.Content = Loc.T(_extra.Exists(x => !x.Keep) ? "check.hideAndFly" : "check.fly");
    void OnCheckCancel(object s, RoutedEventArgs e) { CloseCheck(); _c.Chrome.Watch(false); }
    void CloseCheck() { _checking.Stop(); CheckShade.Visibility = Visibility.Collapsed; }

    async void OnFly(object s, RoutedEventArgs e)
    {
        if (Chosen is not { } subject) return;
        CloseCheck();
        Show(HomePage);
        var fresh = _c.LookBeforeStart(subject.Id).Findings;
        foreach (var x in _extra)
        {
            if (x.Keep && x.Finding.Add is { } rule) _c.Store.AddRule(subject.Id, rule);
            else foreach (var (w, _) in (fresh.Find(f => f.Violator.Key == x.Key) ?? x.Finding).Windows) Native.Minimise(w.Handle);
        }
        int minutes = Minutes, rounds = Pomodoro ? _rounds : 0;
        RememberPlan();
        WayTitle.Text = Loc.T("home.lift");
        _c.Sounds.Play(Signal.Launch);
        Dock.Visibility = Nav.Visibility = Goal.Visibility = Pager.Visibility = Visibility.Collapsed;
        Space.Boost();
        await Task.Delay(Motion.On ? 2300 : 300);
        _c.Start(subject, minutes, rounds);
        TakenOff?.Invoke();
    }

    // ---- result ----

    public void ShowResult(FlightResult r)
    {
        _result = r; _permits = [.. r.Permits];
        CloseCheck();
        Show(ResultPage);
        Nav.Visibility = Visibility.Visible;
        FillResult(r);
        SetScene(r.After, null);
        Space.Fresh = r.Awards.Concat(Route.Passed(r.After).Except(Route.Passed(r.Before))).ToHashSet();
        Appear();
    }

    /// <summary>
    /// Leaves the screen for the time of a flight. Windows itself hides the window and not WPF: WPF refuses to bring
    /// back a maximized window without giving it the keyboard, and Windows can do it.
    /// </summary>
    public void Vanish()
    {
        Everything.Visibility = Visibility.Collapsed; // the scene stops as well
        if (new WindowInteropHelper(this).Handle is var h and not 0) Native.ShowWindow(h, 0);
    }

    /// <summary>Comes back as large as it was, over other windows, but does not take the keyboard from the program the person is in.</summary>
    void Appear()
    {
        Everything.Visibility = Visibility.Visible;
        if (!IsVisible) { ShowActivated = false; Show(); ShowActivated = true; } // the first time: the program has just come back after a failure
        else { Fit(); Native.ShowWindow(new WindowInteropHelper(this).Handle, 8); }
        if (WindowState == WindowState.Minimized) { ShowActivated = false; WindowState = WindowState.Normal; ShowActivated = true; }
        Topmost = true; Topmost = false;
    }

    void FillResult(FlightResult r)
    {
        ResultTitle.Text = Loc.T(r.Arrived ? "result.arrived" : "result.broken");
        ResultTitle.Foreground = (Brush)FindResource(r.Arrived ? "Gold" : "Coral");
        string studied = Texts.Duration(r.Minutes);
        string reason = r.Reason switch
        {
            BreakReason.Countdown => Loc.T("reason.countdown", r.ReasonText.Length > 0 ? r.ReasonText : Loc.T("reason.window")),
            BreakReason.ExtraPause => Loc.T("reason.pause"),
            _ => Loc.T("reason.stopped"),
        };
        ResultLine.Text = r.Arrived ? Loc.T("result.arrivedLine", studied, Texts.Points(r.Gained)) : Loc.T("result.brokenLine", reason, studied, Texts.Points(r.Minutes), Texts.Points(r.Gained));
        string Km(double p) => Texts.Distance(Route.At(p).Km);
        ResultWay.Text = r.Arrived ? Loc.T("result.way", Km(r.Before), Km(r.After)) : Loc.T("result.fallback", Km(r.Before + r.Minutes), Km(r.After));
        ResultNote.Text = r.Arrived ? "" : Loc.T(_c.Store.Awards().Exists(a => a.Code == "back") ? "result.past" : "result.comeback");
        ResultNote.Visibility = r.Arrived ? Visibility.Collapsed : Visibility.Visible;
        AwardsTitle.Visibility = r.Awards.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        AwardChips.Children.Clear(); Met.Children.Clear();
        foreach (string code in r.Awards) AwardChips.Children.Add(AwardsPage.Chip(code));
        foreach (var m in Route.Meetings.Where(m => m.Points > r.Before && m.Points <= r.After)) Met.Children.Add(AwardsPage.Meet(m));
        ShowPermits();
    }

    void ShowPermits() => PermitList.ItemsSource = _permits.Select(r => new PermitItem(r)).ToList();
    void Settle(object s, Action<Rule>? put) { if (((FrameworkElement)s).DataContext is not PermitItem { Rule: var rule }) return; put?.Invoke(rule); _permits.Remove(rule); ShowPermits(); }
    void OnPermitToWhite(object s, RoutedEventArgs e) => Settle(s, r => _c.Store.AddRule(_result!.SubjectId, r));
    void OnPermitToStop(object s, RoutedEventArgs e) => Settle(s, r => _c.Store.AddRule(null, r));
    void OnPermitForget(object s, RoutedEventArgs e) => Settle(s, null);
    void OnAgain(object s, RoutedEventArgs e) { LoadSubjects(); ShowHome(); }
    void OnToStats(object s, RoutedEventArgs e) => NavStats.IsChecked = true;

    public void OfferUnfinished(FlightData d, Action goOn, Action giveUp) =>
        Ask(Loc.T("unfinished.title"), Loc.T("unfinished.text", d.SubjectName, Texts.Duration((d.Planned - d.Studied).TotalMinutes)), Loc.T("unfinished.go"), Loc.T("unfinished.stop"), yes => { if (yes is not null) goOn(); else giveUp(); });

    // ---- dialogs ----

    void Ask(string title, string text, string yes, string no, Action<string?> answer, Risk risk = Risk.None)
    {
        DialogTitle.Text = title; DialogText.Text = text; DialogYes.Content = yes; DialogNo.Content = no; _answer = answer;
        DialogNo.Visibility = no.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        DialogYes.Style = (Style)FindResource(risk == Risk.None ? "Primary" : "Remove");
        DialogButtons.Children.Remove(DialogNo); DialogButtons.Children.Insert(risk == Risk.LastChance ? 0 : 1, DialogNo);
        DialogShade.Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke((risk == Risk.None ? DialogYes : DialogNo).Focus, DispatcherPriority.Input);
    }

    void Answer(string? v) { DialogShade.Visibility = Visibility.Collapsed; var a = _answer; _answer = null; a?.Invoke(v); }
    void OnDialogYes(object s, RoutedEventArgs e) => Answer("");
    void OnDialogNo(object s, RoutedEventArgs e) => Answer(null);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Enter && NameBox.IsKeyboardFocused) { Rename(); Keyboard.ClearFocus(); e.Handled = true; }
        else if (e.Key == Key.Escape && NameBox.IsKeyboardFocused) { NameBox.Text = Current?.Name ?? ""; Keyboard.ClearFocus(); e.Handled = true; }
        else if (e.Key == Key.Escape && DialogShade.Visibility != Visibility.Visible && CheckShade.Visibility == Visibility.Visible) { OnCheckCancel(this, e); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    void CloseHelp() { if (DialogShade.Visibility == Visibility.Visible && DialogTitle.Text == Loc.T("help.title")) Answer(null); }

    void OnChromeHelp(object s, RoutedEventArgs e)
    {
        string folder = Extension.Folder(_c.Store.Folder);
        Copy("chrome://extensions");
        Explain();
        // Stays open until the extension answers, so that the steps are always at hand
        void Explain() => Ask(Loc.T("help.title"), Loc.T("help.text"), Loc.T("help.copy"), Loc.T("common.close"), yes => { if (yes is null) return; Copy(folder); Explain(); DialogYes.Content = Loc.T("help.copied"); });
        void Copy(string text) { if (!_c.Mute) try { Clipboard.SetText(text); } catch (System.Runtime.InteropServices.COMException) { } }
    }
}
