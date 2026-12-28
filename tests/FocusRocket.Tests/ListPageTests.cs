using System.Windows;
using System.Windows.Controls;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>The page with the lists: every press on it, without a window on the screen.</summary>
[Collection("language")]
public class ListPageTests
{
    static Rule R(RuleKind k, string v, bool allow = true, string owner = "") => new(k, v, v) { Allow = allow, Owner = owner };
    static void Fill(Store s) { foreach (var r in new[] { R(RuleKind.Site, "wikipedia.org"), R(RuleKind.Section, "docs.oracle.com/javase"), R(RuleKind.Section, "docs.oracle.com/javase/games", false), R(RuleKind.App, "winword.exe"), R(RuleKind.App, "spotify.exe", false) }) s.AddRule(1, r); }
    static string Tree(Store s, long? list = 1) { string Draw(IEnumerable<RuleNode> n) => string.Concat(n.Select(x => (x.Rule is null ? "?" : x.Allow ? "+" : "-") + x.Name + (x.Children.Count > 0 ? "(" + Draw(x.Children) + ")" : "") + " ")).TrimEnd(); return Draw(RuleTree.Build(s.Rules(list).Select(r => r.Rule))); }
    static void On(Action<Hidden> check, Action<Store>? prepare = null) => Hidden.Run(h => { h.Named<RadioButton>("NavLists").IsChecked = true; h.Layout(); check(h); }, prepare ?? Fill);

    [Fact] public void One_press_blocks_and_one_allows() => On(h =>
    {
        Assert.Equal("+wikipedia.org ?docs.oracle.com(+/javase(-/javase/games))", Tree(h.Store)); h.Click("Заблокировать wikipedia.org"); Assert.StartsWith("-wikipedia.org", Tree(h.Store)); h.Click("Разрешить wikipedia.org"); Assert.StartsWith("+wikipedia.org", Tree(h.Store));
        h.Click("Разрешить docs.oracle.com/javase/games"); Assert.EndsWith("(+/javase(+/javase/games))", Tree(h.Store)); h.Click("Разрешить spotify.exe"); Assert.All(h.Store.Rules(1).Where(r => r.Rule.Kind == RuleKind.App), r => Assert.True(r.Rule.Allow));
    });

    [Fact] public void A_site_without_a_rule_gets_one() => On(h => { Assert.Contains("остальное запрещено", h.Texts); h.Click("Разрешить docs.oracle.com"); Assert.Equal("+wikipedia.org +docs.oracle.com(+/javase(-/javase/games))", Tree(h.Store)); h.Click("Заблокировать docs.oracle.com"); Assert.Equal("+wikipedia.org -docs.oracle.com(+/javase(-/javase/games))", Tree(h.Store)); });

    [Fact] public void A_link_becomes_a_rule_of_the_chosen_width_and_colour() => On(h =>
    {
        h.Type("LinkBox", "https://docs.oracle.com/javase/tutorial/java/index.html"); Assert.Contains("Разрешить Раздел docs.oracle.com/javase/tutorial", h.Buttons); h.Click("Заблокировать Раздел docs.oracle.com/javase/tutorial"); Assert.Equal("+wikipedia.org ?docs.oracle.com(+/javase(-/javase/games -/javase/tutorial))", Tree(h.Store)); Assert.Equal("", h.Named<TextBox>("LinkBox").Text);
        h.Type("LinkBox", "https://docs.oracle.com/javase/tutorial/java/index.html"); h.Click("Разрешить Только эту страницу"); Assert.Equal("+wikipedia.org ?docs.oracle.com(+/javase(-/javase/games -/javase/tutorial(+/javase/tutorial/java/index.html)))", Tree(h.Store));
        h.Type("LinkBox", "wikipedia.org"); h.Click("Заблокировать Весь сайт wikipedia.org"); Assert.StartsWith("-wikipedia.org ", Tree(h.Store)); Assert.Equal(7, h.Store.Rules(1).Count); // the same rule with another colour
    });

    [Fact] public void An_address_is_edited_in_its_place() => On(h =>
    {
        h.Click("Изменить docs.oracle.com/javase/games"); Assert.Equal("docs.oracle.com/javase/games", h.Named<TextBox>("LinkBox").Text); Assert.Contains("Измени адрес и выбери, что разрешить или заблокировать", h.Texts); h.Type("LinkBox", "docs.oracle.com/javase/8/docs/api"); h.Click("Разрешить Раздел docs.oracle.com/javase/8"); Assert.Equal("+wikipedia.org ?docs.oracle.com(+/javase(+/javase/8))", Tree(h.Store));
        h.Click("Изменить wikipedia.org"); h.Click("Не менять"); Assert.Equal("", h.Named<TextBox>("LinkBox").Text); Assert.StartsWith("+wikipedia.org", Tree(h.Store));
    });

    [Fact] public void An_exception_inside_begins_with_the_address() => On(h =>
    {
        h.Click("Добавить исключение внутрь wikipedia.org"); Assert.Equal("wikipedia.org/", h.Named<TextBox>("LinkBox").Text); Assert.Contains("Допиши адрес внутри wikipedia.org или вставь ссылку оттуда", h.Texts); Assert.DoesNotContain(h.Buttons, b => b.StartsWith("Разрешить Весь")); /* there is nothing inside yet */ h.Type("LinkBox", "wikipedia.org/games"); Assert.DoesNotContain("Разрешить Весь сайт wikipedia.org", h.Buttons); h.Click("Заблокировать Только эту страницу"); Assert.StartsWith("+wikipedia.org(-/games)", Tree(h.Store)); Assert.Contains("Сайт, остальное разрешено", h.Texts);
    });

    [Fact] public void Inside_a_channel_there_are_only_videos_and_playlists() => On(h =>
    {
        h.Click("Добавить исключение внутрь YouTube: Lectures"); Assert.Contains("Вставь ссылку на видео, плейлист или канал: Lectures", h.Texts); h.Type("LinkBox", "https://www.youtube.com/watch?v=abc&list=PL1"); Assert.Equal(["Заблокировать Весь плейлист", "Разрешить Весь плейлист", "Заблокировать Только это видео", "Разрешить Только это видео"], h.Buttons.Where(b => b.Contains("Весь ") || b.Contains("Только ")));
        h.Click("Не менять"); h.Click("Добавить исключение внутрь youtube.com"); h.Type("LinkBox", "https://www.youtube.com/shorts/x"); Assert.Contains("Заблокировать Раздел youtube.com/shorts", h.Buttons); Assert.DoesNotContain("Заблокировать Весь сайт youtube.com", h.Buttons); h.Click("Заблокировать Раздел youtube.com/shorts"); Assert.Equal("?YouTube(+Lectures -/shorts)", Tree(h.Store));
    }, s => s.AddRule(1, new(RuleKind.Channel, "@lectures", "YouTube: Lectures")));

    [Fact] public void A_branch_is_removed_only_after_a_question() => On(h =>
    {
        h.Click("Убрать docs.oracle.com"); Assert.Equal("Убрать docs.oracle.com?", h.Named<TextBlock>("DialogTitle").Text); Assert.Equal("Вместе с ним уйдут 2 правила внутри.", h.Named<TextBlock>("DialogText").Text); h.Click("Отмена"); Assert.Equal(5, h.Store.Rules(1).Count);
        h.Click("Убрать docs.oracle.com/javase/games"); Assert.Equal(4, h.Store.Rules(1).Count); h.Click("Убрать docs.oracle.com"); Assert.Equal("Вместе с ним уйдёт 1 правило внутри.", h.Named<TextBlock>("DialogText").Text); h.Click("Убрать всё"); Assert.Equal("+wikipedia.org", Tree(h.Store)); h.Click("Убрать winword.exe"); Assert.Equal(2, h.Store.Rules(1).Count);
    });

    [Fact] public void A_program_is_added_as_soon_as_it_is_chosen() => On(h =>
    {
        var box = h.Named<ComboBox>("OpenApps"); var app = Activator.CreateInstance(typeof(App.Ui.MainWindow).GetNestedType("OpenApp", System.Reflection.BindingFlags.NonPublic)!, "Docker Desktop", new AppId("Docker Desktop.exe", "Docker Desktop"))!; box.ItemsSource = new[] { app }; h.Invoke("OnOpenAppsClosed", null, EventArgs.Empty); Assert.Equal(5, h.Store.Rules(1).Count); // closed without a choice
        box.ItemsSource = new[] { app }; box.SelectedItem = app; h.Invoke("OnOpenAppsClosed", null, EventArgs.Empty); h.Layout(); Assert.Equal(("Docker Desktop", true), (h.Store.Rules(1)[^1].Rule.Title, h.Store.Rules(1)[^1].Rule.Allow)); Assert.Empty(box.Items); h.Click("Заблокировать Docker Desktop"); Assert.False(h.Store.Rules(1)[^1].Rule.Allow); Assert.Equal(["winword.exe", "spotify.exe", "Docker Desktop"], h.Named<ItemsControl>("AppList").Items.Cast<object>().Select(x => x.ToString())); // allowed ones first
    });

    [Fact] public void On_the_stop_list_everything_is_forbidden() => On(h =>
    {
        h.Click("Стоп-список"); Hidden.Pump(60); h.Layout(); Assert.DoesNotContain(h.Buttons, b => b.StartsWith("Добавить исключение")); h.Type("LinkBox", "https://chess.com/play"); Assert.DoesNotContain(h.Buttons, b => b.StartsWith("Разрешить Весь")); h.Click("В стоп-список: Весь сайт chess.com"); Assert.Contains(h.Store.Rules(null), r => r.Rule is { Value: "chess.com", Allow: false }); int n = h.Store.Rules(null).Count; h.Click("Убрать chess.com"); Assert.Equal(n - 1, h.Store.Rules(null).Count);
    });

    [Fact] public void Lists_are_dragged_to_another_place() => On(h =>
    {
        string Order() => string.Concat(h.Store.Subjects().Select(s => s.Name[..1])); RadioButton Tab(string name) => h.Named<StackPanel>("TabPanel").Children.OfType<RadioButton>().First(t => System.Windows.Automation.AutomationProperties.GetName(t) == name); double Middle(RadioButton t) => t.TranslatePoint(new Point(0, t.ActualHeight / 2), h.Named<StackPanel>("TabPanel")).Y;
        void Drag(string name, string to, double extra) { var t = Tab(name); double from = Middle(t), end = Middle(Tab(to)) + extra; h.Invoke("BeginDrag", t, (long)t.Tag, from); for (int i = 1; i <= 8; i++) h.Invoke("DragTo", from + (end - from) * i / 8); h.Invoke("EndDrag", true); Hidden.Pump(60); h.Layout(); }
        Assert.Equal("ABCD", Order()); Drag("D", "A", -4); Assert.Equal("DABC", Order()); Drag("D", "B", 4); Assert.Equal("ABDC", Order()); Drag("A", "C", 400); Assert.Equal("BDCA", Order()); Drag("C", "C", 3); Assert.Equal("BDCA", Order());
        Assert.Equal(["B", "D", "C", "A"], h.Named<StackPanel>("TabPanel").Children.OfType<RadioButton>().Where(t => t.Tag is > 0L).Select(t => System.Windows.Automation.AutomationProperties.GetName(t))); h.Click("Полёт"); Assert.Equal("BDCA", string.Concat(h.Named<ComboBox>("SubjectBox").Items.OfType<Subject>().Select(s => s.Name[..1]))); // the home page has the same order
        h.Named<RadioButton>("NavLists").IsChecked = true; h.Layout(); var d = Tab("D"); h.Invoke("BeginDrag", d, (long)d.Tag, Middle(d)); h.Invoke("DragTo", 900.0); h.Invoke("EndDrag", false); Assert.Equal("BDCA", Order()); // a drag that was broken off changes nothing
    }, s => { s.RenameSubject(1, "A"); foreach (var n in new[] { "B", "C", "D" }) s.AddSubject(n, "star"); });

    /// <summary>What YouTube's service really answers. Run by hand: it needs the internet.</summary>
    [Fact, Trait("kind", "look")] public void YouTube_names_the_playlist_and_puts_the_video_under_its_channel() => On(h =>
    {
        const string link = "https://www.youtube.com/watch?v=aircAruvnKk&list=PLZHQObOWTQDNU6R1_67000Dx_ZCJB-3pi"; void Choose(string what, int count) { h.Type("LinkBox", link); h.Click(what); h.Until(() => h.Store.Rules(1).Count == count, what, 12); }
        Choose("Разрешить Весь плейлист", 1); Choose("Заблокировать Только это видео", 2); Assert.Equal("?YouTube(+Neural networks -But what is a neural network? | Deep learning chapter 1)", Tree(h.Store)); Choose("Разрешить Весь канал этого видео", 3); Assert.Equal("?YouTube(+3Blue1Brown(+Neural networks -But what is a neural network? | Deep learning chapter 1))", Tree(h.Store));
        Assert.All(h.Store.Rules(1).Take(2), r => Assert.Equal("@3blue1brown", r.Rule.Owner));
    }, _ => { });

    /// <summary>A picture of the page for showing it to a person.</summary>
    [Fact, Trait("kind", "look")] public void Picture() => On(h =>
    {
        h.Height = 830; h.Layout(200); var size = new Size(h.Width, h.Height); var d = new System.Windows.Media.DrawingVisual(); using (var c = d.RenderOpen()) { c.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x13, 0x0A, 0x19)), null, new Rect(size)); c.DrawRectangle(new System.Windows.Media.VisualBrush(h.Root), null, new Rect(size)); }
        var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(size.Width * 1.5), (int)(size.Height * 1.5), 144, 144, System.Windows.Media.PixelFormats.Pbgra32); b.Render(d); var png = new System.Windows.Media.Imaging.PngBitmapEncoder(); png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using var f = System.IO.File.Create(System.IO.Path.Combine(AppDriver.Shots, "lists-0.1.4.png")); png.Save(f);
    }, s =>
    {
        s.RenameSubject(1, "Introduction to Art History"); s.SetIcon(1, "satellite"); s.AddSubject("Algebra a početní příklady", "rocket"); s.AddRule(2, R(RuleKind.Site, "kurzy.example")); s.AddSubject("Physical Geography", "astronaut");
        foreach (var r in new[] { R(RuleKind.Site, "docs.oracle.com", false), R(RuleKind.Section, "docs.oracle.com/javase"), R(RuleKind.Section, "docs.oracle.com/javaee"), R(RuleKind.Section, "docs.oracle.com/database"), R(RuleKind.Page, "docs.oracle.com/database/games"  , false), new(RuleKind.Channel, "@3blue1brown", "YouTube: 3Blue1Brown"), new(RuleKind.Video, "x", "YouTube: Музыка для фона") { Allow = false, Owner = "@3blue1brown" }, new(RuleKind.Playlist, "PL1", "YouTube: Neural networks") { Owner = "@other" }, R(RuleKind.Site, "wikipedia.org"), new(RuleKind.App, "idea64.exe", "IntelliJ IDEA"), new(RuleKind.App, "obsidian.exe", "Obsidian"), new(RuleKind.App, "docker.exe", "Docker Desktop"), new(RuleKind.App, "spotify.exe", "Spotify") { Allow = false } }) s.AddRule(1, r);
    });

    [Fact] public void The_open_site_needs_the_extension() => On(h => { h.Click("Добавить открытый сайт"); Assert.Contains("Расширение Chrome не на связи, поэтому открытый сайт отсюда не виден.", h.Texts); Assert.Equal(5, h.Store.Rules(1).Count); });

    [Fact] public void A_list_with_blocked_things_only_counts_as_empty_before_the_start() => Hidden.Run(h => { h.Invoke("RefreshCheck"); Assert.StartsWith("Белый список «Мой первый список» пока пуст.", h.Named<TextBlock>("CheckList").Text); h.Store.AddRule(1, R(RuleKind.Site, "a.org")); h.Invoke("RefreshCheck"); Assert.Equal("Белый список «Мой первый список»: 0 программ, 1 адрес", h.Named<TextBlock>("CheckList").Text); }, s => s.AddRule(1, R(RuleKind.Site, "b.org", false)));
}

public class FrontPageTests
{
    static readonly AppId Chrome = new("chrome.exe", "Google Chrome");
    static SeenWindow Win(int id, string title, bool minimised = false, bool seen = true, AppId? app = null) => new(id, app ?? Chrome, title, "", new RECT(100, 100, 1100, 900), 0, 1, false, seen, false) { Minimised = minimised };
    static ChromeWindow Tab(long id, string url, string title, bool minimised = false) => new(1, id, 100, 100, 1000, 800, id * 10, new TabInfo(url, title)) { Minimised = minimised };
    static string? Front(SeenWindow[] w, params ChromeWindow[] c) => ScreenJudge.Front(w, new ChromeScreen(true, c, null, []))?.Url;

    [Fact] public void The_open_site_is_the_one_in_the_upper_window() { var tabs = new[] { Tab(1, "https://a.org", "A page"), Tab(2, "https://b.org", "B page") }; Assert.Equal("https://b.org", Front([Win(9, "Focus Rocket", app: new("FocusRocket.exe")), Win(2, "B page - Google Chrome", seen: false), Win(1, "A page - Google Chrome")], tabs)); Assert.Equal("https://a.org", Front([Win(1, "A page - Google Chrome"), Win(2, "B page - Google Chrome")], tabs)); }
    [Fact] public void A_minimised_window_is_taken_only_when_there_is_no_other() { var tabs = new[] { Tab(1, "https://a.org", "A page", true), Tab(2, "https://b.org", "B page") }; Assert.Equal("https://b.org", Front([Win(1, "A page - Google Chrome", true, false), Win(2, "B page - Google Chrome")], tabs)); Assert.Equal("https://a.org", Front([Win(1, "A page - Google Chrome", true, false)], Tab(1, "https://a.org", "A page", true))); }
    [Fact] public void An_incognito_window_tells_nothing() { Assert.Equal("https://a.org", Front([Win(5, "Secret - Google Chrome (Incognito)"), Win(1, "A page - Google Chrome", seen: false)], Tab(1, "https://a.org", "A page"))); Assert.Null(Front([Win(5, "Secret - Google Chrome (Incognito)")])); Assert.Null(Front([], Tab(1, "https://a.org", "A page"))); }
}
