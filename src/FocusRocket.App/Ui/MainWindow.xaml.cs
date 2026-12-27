using System.ComponentModel;
using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>The space with the rocket: planning a flight, the check before it, its result and the white lists.</summary>
public partial class MainWindow : Window
{
    /// <summary>A window found before the start and what to do with it.</summary>
    sealed class ExtraWindow(Finding finding) : INotifyPropertyChanged
    {
        bool _keep;
        public Finding Finding { get; } = finding;
        public string Key => Finding.Violator.Key;
        public string Name => Finding.Violator.Name;
        public string Why => Finding.Violator.Why == AccessPolicy.OnStopList ? "В стоп-списке" : Finding.Violator.Why;
        public Visibility KeepVisible => Finding.Add is null ? Visibility.Collapsed : Visibility.Visible;
        public bool Keep { get => _keep; set { _keep = value; PropertyChanged?.Invoke(this, new(null)); Changed?.Invoke(); } }
        public bool Hide { get => !_keep; set => Keep = !value; }
        public event PropertyChangedEventHandler? PropertyChanged;
        public event Action? Changed;
    }

    const long ServiceTab = -1;
    sealed record RuleItem(long Id, Rule Rule) { public string KindName => Rule.Kind switch { RuleKind.Site => "Сайт", RuleKind.Section => "Раздел", RuleKind.Page => "Страница", RuleKind.Channel => "Канал", RuleKind.Video => "Видео", _ => "" }; }
    sealed record OpenApp(string Title, AppId App);

    const string HelpTitle = "Расширение для Chrome";
    static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(8) };
    readonly Controller _c;
    readonly DispatcherTimer _checking = new() { Interval = TimeSpan.FromMilliseconds(400) };
    readonly List<ExtraWindow> _extra = [];
    List<Rule> _permits = [];
    FlightResult? _result;
    long? _tab; // null is the stop list
    bool _own, _ready, _switching;
    Action<string?>? _answer;

    /// <summary>The take-off animation is over and the flight has begun.</summary>
    public event Action? TakenOff;

    public MainWindow(Controller c)
    {
        InitializeComponent();
        _c = c;
        SourceInitialized += (_, _) => { var h = new WindowInteropHelper(this).Handle; int on = 1, colour = 0x00190A13; Native.DwmSetInt(h, 20, ref on, 4); Native.DwmSetInt(h, 35, ref colour, 4); if (Native.Place(_c.Store.Setting("main")) is { } p) Native.SetWindowPos(h, 0, p.X, p.Y, 0, 0, 0x1 | 0x4 | 0x10); Fit(); };
        Closing += (_, _) => RememberPlace();
        HomePage.SizeChanged += (_, _) => PlaceGoal();
        _checking.Tick += (_, _) => RefreshCheck();
        RecallMinutes();
        _ready = true;
        LoadSubjects();
        ShowHome();
    }

    /// <summary>On the laptop's own screen the whole window has to fit above the taskbar.</summary>
    void Fit()
    {
        IntPtr h = new WindowInteropHelper(this).Handle;
        if (h == 0 || WindowState != WindowState.Normal) return;
        IntPtr monitor = Native.MonitorFromWindow(h, 2);
        var work = Native.WorkArea(monitor);
        double k = Native.ScaleOf(monitor);
        Width = Math.Clamp(work.Width / k, MinWidth, 1216); Height = Math.Clamp(work.Height / k, MinHeight, 800);
        Native.GetWindowRect(h, out var r);
        int x = Math.Max(work.Left, Math.Min(r.Left, work.Right - r.Width)), y = Math.Max(work.Top, Math.Min(r.Top, work.Bottom - r.Height));
        Native.SetWindowPos(h, 0, x, y, 0, 0, 0x1 | 0x4 | 0x10);
    }

    public void RememberPlace() { IntPtr h = new WindowInteropHelper(this).Handle; if (h != 0 && WindowState == WindowState.Normal && Native.GetWindowRect(h, out var r)) _c.Store.SetSetting("main", $"{r.Left},{r.Top}"); }

    // ---- home ----

    int Minutes => _own ? Math.Clamp(int.TryParse(OwnBox.Text, out int m) ? m : 10, 10, 240) : Min25.IsChecked == true ? 25 : Min90.IsChecked == true ? 90 : 50;
    Subject? Chosen => SubjectBox.SelectedItem as Subject;

    void RecallMinutes()
    {
        if (!int.TryParse(_c.Store.Setting("minutes"), out int m)) return;
        var button = m switch { 25 => Min25, 50 => Min50, 90 => Min90, _ => null };
        if (button is not null) { button.IsChecked = true; return; }
        _own = true; Min50.IsChecked = false; OwnBox.Text = m.ToString();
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
        foreach (UIElement p in new UIElement[] { HomePage, ResultPage, ListsPage }) p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        _switching = true; NavLists.IsChecked = page == ListsPage; NavFlight.IsChecked = page != ListsPage; _switching = false;
    }

    void ShowHome()
    {
        Show(HomePage);
        Dock.Visibility = Nav.Visibility = Goal.Visibility = Visibility.Visible;
        double points = _c.Store.Points();
        var at = Route.At(points);
        WayTitle.Text = at.Next is null ? "Маршрут пройден" : "На пути " + at.Next.To;
        WayKm.Text = Texts.Distance(at.Km) + " от Земли";
        WayLeft.Text = at.Next is null ? $"Всего {Texts.Points(points)} очков" : $"До {at.Next.Of} {Texts.Duration(at.PointsLeft)} учёбы";
        RefreshPlan();
    }

    /// <summary>Two scenes are drawn so far; beyond Mars the rocket waits beside it until release 0.3 brings the rest.</summary>
    static (int Leg, double Position) SceneAt(double p) => p < 60 ? (0, p / 60 * .12) : p < 210 ? (0, .12 + (p - 60) / 150 * .88) : (1, Math.Min(.97, (p - 210) / 630));

    void SetScene(double points, double? planned)
    {
        var (leg, position) = SceneAt(points);
        Space.Leg = leg; Space.Position = position;
        if (planned is not { } after) Space.Ghost = position;
        else { var (thenLeg, then) = SceneAt(after); Space.Ghost = thenLeg != leg || leg == 1 && points < 840 && after >= 840 ? 1 : then; }
        GoalName.Text = leg == 0 ? "Луна" : "Марс"; GoalKm.Text = leg == 0 ? "384 тыс. км" : "78 млн км";
    }

    void PlaceGoal() { Canvas.SetLeft(Goal, ActualWidthOf(HomePage) * .815 - 80); Canvas.SetTop(Goal, Math.Max(0, ActualHeight * .47 - 66)); }
    static double ActualWidthOf(FrameworkElement e) => e.ActualWidth;

    void RefreshPlan()
    {
        if (!_ready) return;
        double points = _c.Store.Points();
        int pauses = Flight.PausesFor(Minutes);
        long flown = _c.Store.FlightCount();
        PlanText.Inlines.Clear();
        PlanText.Inlines.Add(new Run(Texts.Count(pauses, "пауза", "паузы", "пауз") + (pauses > 1 ? ", каждая до 5 минут. " : " до 5 минут. ")) { FontWeight = FontWeights.ExtraBold, Foreground = (Brush)FindResource("Light") });
        PlanText.Inlines.Add(Route.Forecast(points, Minutes));
        if (flown < Controller.TrialFlights) PlanText.Inlines.Add(new Run($" Полёт пробный ({flown + 1} из {Controller.TrialFlights}): лишние окна его не сорвут.") { Foreground = (Brush)FindResource("Gold") });
        SetScene(points, points + Minutes);
        OwnFace.Background = _own ? (Brush)FindResource("Gold") : Brushes.Transparent;
        OwnColour.Foreground = (Brush)FindResource(_own ? "Ink" : "Light");
        TextElement.SetForeground(OwnFace, OwnColour.Foreground);
        StartButton.IsEnabled = Chosen is not null;
    }

    void OnPlanChanged(object s, RoutedEventArgs e) { if (_ready && Chosen is { } c) _c.Store.SetSetting("subject", c.Id.ToString()); RefreshPlan(); }
    void OnMinutes(object s, RoutedEventArgs e) { _own = false; RefreshPlan(); }
    void OnOwn(object s, RoutedEventArgs e) { if (_own) return; _own = true; Min25.IsChecked = Min50.IsChecked = Min90.IsChecked = false; RefreshPlan(); }
    void OnOwnLeft(object s, RoutedEventArgs e) { if (_own) OwnBox.Text = Minutes.ToString(); }

    void OnNavigate(object s, RoutedEventArgs e) { if (!_ready || _switching) return; if (s == NavLists) ShowLists(); else { LoadSubjects(); ShowHome(); } }

    // ---- check before the start ----

    async void OnStart(object s, RoutedEventArgs e)
    {
        StartButton.IsEnabled = false;
        Keyboard.ClearFocus();
        _extra.Clear(); ExtraList.ItemsSource = null;
        _c.Chrome.Watch(true);
        CheckTrial.Text = _c.Store.FlightCount() < Controller.TrialFlights ? "Полёт пробный: предупреждения будут, но лишнее окно его не сорвёт." : "";
        CheckTrial.Visibility = CheckTrial.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        await Task.Delay(200); // Chrome answers in a moment, and until then its windows look unknown
        StartButton.IsEnabled = true;
        RefreshCheck();
        CheckShade.Visibility = Visibility.Visible;
        _checking.Start();
        FlyButton.Focus();
    }

    void RefreshCheck()
    {
        if (Chosen is not { } subject) return;
        var rules = _c.Store.Rules(subject.Id);
        int apps = rules.Count(r => r.Rule.Kind == RuleKind.App);
        CheckList.Text = $"Белый список «{subject.Name}»: {Texts.Count(apps, "программа", "программы", "программ")}, {Texts.Count(rules.Count - apps, "адрес", "адреса", "адресов")}";
        bool linked = _c.Chrome.Connected;
        CheckChrome.Text = linked ? "Расширение Chrome на связи" : "Расширение Chrome не на связи. Лететь можно, но Chrome будет под запретом.";
        ChromeMark.Fill = (Brush)FindResource(linked ? "Teal" : "Gold"); ChromeMark.Data = Geometry.Parse(linked ? "M1,5h2v2h-2z M3,7h2v2h-2z M5,5h2v2h-2z M7,3h2v2h-2z M9,1h2v2h-2z" : "M4,0h3v7h-3z M4,8h3v3h-3z");
        ChromeHelp.Visibility = linked ? Visibility.Collapsed : Visibility.Visible;
        if (linked && DialogShade.Visibility == Visibility.Visible && DialogTitle.Text == HelpTitle) Answer(null);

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

    void SetFlyText() => FlyButton.Content = _extra.Exists(x => !x.Keep) ? "Свернуть и лететь" : "Лететь";
    void OnCheckCancel(object s, RoutedEventArgs e) { CloseCheck(); _c.Chrome.Watch(false); }
    void CloseCheck() { _checking.Stop(); CheckShade.Visibility = Visibility.Collapsed; }

    async void OnFly(object s, RoutedEventArgs e)
    {
        if (Chosen is not { } subject) return;
        CloseCheck();
        var fresh = _c.LookBeforeStart(subject.Id).Findings;
        foreach (var x in _extra)
        {
            if (x.Keep && x.Finding.Add is { } rule) _c.Store.AddRule(subject.Id, rule);
            else foreach (var (w, _) in (fresh.Find(f => f.Violator.Key == x.Key) ?? x.Finding).Windows) Native.Minimise(w.Handle);
        }
        int minutes = Minutes;
        _c.Store.SetSetting("minutes", minutes.ToString());
        WayTitle.Text = "Поехали!";
        Dock.Visibility = Nav.Visibility = Goal.Visibility = Visibility.Collapsed;
        Space.Boost();
        await Task.Delay(SystemParameters.ClientAreaAnimation ? 2300 : 300);
        _c.Start(subject, minutes);
        TakenOff?.Invoke();
    }

    // ---- result ----

    public void ShowResult(FlightResult r)
    {
        _result = r; _permits = [.. r.Permits];
        CloseCheck();
        Show(ResultPage);
        Nav.Visibility = Visibility.Visible;
        ResultTitle.Text = r.Arrived ? "Прибытие!" : "Полёт сорван";
        ResultTitle.Foreground = (Brush)FindResource(r.Arrived ? "Gold" : "Coral");
        string studied = Texts.Duration(r.Minutes);
        ResultLine.Text = r.Arrived ? $"Учёбы было {studied}, очков за полёт: {Texts.Points(r.Gained)}." : $"{r.Reason} Учёбы было {studied}, из {Texts.Points(r.Minutes)} очков остаётся {Texts.Points(r.Gained)}.";
        string Km(double p) => Texts.Distance(Route.At(p).Km);
        ResultWay.Text = r.Arrived ? $"{Km(r.Before)} → {Km(r.After)}" : $"Было бы {Km(r.Before + r.Minutes)}, ракета откатилась к {Km(r.After)}.";
        var passed = Route.Stops.Where(x => x.Points > r.Before && x.Points <= r.After).Select(x => x.Name).ToList();
        ResultNote.Text = passed.Count > 0 ? "Новая точка маршрута: " + string.Join(", ", passed) + "." : r.Arrived ? "" : "Прошлые полёты на месте.";
        PermitList.ItemsSource = _permits.ToList();
        SetScene(r.After, null);
        // Appears over other windows but does not take the keyboard from the program the person is in
        if (!IsVisible) { Fit(); ShowActivated = false; Show(); ShowActivated = true; }
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Topmost = true; Topmost = false;
    }

    void Settle(object s, Action<Rule>? put) { if (((FrameworkElement)s).DataContext is not Rule rule) return; put?.Invoke(rule); _permits.Remove(rule); PermitList.ItemsSource = _permits.ToList(); }
    void OnPermitToWhite(object s, RoutedEventArgs e) => Settle(s, r => _c.Store.AddRule(_result!.SubjectId, r));
    void OnPermitToStop(object s, RoutedEventArgs e) => Settle(s, r => _c.Store.AddRule(null, r));
    void OnPermitForget(object s, RoutedEventArgs e) => Settle(s, null);
    void OnAgain(object s, RoutedEventArgs e) { LoadSubjects(); ShowHome(); }

    public void OfferUnfinished(FlightData d, Action goOn, Action giveUp) =>
        Ask("Полёт не закончен", $"«{d.SubjectName}»: осталось {Texts.Duration((d.Planned - d.Studied).TotalMinutes)}. Набранное сохранено, продолжить можно с того же места. Если остановить, это будет срыв и останется 30 % очков.", "Лететь дальше", "Остановить", yes => { if (yes is not null) goOn(); else giveUp(); });

    // ---- lists ----

    void ShowLists() { Show(ListsPage); _tab = Chosen?.Id; LoadLists(); LinkBox.Text = ""; }

    void LoadLists()
    {
        var subjects = _c.Store.Subjects();
        TabPanel.Children.Clear();
        void Tab(string name, long? id)
        {
            var rules = RulesOf(id); int apps = rules.Count(r => r.Rule.Kind == RuleKind.App);
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap });
            text.Children.Add(new TextBlock { Text = Texts.Count(apps, "программа", "программы", "программ") + (id == ServiceTab ? "" : ", " + Texts.Count(rules.Count - apps, "адрес", "адреса", "адресов")), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Soft") });
            var b = new RadioButton { Style = (Style)FindResource("Tab"), GroupName = "Lists", Content = text, IsChecked = id == _tab };
            b.Checked += (_, _) => { _tab = id; Dispatcher.BeginInvoke(LoadLists); };
            TabPanel.Children.Add(b);
        }
        void Command(string name, Action run) { var b = new Button { Style = (Style)FindResource("Bare"), Content = name, HorizontalContentAlignment = HorizontalAlignment.Left }; b.Click += (_, _) => run(); TabPanel.Children.Add(b); }

        foreach (var s in subjects) Tab(s.Name, s.Id);
        Tab("Стоп-список", null);
        if (_c.Store.ServiceWindows().Count > 0) Tab("Служебные окна", ServiceTab); else if (_tab == ServiceTab) _tab = null;
        var current = subjects.Find(s => s.Id == _tab);
        Command("Новый предмет…", () => Ask("Новый предмет", current is null ? "Как он называется?" : $"Как он называется? Список возьмём из «{current.Name}», потом его можно поправить.", "Создать", "Отмена", name => { if (string.IsNullOrWhiteSpace(name)) return; _tab = current is null ? _c.Store.AddSubject(name.Trim()) : _c.Store.CopySubject(current.Id, name.Trim()); LoadLists(); }, ""));
        if (current is not null)
        {
            Command("Переименовать…", () => Ask("Переименовать предмет", "Прошлые полёты сохранят старое название.", "Сохранить", "Отмена", name => { if (string.IsNullOrWhiteSpace(name)) return; _c.Store.RenameSubject(current.Id, name.Trim()); LoadLists(); }, current.Name));
            if (subjects.Count > 1) Command("Удалить…", () => Ask($"Удалить «{current.Name}»?", "Его белый список пропадёт из программы. Прошлые полёты и очки останутся.", "Удалить", "Отмена", yes => { if (yes is null) return; _c.Store.HideSubject(current.Id); _tab = _c.Store.Subjects()[0].Id; LoadLists(); }));
        }
        TabPanel.Children.Add(new TextBlock { Style = (Style)FindResource("SoftText"), FontSize = 14, Margin = new Thickness(0, 10, 0, 0), Text = _tab is null ? "Это нельзя разрешить посреди полёта. Белый список предмета важнее стоп-списка." : _tab == ServiceTab ? "За этими программами Focus Rocket не следит. Их сюда добавила кнопка «Это служебное окно»." : "Chrome разрешён всегда, если в нём стоит расширение: вкладки проверяются по списку сайтов. PDF и другие файлы с ноутбука в Chrome тоже разрешены." });
        AddAppPanel.Visibility = SitesPanel.Visibility = _tab == ServiceTab ? Visibility.Collapsed : Visibility.Visible;
        var rules = RulesOf(_tab);
        AppList.ItemsSource = rules.Where(r => r.Rule.Kind == RuleKind.App).ToList();
        SiteList.ItemsSource = rules.Where(r => r.Rule.Kind != RuleKind.App).ToList();
    }

    List<RuleItem> RulesOf(long? id) => id == ServiceTab ? [.. _c.Store.ServiceWindows().Select(r => new RuleItem(ServiceTab, r))] : [.. _c.Store.Rules(id).Select(r => new RuleItem(r.Id, r.Rule))];
    void OnRemoveRule(object s, RoutedEventArgs e) { var x = (RuleItem)((FrameworkElement)s).DataContext; if (x.Id == ServiceTab) _c.Store.RemoveServiceWindow(x.Rule.Value); else _c.Store.RemoveRule(x.Id); LoadLists(); }

    void OnOpenAppsShown(object? s, EventArgs e)
    {
        var known = _c.Store.Rules(_tab).Where(r => r.Rule.Kind == RuleKind.App).Select(r => r.Rule.Value).ToList();
        var policy = new AccessPolicy([], []);
        OpenApps.ItemsSource = Process.GetProcesses().Where(p => { try { return p.MainWindowHandle != 0 && p.MainWindowTitle.Length > 0 && p.Id != Environment.ProcessId; } catch (InvalidOperationException) { return false; } })
            .Select(p => WindowWatcher.AppOfProcess((uint)p.Id)).Where(a => a.Exe.Length > 0 && !ScreenJudge.IsChrome(a) && policy.Judge(a).Kind == VerdictKind.Forbidden && !known.Exists(a.Is))
            .DistinctBy(a => a.Key).Select(a => new OpenApp(a.Product.Length > 0 ? a.Product : a.Exe, a)).OrderBy(a => a.Title).ToList();
    }

    void AddApp(AppId a) { _c.Store.AddRule(_tab, new(RuleKind.App, a.Key, a.Product.Length > 0 ? a.Product : a.Exe)); LoadLists(); }
    void OnAddOpenApp(object s, RoutedEventArgs e) { if (OpenApps.SelectedItem is OpenApp a) { AddApp(a.App); OpenApps.SelectedItem = null; } }
    void OnAddFile(object s, RoutedEventArgs e) { var d = new Microsoft.Win32.OpenFileDialog { Title = "Выбери файл программы", Filter = "Программы (*.exe)|*.exe" }; if (d.ShowDialog(this) == true) AddApp(WindowWatcher.AppOfFile(d.FileName)); }

    void OnLinkChanged(object s, TextChangedEventArgs e) { if (!_ready) return; LinkChoices.ItemsSource = RuleChoices.For(LinkBox.Text); LinkNote.Text = LinkBox.Text.Trim().Length > 0 && LinkChoices.Items.Count == 0 ? "Это не похоже на адрес сайта." : ""; }

    async void OnAddLink(object s, RoutedEventArgs e)
    {
        var choice = (RuleChoices.Choice)((FrameworkElement)s).DataContext;
        var rule = choice.Rule;
        if (rule is null)
        {
            LinkNote.Text = "Спрашиваю у YouTube, чей это канал…";
            rule = await ChannelOf(choice.VideoIdForChannel!);
            if (rule is null) { LinkNote.Text = "Не удалось узнать канал. Проверь интернет или вставь ссылку на сам канал."; return; }
        }
        _c.Store.AddRule(_tab, rule);
        LinkBox.Text = "";
        LoadLists();
    }

    static async Task<Rule?> ChannelOf(string video)
    {
        try
        {
            using var json = JsonDocument.Parse(await Web.GetStringAsync("https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + video)));
            var page = YouTubePage.From(WebAddress.Parse(json.RootElement.GetProperty("author_url").GetString()));
            return page.Place == YouTubePlace.Channel ? new(RuleKind.Channel, page.Id, "YouTube: " + json.RootElement.GetProperty("author_name").GetString()) : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return null; }
    }

    // ---- dialogs ----

    void Ask(string title, string text, string yes, string no, Action<string?> answer, string? input = null)
    {
        DialogTitle.Text = title; DialogText.Text = text; DialogYes.Content = yes; DialogNo.Content = no; _answer = answer;
        DialogBox.Visibility = input is null ? Visibility.Collapsed : Visibility.Visible; DialogBox.Text = input ?? "";
        DialogShade.Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(() => { if (input is null) DialogYes.Focus(); else { DialogBox.Focus(); DialogBox.SelectAll(); } }, DispatcherPriority.Input);
    }

    void Answer(string? v) { DialogShade.Visibility = Visibility.Collapsed; var a = _answer; _answer = null; a?.Invoke(v); }
    void OnDialogYes(object s, RoutedEventArgs e) => Answer(DialogBox.Text);
    void OnDialogNo(object s, RoutedEventArgs e) => Answer(null);
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (DialogShade.Visibility == Visibility.Visible && e.Key == Key.Enter && DialogBox.IsKeyboardFocused) { Answer(DialogBox.Text); e.Handled = true; }
        else if (e.Key == Key.Escape && DialogShade.Visibility == Visibility.Visible && DialogBox.Visibility == Visibility.Visible) { Answer(null); e.Handled = true; }
        else if (e.Key == Key.Escape && CheckShade.Visibility == Visibility.Visible) { OnCheckCancel(this, e); e.Handled = true; }
        base.OnPreviewKeyDown(e);
    }

    void OnChromeHelp(object s, RoutedEventArgs e)
    {
        string folder = Extension.Folder(_c.Store.Folder);
        Copy("chrome://extensions");
        Explain();
        // Stays open until the extension answers, so that the steps are always at hand
        void Explain() => Ask(HelpTitle, "1. Открой в Chrome адрес chrome://extensions. Он уже скопирован, остаётся вставить.\n2. Справа вверху включи Developer mode (режим разработчика).\n3. Нажми кнопку ниже, она скопирует путь к папке расширения.\n4. В Chrome нажми Load unpacked (загрузить распакованное расширение), вставь путь и выбери папку.\n\nChrome предупредит, что расширение читает историю просмотра. Так он называет право видеть адреса вкладок. Они остаются на этом ноутбуке.",
            "Скопировать путь", "Закрыть", yes => { if (yes is null) return; Copy(folder); Explain(); DialogYes.Content = "Путь скопирован"; });
        void Copy(string text) { if (!_c.Mute) try { Clipboard.SetText(text); } catch (global::System.Runtime.InteropServices.COMException) { } }
    }
}
