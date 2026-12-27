using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>The editor of lists: new, copy, name, icon, removal, and what every list has inside.</summary>
public partial class MainWindow
{
    const long ServiceTab = -1;

    // Rows are classes and not records: equal rows after a reload would keep assistive tools looking at the old hidden buttons.
    // ToString is what such tools read aloud
    sealed class RuleItem(long id, Rule rule)
    {
        public long Id { get; } = id;
        public Rule Rule { get; } = rule;
        public override string ToString() => Rule.Title;
        public string KindName => Rule.Kind == RuleKind.App ? "" : Loc.T("kind." + Rule.Kind.ToString().ToLowerInvariant());
        public string RemoveName => Loc.T("lists.remove", Rule.Title);
        public string EditName => Loc.T("lists.edit", Rule.Title);
    }

    sealed class OpenApp(string title, AppId app) { public string Title { get; } = title; public AppId App { get; } = app; public override string ToString() => Title; }

    static readonly HttpClient Web = new() { Timeout = TimeSpan.FromSeconds(8) };
    long? _tab; // null is the stop list
    RuleItem? _editing;

    Subject? Current => _tab is > 0 ? _c.Store.Subjects().Find(s => s.Id == _tab) : null;

    void ShowLists() { Show(ListsPage); _tab = Chosen?.Id; LoadLists(); StopEditing(); }

    void LoadLists()
    {
        var subjects = _c.Store.Subjects();
        bool service = _c.Store.ServiceWindows().Count > 0;
        if (_tab == ServiceTab && !service) _tab = null;
        var current = subjects.Find(s => s.Id == _tab);

        TabPanel.Children.Clear();
        foreach (var s in subjects) AddTab(s.Name, s.Id, s.Icon);
        var add = new Button { Style = (Style)FindResource("Bare"), Content = "+ " + Loc.T("lists.new"), HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) };
        add.Click += (_, _) => OpenNew(_c.Store.AddSubject(FreeName(Loc.T("lists.new")), Icons.Names.FirstOrDefault(n => !subjects.Exists(s => s.Icon == n)) ?? Icons.Names[subjects.Count % Icons.Names.Count]));
        TabPanel.Children.Add(add);
        AddTab(Loc.T("lists.stop"), null, null);
        if (service) AddTab(Loc.T("lists.service"), ServiceTab, null);
        TabPanel.Children.Add(new TextBlock { Style = (Style)FindResource("SoftText"), FontSize = 14, Margin = new Thickness(0, 6, 0, 0), Text = Loc.T(_tab is null ? "lists.stopNote" : _tab == ServiceTab ? "lists.serviceNote" : "lists.note") });

        ListHead.Visibility = current is null ? Visibility.Collapsed : Visibility.Visible;
        FixedName.Text = current is not null ? "" : Loc.T(_tab is null ? "lists.stop" : "lists.service");
        if (current is not null) { NameBox.Text = current.Name; ListIcon.Icon = current.Icon; DeleteList.IsEnabled = subjects.Count > 1; }
        AddAppPanel.Visibility = SitesPanel.Visibility = _tab == ServiceTab ? Visibility.Collapsed : Visibility.Visible;
        var rules = RulesOf(_tab);
        AppList.ItemsSource = rules.Where(r => r.Rule.Kind == RuleKind.App).ToList();
        SiteList.ItemsSource = rules.Where(r => r.Rule.Kind != RuleKind.App).ToList();
        NoApps.Visibility = AppList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoSites.Visibility = SiteList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LinkHint.Text = Loc.T(_editing is null ? "lists.paste" : "lists.change");
        KeepAsIs.Visibility = _editing is null ? Visibility.Collapsed : Visibility.Visible;
        LinkChoices.ItemsSource = RuleChoices.For(LinkBox.Text);
    }

    void AddTab(string name, long? id, string? icon)
    {
        var rules = RulesOf(id);
        int apps = rules.Count(r => r.Rule.Kind == RuleKind.App);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = rules.Count == 0 ? Loc.T("lists.empty") : Apps(apps) + (id == ServiceTab ? "" : Loc.T("common.sep") + Sites(rules.Count - apps)), FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Soft") });
        var row = new DockPanel();
        if (icon is not null) row.Children.Add(new IconView { Icon = icon, Pixel = 2, Margin = new Thickness(-2, 0, 12, 0) });
        row.Children.Add(text);
        var b = new RadioButton { Style = (Style)FindResource("Tab"), GroupName = "Lists", Content = row, IsChecked = id == _tab };
        System.Windows.Automation.AutomationProperties.SetName(b, name);
        b.Checked += (_, _) => { Rename(); _tab = id; StopEditing(); Dispatcher.BeginInvoke(LoadLists); };
        TabPanel.Children.Add(b);
    }

    List<RuleItem> RulesOf(long? id) => id == ServiceTab ? [.. _c.Store.ServiceWindows().Select(r => new RuleItem(ServiceTab, r))] : [.. _c.Store.Rules(id).Select(r => new RuleItem(r.Id, r.Rule))];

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
        Dispatcher.BeginInvoke(LoadLists);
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

    void OnIcon(object s, RoutedEventArgs e) => IconPopup.IsOpen = true;

    // ---- programs ----

    void OnRemoveRule(object s, RoutedEventArgs e)
    {
        var x = (RuleItem)((FrameworkElement)s).DataContext;
        if (x.Id == ServiceTab) _c.Store.RemoveServiceWindow(x.Rule.Value); else _c.Store.RemoveRule(x.Id);
        if (x.Id == _editing?.Id) StopEditing();
        LoadLists();
    }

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

    void OnAddFile(object s, RoutedEventArgs e)
    {
        var d = new Microsoft.Win32.OpenFileDialog { Title = Loc.T("lists.fileTitle"), Filter = Loc.T("lists.fileFilter") + " (*.exe)|*.exe" };
        if (d.ShowDialog(this) == true) AddApp(WindowWatcher.AppOfFile(d.FileName));
    }

    // ---- sites ----

    void OnLinkChanged(object s, TextChangedEventArgs e)
    {
        if (!_ready) return;
        LinkChoices.ItemsSource = RuleChoices.For(LinkBox.Text);
        LinkNote.Text = LinkBox.Text.Trim().Length > 0 && LinkChoices.Items.Count == 0 ? Loc.T("lists.notAddress") : "";
    }

    /// <summary>The address goes into the same box where new ones are pasted, and the chosen rule takes the place of the old one.</summary>
    void OnEditRule(object s, RoutedEventArgs e)
    {
        _editing = (RuleItem)((FrameworkElement)s).DataContext;
        string v = _editing.Rule.Value;
        LinkBox.Text = _editing.Rule.Kind switch { RuleKind.Channel => "youtube.com/" + (v.StartsWith('@') ? v : "channel/" + v), RuleKind.Video => "youtube.com/watch?v=" + v, _ => v };
        LoadLists();
        LinkBox.Focus(); LinkBox.CaretIndex = LinkBox.Text.Length;
    }

    void OnKeepAsIs(object s, RoutedEventArgs e) { StopEditing(); LoadLists(); }
    void StopEditing() { _editing = null; LinkBox.Text = ""; }

    async void OnAddLink(object s, RoutedEventArgs e)
    {
        var choice = (RuleChoices.Choice)((FrameworkElement)s).DataContext;
        long? tab = _tab; var editing = _editing;
        var rule = choice.Rule;
        if (rule is null || rule.Kind == RuleKind.Video)
        {
            LinkNote.Text = Loc.T("lists.asking");
            var (title, channel) = await AskYouTube(choice.VideoIdForChannel ?? rule!.Value);
            if (rule is not null) rule = title is null ? rule : rule with { Title = "YouTube: " + title };
            else if (channel is null) { LinkNote.Text = Loc.T("lists.noChannel"); return; }
            else rule = channel;
        }
        if (editing is not null) _c.Store.ReplaceRule(editing.Id, rule); else _c.Store.AddRule(tab, rule);
        StopEditing();
        LoadLists();
    }

    /// <summary>The name of a video and its channel from YouTube's official service.</summary>
    static async Task<(string? Title, Rule? Channel)> AskYouTube(string video)
    {
        try
        {
            using var json = JsonDocument.Parse(await Web.GetStringAsync("https://www.youtube.com/oembed?format=json&url=" + Uri.EscapeDataString("https://www.youtube.com/watch?v=" + video)));
            var page = YouTubePage.From(WebAddress.Parse(json.RootElement.GetProperty("author_url").GetString()));
            return (json.RootElement.GetProperty("title").GetString(), page.Place == YouTubePlace.Channel ? new(RuleKind.Channel, page.Id, "YouTube: " + json.RootElement.GetProperty("author_name").GetString()) : null);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException) { return (null, null); }
    }
}
