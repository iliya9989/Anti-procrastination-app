using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>The editor of lists: new, copy, name, icon, order, removal, and what every list allows and blocks.</summary>
public partial class MainWindow
{
    const long ServiceTab = -1;

    /// <summary>
    /// One card. Cards are classes and not records: equal cards after a reload would keep assistive tools looking at the old hidden buttons.
    /// ToString is what such tools read aloud.
    /// </summary>
    sealed class Card(RuleNode node, long? id, BranchLines lines)
    {
        public RuleNode Node { get; } = node;
        public Rule Rule => Node.AsRule;
        /// <summary>Null for a site that has no rule of its own.</summary>
        public long? Id { get; } = id;
        public bool Bare => Id is null;
        public BranchLines Lines { get; } = lines;
        /// <summary>Everything on the stop list is forbidden, and system windows are only skipped: there is nothing to choose.</summary>
        public bool CanTurn { get; init; } = true;
        public bool CanEdit { get; init; } = true;

        public bool Allow { get; init; } = node.Allow;
        public string Name => Node.Name;
        public string Full => Bare ? Node.Host : Rule.Title;
        public string About => Rule.Kind == RuleKind.App ? "" : (Bare ? "" : Loc.T("kind." + Rule.Kind.ToString().ToLowerInvariant()) + (Node.Children.Count > 0 ? Loc.T("common.sep") : "")) + (Node.Children.Count == 0 ? "" : Loc.T(Allow ? "lists.restAllowed" : "lists.restForbidden"));
        public string TurnName => Loc.T(Allow ? "lists.block" : "lists.allow", Full);
        public string EditName => Loc.T("lists.edit", Full);
        public string RemoveName => Loc.T("lists.remove", Full);
        public string InsideName => Loc.T("lists.inside", Full);
        public Visibility EditVisible => CanEdit && !Bare && Rule.Kind != RuleKind.App ? Visibility.Visible : Visibility.Collapsed;
        public Visibility InsideVisible => CanTurn && Rule.Kind is RuleKind.Site or RuleKind.Section or RuleKind.Channel ? Visibility.Visible : Visibility.Collapsed;
        public override string ToString() => Full;
    }

    /// <summary>One of the things a pasted link may mean, to be allowed or blocked.</summary>
    sealed class Offer(RuleChoices.Choice choice, bool canAllow)
    {
        public RuleChoices.Choice Choice { get; } = choice;
        public string Text => Choice.Text;
        public string AllowName => Loc.T("lists.allow", Text);
        public string BlockName => Loc.T(canAllow ? "lists.block" : "lists.toStop", Text);
        public Visibility AllowVisible => canAllow ? Visibility.Visible : Visibility.Collapsed;
        public override string ToString() => Text;
    }

    sealed class OpenApp(string title, AppId app) { public string Title { get; } = title; public AppId App { get; } = app; public override string ToString() => Title; }

    static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(8) };
    long? _tab; // null is the stop list
    long? _named; // whose name stands in the box
    Card? _editing, _inside;

    Subject? Current => _tab is > 0 ? _c.Store.Subjects().Find(s => s.Id == _tab) : null;

    void ShowLists() { Show(ListsPage); _tab = Chosen?.Id; StopEditing(); LoadLists(); }

    void LoadLists()
    {
        var subjects = _c.Store.Subjects();
        bool service = _c.Store.ServiceWindows().Count > 0;
        if (_tab == ServiceTab && !service) _tab = null;
        var current = subjects.Find(s => s.Id == _tab);

        TabPanel.Children.Clear();
        TabPanel.Children.Add(new TextBlock { Text = Loc.T("lists.white"), FontSize = 18, FontWeight = FontWeights.ExtraBold, Margin = new Thickness(2, 0, 0, 10) });
        foreach (var s in subjects) AddTab(s.Name, s.Id, s.Icon);
        var add = new Button { Style = (Style)FindResource("Bare"), Content = "+ " + Loc.T("lists.new"), HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) };
        add.Click += (_, _) => OpenNew(_c.Store.AddSubject(FreeName(Loc.T("lists.new")), Icons.Names.FirstOrDefault(n => !subjects.Exists(s => s.Icon == n)) ?? Icons.Names[subjects.Count % Icons.Names.Count]));
        TabPanel.Children.Add(add);
        AddTab(Loc.T("lists.stop"), null, null);
        if (service) AddTab(Loc.T("lists.service"), ServiceTab, null);

        ListHead.Visibility = current is null ? Visibility.Collapsed : Visibility.Visible;
        FixedName.Text = current is not null ? "" : Loc.T(_tab is null ? "lists.stop" : "lists.service");
        if (current is not null)
        {
            if (!NameBox.IsKeyboardFocusWithin || _named != current.Id) NameBox.Text = current.Name; // an answer from Chrome or YouTube may come while a new name is being typed
            _named = current.Id;
            ListIcon.Icon = current.Icon;
            DeleteList.IsEnabled = subjects.Count > 1;
        }
        AddAppPanel.Visibility = SitesPanel.Visibility = _tab == ServiceTab ? Visibility.Collapsed : Visibility.Visible;
        AppList.ItemsSource = AppCards(_tab);
        SiteList.ItemsSource = SiteCards(_tab);
        NoApps.Visibility = AppList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoSites.Visibility = SiteList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowHint();
        ShowOffers();
    }

    void AddTab(string name, long? id, string? icon)
    {
        var rules = id == ServiceTab ? _c.Store.ServiceWindows() : [.. _c.Store.Rules(id).Select(r => r.Rule)];
        int apps = rules.Count(r => r.Kind == RuleKind.App);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = rules.Count == 0 ? Loc.T("lists.empty") : Apps(apps) + (id == ServiceTab ? "" : Loc.T("common.sep") + Sites(rules.Count - apps)), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Soft"), TextWrapping = TextWrapping.Wrap });
        var row = new DockPanel();
        if (id > 0)
        {
            // Six dots: this can be taken and put on another place
            var grip = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0h2v2h-2z M5,0h2v2h-2z M0,5h2v2h-2z M5,5h2v2h-2z M0,10h2v2h-2z M5,10h2v2h-2z"), Fill = (Brush)FindResource("Soft"), Width = 7, Height = 12, Opacity = .55, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, -2, 0) };
            DockPanel.SetDock(grip, System.Windows.Controls.Dock.Right);
            row.Children.Add(grip);
        }
        if (icon is not null) row.Children.Add(new IconView { Icon = icon, Pixel = 2, Margin = new Thickness(-4, 0, 10, 0) });
        row.Children.Add(text);
        var b = new RadioButton { Style = (Style)FindResource("Tab"), GroupName = "Lists", Content = row, IsChecked = id == _tab, Tag = id };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        b.Checked += (_, _) => { Rename(); _tab = id; StopEditing(); Dispatcher.BeginInvoke(LoadLists); };
        if (id is > 0 and { } subject) MakeMovable(b, subject);
        TabPanel.Children.Add(b);
    }

    // ---- cards ----

    /// <summary>Allowed programs first, then the blocked ones.</summary>
    List<Card> AppCards(long? tab) => tab == ServiceTab
        ? [.. _c.Store.ServiceWindows().Select(r => new Card(new(r), ServiceTab, BranchLines.None) { CanTurn = false, CanEdit = false })]
        : [.. _c.Store.Rules(tab).Where(r => r.Rule.Kind == RuleKind.App).OrderBy(r => r.Rule.Allow ? 0 : 1).Select(r => new Card(new(r.Rule), r.Id, BranchLines.None) { CanTurn = tab is not null })];

    /// <summary>The tree of sites as rows from the top to the bottom, each with the lines that belong to it.</summary>
    List<Card> SiteCards(long? tab)
    {
        if (tab == ServiceTab) return [];
        var stored = _c.Store.Rules(tab);
        var ids = stored.ToDictionary(r => (r.Rule.Kind, r.Rule.Value), r => r.Id);
        var cards = new List<Card>();
        void Walk(List<RuleNode> level, int depth, List<bool?> past)
        {
            for (int i = 0; i < level.Count; i++)
            {
                var n = level[i];
                bool? next = depth > 0 && i + 1 < level.Count ? level[i + 1].Allow : null;
                cards.Add(new(n, n.Rule is { } r ? ids[(r.Kind, r.Value)] : null, new(depth, past, n.Allow, next, n.Children.Count > 0 ? n.Children[0].Allow : null)) { CanTurn = tab is not null });
                Walk(n.Children, depth + 1, depth > 0 ? [.. past, next] : []);
            }
        }
        Walk(RuleTree.Build(stored.Select(r => r.Rule)), 0, []);
        return cards;
    }

    static Card CardOf(object sender) => (Card)((FrameworkElement)sender).DataContext;

    /// <summary>The tick or the cross: allowed becomes blocked and back.</summary>
    void OnTurn(object s, RoutedEventArgs e)
    {
        var x = CardOf(s);
        if (!x.CanTurn) return;
        if (x.Id is { } id) _c.Store.SetAllow(id, !x.Allow); else _c.Store.AddRule(_tab, x.Rule with { Allow = true });
        LoadLists();
        FocusCard(x.Rule, "Turn");
    }

    void OnRemoveRule(object s, RoutedEventArgs e)
    {
        var x = CardOf(s);
        if (_tab == ServiceTab) { _c.Store.RemoveServiceWindow(x.Rule.Value); LoadLists(); return; }
        var cards = SiteCards(_tab);
        // What is inside goes away as well, but not without a question
        var inside = x.Node.Inside.Where(n => n.Rule is not null).Select(n => cards.Find(c => c.Rule == n.Rule)?.Id).OfType<long>().ToList();
        void Go() { _c.Store.RemoveRules(x.Id is { } own ? inside.Prepend(own) : inside); StopEditing(); LoadLists(); }
        if (inside.Count == 0) Go(); else Ask(Loc.T("lists.removeTitle", x.Name), Loc.N("lists.removeText", inside.Count), Loc.T("lists.removeAll"), Loc.T("common.cancel"), yes => { if (yes is not null) Go(); });
    }

    /// <summary>After a reload the cards are new: shows the same one and, for those who use the keyboard, puts the focus back.</summary>
    void FocusCard(Rule rule, string? part = null) => Dispatcher.BeginInvoke(() =>
    {
        foreach (var list in new[] { AppList, SiteList })
            if (list.Items.OfType<Card>().FirstOrDefault(c => c.Rule.Kind == rule.Kind && c.Rule.Value == rule.Value) is { } card && list.ItemContainerGenerator.ContainerFromItem(card) is ContentPresenter p)
            {
                p.BringIntoView();
                if (part is not null && list.ItemTemplate.FindName(part, p) is UIElement e) e.Focus();
            }
    }, DispatcherPriority.Loaded);

    // ---- the list itself ----

    /// <summary>«Новый список», «Новый список 2»…</summary>
    string FreeName(string name)
    {
        var used = _c.Store.Subjects().Select(s => s.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        for (int i = 1; ; i++) { string n = i == 1 ? name : $"{name} {i}"; if (!used.Contains(n)) return n; }
    }

    /// <summary>A new list is opened at once with its name selected: the person only has to type.</summary>
    void OpenNew(long id)
    {
        Rename();
        _tab = id;
        StopEditing();
        LoadLists();
        Dispatcher.BeginInvoke(() => { NameBox.Focus(); NameBox.SelectAll(); }, DispatcherPriority.Input);
    }

    void OnCopyList(object s, RoutedEventArgs e) { Rename(); if (Current is { } c) OpenNew(_c.Store.CopySubject(c.Id, FreeName(Loc.T("lists.copyName", c.Name)))); }

    void OnDeleteList(object s, RoutedEventArgs e)
    {
        if (Current is not { } c) return;
        Ask(Loc.T("lists.deleteTitle", c.Name), Loc.T("lists.deleteText"), Loc.T("lists.delete"), Loc.T("common.cancel"), yes =>
        {
            if (yes is null) return;
            _c.Store.HideSubject(c.Id);
            _tab = _c.Store.Subjects()[0].Id;
            LoadLists();
        });
    }

    void OnRename(object s, RoutedEventArgs e) => Rename();

    /// <summary>Called on every way out of the name box, so that a typed name is never lost.</summary>
    void Rename()
    {
        if (!ListsPage.IsVisible || Current is not { } c) return;
        string name = NameBox.Text.Trim();
        if (name.Length == 0) { NameBox.Text = c.Name; return; }
        if (name == c.Name) return;
        _c.Store.RenameSubject(c.Id, name);
        if (_press is null) Dispatcher.BeginInvoke(LoadLists); else _renamed = true; // new tabs would slip out of the hand that has just taken one
    }

    void BuildIcons()
    {
        foreach (string name in Icons.Names)
        {
            var b = new Button { Style = (Style)FindResource("Bare"), Tag = name, Width = 52, Height = 52, Padding = new Thickness(0), Content = new IconView { Icon = name, Pixel = 2 }, ToolTip = Loc.T("icon." + name) };
            b.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty, new System.Windows.Data.Binding(nameof(ToolTip)) { Source = b });
            b.Click += (_, _) => { IconPopup.IsOpen = false; if (Current is { } c) { _c.Store.SetIcon(c.Id, name); LoadLists(); } };
            IconChoice.Children.Add(b);
        }
    }

    void OnIcon(object s, RoutedEventArgs e) { Rename(); IconPopup.IsOpen = true; }

    // ---- the order of the lists ----

    /// <summary>A list that is being dragged: where it was taken and where the others were at that moment.</summary>
    sealed record Drag(RadioButton Tab, long Id, double Y, List<(RadioButton Tab, double Top, double Height)> All) { public int From => All.FindIndex(t => t.Tab == Tab); public int To { get; set; } = -1; }
    (RadioButton Tab, long Id, double Y)? _press;
    Drag? _drag;
    bool _renamed;

    /// <summary>With the mouse the tab is dragged, with the keyboard Alt and an arrow move it.</summary>
    void MakeMovable(RadioButton tab, long id)
    {
        tab.ToolTip = Loc.T("lists.drag");
        tab.PreviewMouseLeftButtonDown += (_, e) => _press = (tab, id, e.GetPosition(TabPanel).Y);
        tab.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) { _press = null; return; }
            double y = e.GetPosition(TabPanel).Y;
            if (_drag is null && _press is { } p && p.Tab == tab && Math.Abs(y - p.Y) >= 6) BeginDrag(p.Tab, p.Id, p.Y);
            if (_drag is null) return;
            double at = e.GetPosition(TabScroll).Y; // near the edge the lists that do not fit come into view
            if (at < 26) TabScroll.ScrollToVerticalOffset(TabScroll.VerticalOffset - 12); else if (at > TabScroll.ViewportHeight - 26) TabScroll.ScrollToVerticalOffset(TabScroll.VerticalOffset + 12);
            DragTo(y);
            e.Handled = true;
        };
        tab.PreviewMouseLeftButtonUp += (_, e) =>
        {
            _press = null;
            if (_renamed) { _renamed = false; Dispatcher.BeginInvoke(LoadLists); }
            if (_drag is null) return;
            EndDrag(true);
            e.Handled = true;
        };
        tab.LostMouseCapture += (_, _) => { if (_drag is not null) EndDrag(false); };
        tab.PreviewKeyDown += (_, e) =>
        {
            int step = e.Key != Key.System ? 0 : e.SystemKey == Key.Up ? -1 : e.SystemKey == Key.Down ? 1 : 0;
            if (step == 0) return;
            e.Handled = true;
            Place(id, _c.Store.Subjects().FindIndex(s => s.Id == id) + step);
            Dispatcher.BeginInvoke(() => TabPanel.Children.OfType<RadioButton>().FirstOrDefault(t => t.Tag is long x && x == id)?.Focus(), DispatcherPriority.Loaded);
        };
    }

    void BeginDrag(RadioButton tab, long id, double y)
    {
        _drag = new(tab, id, y, [.. TabPanel.Children.OfType<RadioButton>().Where(t => t.Tag is > 0L).Select(t => (t, t.TranslatePoint(new(0, 0), TabPanel).Y, t.ActualHeight + t.Margin.Bottom))]);
        _drag.To = _drag.From;
        tab.CaptureMouse();
        System.Windows.Controls.Panel.SetZIndex(tab, 1);
        tab.Opacity = .93; tab.Cursor = Cursors.SizeNS;
    }

    /// <summary>The tab follows the mouse, and the others make room for it.</summary>
    void DragTo(double y)
    {
        if (_drag is not { } d) return;
        var me = d.All[d.From];
        double shift = Math.Clamp(y - d.Y, d.All[0].Top - me.Top, d.All[^1].Top + d.All[^1].Height - me.Height - me.Top), middle = me.Top + shift + me.Height / 2;
        d.Tab.RenderTransform = new TranslateTransform(0, shift);
        // Others give way a little before the middles meet, otherwise the first and the last place could not be reached
        int to = d.All.Where((t, i) => i < d.From && middle > t.Top + t.Height * .7 || i > d.From && middle > t.Top + t.Height * .3).Count();
        if (to == d.To) return;
        d.To = to;
        for (int i = 0; i < d.All.Count; i++)
        {
            if (d.All[i].Tab == d.Tab) continue;
            double go = i > d.From && i <= to ? -me.Height : i < d.From && i >= to ? me.Height : 0;
            if (d.All[i].Tab.RenderTransform is not TranslateTransform t || t.IsFrozen) d.All[i].Tab.RenderTransform = t = new();
            t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(go, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 110 : 0)));
        }
    }

    void EndDrag(bool keep)
    {
        var d = _drag!;
        _drag = null; // first: letting the mouse go calls this method once more
        d.Tab.ReleaseMouseCapture();
        if (keep && d.To != d.From) Place(d.Id, d.To); else LoadLists();
    }

    void Place(long id, int place) { Rename(); _c.Store.MoveSubject(id, place); LoadLists(); }

    // ---- programs ----

    void OnOpenAppsShown(object? s, EventArgs e)
    {
        var known = _c.Store.Rules(_tab).Where(r => r.Rule.Kind == RuleKind.App).Select(r => r.Rule.Value).ToList();
        var policy = new AccessPolicy([], []);
        OpenApps.ItemsSource = WindowWatcher.OpenApps().Where(a => !ScreenJudge.IsChrome(a) && policy.Judge(a).Kind == VerdictKind.Forbidden && !known.Exists(a.Is))
            .Select(a => new OpenApp(a.Name, a)).OrderBy(a => a.Title).ToList();
    }

    void AddApp(AppId a) { var r = new Rule(RuleKind.App, a.Key, a.Name); _c.Store.AddRule(_tab, r); LoadLists(); FocusCard(r); }

    /// <summary>Choosing a program is enough: it is added at once, and one press on its tick blocks it. The closed box is empty, so an arrow key adds nothing by accident.</summary>
    void OnOpenAppsClosed(object? s, EventArgs e) { var chosen = OpenApps.SelectedItem as OpenApp; OpenApps.ItemsSource = null; if (chosen is not null) AddApp(chosen.App); }

    void OnAddFile(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = Loc.T("lists.fileTitle"), Filter = Loc.T("lists.fileFilter") + " (*.exe)|*.exe" };
        if (d.ShowDialog(this) == true) AddApp(WindowWatcher.AppOfFile(d.FileName));
    }

    // ---- sites ----

    void OnLinkChanged(object s, TextChangedEventArgs e) { if (_ready) ShowOffers(); }

    void ShowOffers()
    {
        LinkEmpty.Visibility = LinkBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var all = RuleChoices.For(LinkBox.Text);
        LinkChoices.ItemsSource = all.Where(Fits).Select(c => new Offer(c, _tab is not null)).ToList();
        LinkNote.Text = LinkBox.Text.Trim().Length > 0 && all.Count == 0 ? Loc.T("lists.notAddress") : "";
        LinkNote.Visibility = LinkNote.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>When an exception is being added, only what is really inside is offered.</summary>
    bool Fits(RuleChoices.Choice c) => _inside is not { } x || (x.Rule.Kind == RuleKind.Channel ? c.Rule is { Kind: RuleKind.Video or RuleKind.Playlist } : c.Rule is null ? x.Node.IsYouTube : RuleTree.Holds(x.Rule, c.Rule));

    void ShowHint()
    {
        LinkHint.Visibility = _editing is null && _inside is null ? Visibility.Collapsed : Visibility.Visible;
        LinkHint.Text = _editing is not null ? Loc.T("lists.change") : _inside is null ? "" : Loc.T(_inside.Rule.Kind == RuleKind.Channel || _inside.Node.IsYouTube ? "lists.insideVideo" : "lists.insideSite", _inside.Rule.Kind == RuleKind.Channel ? _inside.Name : _inside.Full);
        KeepAsIs.Visibility = _editing is null && _inside is null ? Visibility.Collapsed : Visibility.Visible;
    }

    void Tell(string text) { LinkNote.Text = text; LinkNote.Visibility = Visibility.Visible; }

    /// <summary>The address goes into the same box where new ones are pasted, and the chosen rule takes the place of the old one.</summary>
    void OnEditRule(object s, RoutedEventArgs e)
    {
        StopEditing();
        _editing = CardOf(s);
        string v = _editing.Rule.Value;
        Write(_editing.Rule.Kind switch { RuleKind.Channel => "youtube.com/" + (v.StartsWith('@') ? v : "channel/" + v), RuleKind.Video => "youtube.com/watch?v=" + v, RuleKind.Playlist => "youtube.com/playlist?list=" + v, _ => v });
    }

    /// <summary>An exception inside a site, a section or a channel: the beginning of the address is already there.</summary>
    void OnAddInside(object s, RoutedEventArgs e)
    {
        StopEditing();
        _inside = CardOf(s);
        Write(_inside.Rule.Kind == RuleKind.Channel || _inside.Node.IsYouTube ? "" : _inside.Rule.Value + "/");
    }

    void Write(string text) { LinkBox.Text = text; ShowHint(); ShowOffers(); LinkBox.Focus(); LinkBox.CaretIndex = text.Length; }
    void OnKeepAsIs(object s, RoutedEventArgs e) { StopEditing(); ShowHint(); ShowOffers(); }
    void StopEditing() { _editing = _inside = null; LinkBox.Text = ""; }

    async void OnChoice(object s, RoutedEventArgs e)
    {
        var button = (FrameworkElement)s;
        var choice = ((Offer)button.DataContext).Choice;
        bool allow = (string)button.Tag == "allow";
        long? tab = _tab; var editing = _editing;
        var rule = choice.Rule;
        if (choice.Ask is not null)
        {
            Tell(Loc.T("lists.asking"));
            var (title, channel) = await AskYouTube(choice.Ask);
            if (rule is not null) rule = rule with { Title = title is null ? rule.Title : "YouTube: " + title, Owner = channel?.Value ?? "" };
            else if (channel is null) { Tell(Loc.T("lists.noChannel")); return; }
            else rule = channel;
        }
        rule = rule! with { Allow = allow };
        if (editing?.Id is { } id) _c.Store.ReplaceRule(id, rule); else _c.Store.AddRule(tab, rule);
        StopEditing();
        LoadLists();
        FocusCard(rule);
    }

    /// <summary>The site that is open in Chrome now, with one press. YouTube is too large for that: the person chooses what to take of it.</summary>
    async void OnAddOpenSite(object s, RoutedEventArgs e)
    {
        long? tab = _tab;
        OpenSite.IsEnabled = false;
        StopEditing(); ShowHint(); ShowOffers();
        try
        {
            if (!_c.Chrome.Connected) { Tell(Loc.T("lists.unlinked")); return; }
            var page = await _c.OpenPage();
            if (tab != _tab || !ListsPage.IsVisible) return; // another list has been opened meanwhile
            if (page is null || WebAddress.Parse(page.Url) is not { } a) { Tell(Loc.T("lists.noPage")); return; }
            if (YouTubePage.From(a).Place is YouTubePlace.Video or YouTubePlace.Channel or YouTubePlace.Playlist) { Write(page.Url); Tell(Loc.T("lists.chooseYouTube")); return; }
            var rule = new Rule(RuleKind.Site, a.Host, a.Host);
            bool known = _c.Store.Rules(tab).Exists(r => r.Rule.Kind == RuleKind.Site && r.Rule.Value == a.Host && r.Rule.Allow == tab is not null);
            _c.Store.AddRule(tab, rule);
            LoadLists();
            Tell(Loc.T(known ? "lists.already" : "lists.added", a.Host));
            FocusCard(rule);
        }
        finally { OpenSite.IsEnabled = true; }
    }

    /// <summary>The name of a video or a playlist and its channel from YouTube's official service.</summary>
    static async Task<(string? Title, Rule? Channel)> AskYouTube(string address)
    {
        try
        {
            using var json = JsonDocument.Parse(await Web.GetStringAsync("https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString(address)));
            string by = json.RootElement.GetProperty("author_url").GetString() ?? "";
            var page = YouTubePage.From(WebAddress.Parse(by.StartsWith('/') ? "https://www.youtube.com" + by : by)); // for a playlist the address comes without the site
            return (json.RootElement.GetProperty("title").GetString(), page.Place == YouTubePlace.Channel ? new(RuleKind.Channel, page.Id, "YouTube: " + json.RootElement.GetProperty("author_name").GetString()) : null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return (null, null); }
    }
}
