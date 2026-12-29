using System.IO;
using System.Windows;
using System.Windows.Controls;
using FocusRocket.App;
using FocusRocket.App.Data;
using FocusRocket.App.Platform;
using FocusRocket.App.Scene;
using FocusRocket.App.Ui;
using FocusRocket.Core;
using Canvas = System.Windows.Controls.Canvas;

namespace FocusRocket.Tests;

/// <summary>Achievements, statistics and settings, pressed without a window on the screen.</summary>
[Collection("language")]
public class PagesTests
{
    static void Fly(Store s, double minutes, int daysAgo = 0, bool arrived = true) { var at = DateTimeOffset.Now.AddDays(-daysAgo); var d = new FlightData { SubjectId = 1, SubjectName = "Algebra", StartedAt = at, Planned = TimeSpan.FromMinutes(minutes), Studied = TimeSpan.FromMinutes(minutes), State = arrived ? FlightState.Arrived : FlightState.Broken, Reason = arrived ? null : BreakReason.Countdown }; d.SecondsByDay[at.LocalDateTime.ToString("yyyy-MM-dd")] = minutes * 60; s.Finish(d, arrived ? minutes : minutes * .3); }
    static void On(string page, Action<Hidden> check, Action<Store>? prepare = null) => Hidden.Run(h => { h.Click(Loc.T("nav." + page)); check(h); }, prepare);
    static string Plain(string s) => s.Replace('\u00A0', ' ');
    static List<string> Texts(Hidden h) => [.. h.Texts.Select(Plain)];

    [Fact] public void Achievements_show_what_is_reached_and_how_much_is_left() => On("awards", h =>
    {
        var t = Texts(h); Assert.Contains("Следующая точка: Луна. Осталось 1 ч 50 мин учёбы.", t); string today = Core.Texts.Day(DateTimeOffset.Now); Assert.Equal(2, t.Count(x => x == today)); Assert.Contains("ещё 1 ч 50 мин", t); Assert.Contains("Спутники связи", t); Assert.DoesNotContain("Комета", t);
        int luck = h.Store.Awards().Count(a => a.Code is "lark" or "guitar" or "newYear" or "cosmonautics" or "smallStep" or "sputnik"); /* it depends on the day of this check */ Assert.Equal(4 + luck, t.Count(x => x == "Получена " + today)); /* the first flight, a clean one, a long one and a comeback */ Assert.Equal(15 - luck, t.Count(x => x == "Пока нет")); Assert.Contains($"Открыто {6 + luck} из 67", t);
        foreach (string text in new[] { "За концентрацию", "Полёты", "1 из 10", "Без отвлечений", "1 из 6", "Время", "1 из 13", "Помодоро", "0 из 5", "Предметы", "Особые случаи", $"{1 + luck} из 9", "3 из 57".Replace("3", Route.Meetings.Count(m => m.Points <= h.Store.Points()).ToString()), "Сейчас 1 из 10", "Сейчас 1 ч 40 мин из 1 ч 48 мин", "Сейчас 1 ч 40 мин из 8 ч", "Сейчас 1 ч 40 мин из 10 ч", "Сейчас 1 из 3", "10 полётов без предупреждений" }) Assert.Contains(text, t);
        var gifts = Hidden.All(h.Root).OfType<GiftView>().ToList(); Assert.Equal(48, gifts.Count); Assert.Equal(2, Hidden.All(h.Root).OfType<RouteMapView>().Count()); // what is not earned yet is a shadow of one colour
    }, s => { Fly(s, 0, 1, false); Fly(s, 100); });

    [Fact] public void A_new_person_sees_the_whole_route_as_question_marks() => On("awards", h => { var t = Texts(h); Assert.Contains("Следующая точка: Край космоса. Осталось 25 мин учёбы.", t); Assert.Equal(48, t.Count(x => x == "Пока нет")); Assert.Contains("Открыто 0 из 67", t); Assert.All(Route.Meetings, m => Assert.DoesNotContain(m.Name, t)); Assert.All(Route.Stops, s => Assert.Contains(s.Name, t)); Assert.Equal(57, Hidden.All(h.Root).OfType<SignView>().Count(v => !v.Open)); });

    [Fact] public void Statistics_of_this_week_the_last_one_and_all_the_time() => On("stats", h =>
    {
        var t = Texts(h); Assert.Contains("Эта неделя", t); Assert.Contains("1 ч 15 мин", t); Assert.Contains("1 из 2", t); Assert.Contains("очков потеряно из-за 1 срыва", t); Assert.Contains("17,5", t); Assert.Contains("Лишнее окно", t); Assert.Contains("Предупреждений не было.", t);
        h.Click("Неделей раньше"); t = Texts(h); Assert.Contains("Прошлая неделя", t); Assert.Contains("30 мин", t); Assert.Contains("1 из 1", t); Assert.Contains("очков потеряно, срывов не было", t); Assert.DoesNotContain("Неделей раньше", h.Buttons); h.Click("Неделей позже"); Assert.Contains("Эта неделя", Texts(h)); Assert.DoesNotContain("Неделей позже", h.Buttons);
        h.Click("Всё время"); t = Texts(h); Assert.Contains("1 ч 45 мин", t); Assert.Contains("2 из 3", t); Assert.Contains("Учёба по неделям", t); Assert.DoesNotContain("Неделей раньше", h.Buttons);
    }, s => { Fly(s, 30, 7); Fly(s, 50); Fly(s, 25, 0, false); });

    [Fact] public void After_a_quiet_week_the_page_opens_where_the_study_was() => On("stats", h => { Assert.Contains("Прошлая неделя", Texts(h)); h.Click("Неделей позже"); Assert.Contains("На этой неделе полётов не было.", Texts(h)); }, s => Fly(s, 30, 7));
    [Fact] public void Statistics_without_flights_explain_themselves() => On("stats", h => { Assert.Contains(Loc.T("stats.none"), h.Texts); h.Click("Всё время"); Assert.Contains(Loc.T("stats.none"), h.Texts); });

    [Fact] public void Language_changes_at_once_and_is_remembered() => On("settings", h => { h.Speak("English"); Assert.Contains("Settings", h.Texts); Assert.Contains("Animations", h.Texts); Assert.Equal("en", h.Store.Setting("language")); h.Click("Lists"); Assert.Contains("Allow lists", h.Texts); h.Click("Settings"); h.Speak("Русский"); Assert.Contains("Анимации", h.Texts); });

    /// <summary>The help stays open until the extension answers. When it has answered long ago, the help is opened on purpose and nothing closes it.</summary>
    [Fact] public void The_help_about_Chrome_closes_by_itself_only_once() => On("settings", h =>
    {
        var page = h.Named<SettingsPage>("SettingsPage"); bool Help() => h.Named<UIElement>("DialogShade").Visibility == Visibility.Visible; Assert.Contains("Не на связи. Без него Chrome в полёте под запретом", Texts(h)); h.Click("Как поставить"); page.Look(); Assert.True(Help());
        using var chrome = new System.Net.WebSockets.ClientWebSocket(); chrome.Options.SetRequestHeader("Origin", "chrome-extension://" + ChromeLink.ExtensionId); var link = Task.Run(() => chrome.ConnectAsync(new Uri($"ws://127.0.0.1:{h.Controller.Chrome.Port}/chrome"), default)); h.Until(() => h.Controller.Chrome.Connected, "the extension is connected"); page.Look(); h.Layout(); Assert.False(Help()); Assert.Contains("На связи", Texts(h));
        h.Click("Как поставить"); page.Look(); Assert.True(Help()); Press(h, "DialogNo"); Assert.False(Help()); link.Wait(1000); chrome.Abort();
    });

    [Fact] public void Sound_and_motion_are_switched_and_remembered() => On("settings", h =>
    {
        var c = h.Controller; Assert.Equal((true, 60), (c.SoundOn, c.Volume)); h.Click("Звук"); Assert.Equal((false, 60), (c.SoundOn, c.Volume)); Assert.DoesNotContain("Проверить", h.Buttons); h.Click("Звук"); Assert.Contains("Проверить", h.Buttons); h.Inside<Slider>("SettingsPage", "Volume").Value = 85; Assert.Equal((true, 85, "85", "on"), (c.SoundOn, c.Volume, h.Store.Setting("volume"), h.Store.Setting("sound"))); Assert.Contains("85 %", Texts(h));
        Assert.Equal(0, c.Sounds.Volume); /* the tests are always silent */ Assert.True(Motion.Allowed); h.Click("Анимации"); Assert.False(Motion.Allowed); Assert.Equal("off", h.Store.Setting("motion")); h.Click("Анимации"); Assert.True(Motion.Allowed);
    });

    [Fact] public void Keys_are_changed_only_to_possible_and_free_ones() => On("settings", h =>
    {
        var p = h.Named<SettingsPage>("SettingsPage"); string Note() => h.Inside<TextBlock>("SettingsPage", "KeysNote").Text; Assert.Contains("Ctrl + Alt + Backspace", h.Buttons); Assert.DoesNotContain("Вернуть обычные", h.Buttons);
        h.Click("Ctrl + Alt + Backspace"); Assert.Contains("Нажми новые клавиши…", h.Buttons); p.Choose(new(4, 0x86)); Assert.StartsWith("Нужно вместе с Ctrl или Alt", Note()); Assert.Contains("Нажми новые клавиши…", h.Buttons);
        p.Choose(new(7, 0x86)); h.Layout(); Assert.Contains("Ctrl + Alt + Shift + F23", h.Buttons); Assert.Equal((new Hotkey(7, 0x86), "7,134"), (h.Controller.Keys, h.Store.Setting("keys"))); Assert.Equal("Работают в полёте, в любой программе", Note());
        Assert.True(new Hotkey(7, 0x85).Take(0, 5)); try { p.Choose(new(7, 0x85)); h.Layout(); Assert.Equal("Ctrl + Alt + Shift + F22 уже занято другой программой", Note()); Assert.Equal(new Hotkey(7, 0x86), h.Controller.Keys); } finally { Native.UnregisterHotKey(0, 5); }
        h.Again(); h.Click("Настройки"); Assert.Contains("Ctrl + Alt + Shift + F23", h.Buttons);
        // What the person presses, one key after another
        p = h.Named<SettingsPage>("SettingsPage"); void Press(System.Windows.Input.Key k, System.Windows.Input.ModifierKeys held) { p.Catch(k, held); h.Layout(); } const System.Windows.Input.ModifierKeys ctrl = System.Windows.Input.ModifierKeys.Control, alt = System.Windows.Input.ModifierKeys.Alt, shift = System.Windows.Input.ModifierKeys.Shift;
        h.Click("Ctrl + Alt + Shift + F23"); Press(System.Windows.Input.Key.LeftCtrl, ctrl); Press(System.Windows.Input.Key.LeftShift, ctrl | shift); Assert.Contains("Нажми новые клавиши…", h.Buttons); Press(System.Windows.Input.Key.F24, ctrl | alt | shift); Assert.Contains("Ctrl + Alt + Shift + F24", h.Buttons); h.Click("Ctrl + Alt + Shift + F24"); Press(System.Windows.Input.Key.Escape, default); Assert.Contains("Ctrl + Alt + Shift + F24", h.Buttons); h.Click("Вернуть обычные"); Assert.Equal(Hotkey.Usual, h.Controller.Keys); Assert.DoesNotContain("Вернуть обычные", h.Buttons);
    });

    [Theory] [InlineData(3u, 8u, "Ctrl + Alt + Backspace")] [InlineData(2u, 0x41u, "Ctrl + A")] [InlineData(5u, 0x70u, "Alt + Shift + F1")] [InlineData(2u, 0x20u, "Ctrl + Space")] [InlineData(1u, 0x65u, "Alt + Num 5")] [InlineData(6u, 0x25u, "Ctrl + Shift + ←")] public void Keys_have_the_names_from_the_keyboard(uint m, uint k, string name) { var h = new Hotkey(m, k); Assert.Equal(name, h.Name); Assert.Equal(h, Hotkey.Read(h.Saved)); }
    [Fact] public void Spoiled_settings_do_no_harm() { Assert.All(new[] { null, "", "3", "x,y", "4,65", "0,8", "3,0" }, s => Assert.Null(Hotkey.Read(s))); Hidden.Run(h => Assert.Equal((Hotkey.Usual, 60, true), (h.Controller.Keys, h.Controller.Volume, h.Controller.SoundOn)), s => { s.SetSetting("keys", "rubbish"); s.SetSetting("volume", "loud"); }); }

    // ---- the introduction ----

    static bool Shown(Hidden h) => h.Named<UIElement>("Tour").Visibility == Visibility.Visible;

    /// <summary>Where a part of the window is, in the coordinates of the introduction.</summary>
    static Rect Place(Hidden h, FrameworkElement e) => e.TransformToVisual(h.Named<UIElement>("Tour")).TransformBounds(new(0, 0, e.ActualWidth, e.ActualHeight));
    static T Tour<T>(Hidden h, string name) where T : class => h.Inside<T>("Tour", name);
    static string Page(Hidden h) => new[] { "HomePage", "ListsPage", "SettingsPage", "AwardsPage", "StatsPage" }.Single(p => h.Named<UIElement>(p).Visibility == Visibility.Visible);

    /// <summary>Check 68: the person is taken to every page, the arrow points at the real thing, and nothing covers it.</summary>
    [Fact] public void A_new_person_is_led_through_the_program_once() => Hidden.Run(h =>
    {
        var told = new List<string>(); var seen = new List<(string Step, string Page)>(); Assert.True(Shown(h));
        for (int i = 0; i < TourView.Steps.Length; i++)
        {
            string step = TourView.Steps[i]; Assert.Equal(Loc.T("tour." + step), Tour<TextBlock>(h, "TitleText").Text); told.AddRange(Texts(h)); seen.Add((step, Page(h))); Assert.Equal(i > 0, h.Buttons.Contains("Назад")); Assert.Equal(step == "hello", Tour<UIElement>(h, "Languages").Visibility == Visibility.Visible);
            var card = Place(h, Tour<Border>(h, "Card")); Assert.True(new Rect(0, 0, h.Width, h.Height).Contains(card), $"{step}: the card is outside, {card}"); bool alone = step is "hello" or "flight"; Assert.Equal(alone, Tour<UIElement>(h, "Arrow").Visibility != Visibility.Visible);
            if (!alone)
            {
                FrameworkElement[] things = step switch { "lists" => [h.Named<FrameworkElement>("NavLists")], "apps" => [h.Named<FrameworkElement>("AddAppPanel")], "sites" => [h.Named<FrameworkElement>("AddSitePanel")], "tree" => [h.Named<FrameworkElement>("SiteArea")], "stop" => [h.Named<StackPanel>("TabPanel").Children.OfType<RadioButton>().Single(t => t.Tag is null)], "chrome" => [h.Inside<FrameworkElement>("SettingsPage", "ChromeLine")], "awards" => [h.Named<FrameworkElement>("NavAwards"), h.Named<FrameworkElement>("NavStats")], _ => [h.Named<FrameworkElement>("Dock")] };
                var cover = Tour<System.Windows.Shapes.Path>(h, "Cover").Data; var arrow = Place(h, Tour<FrameworkElement>(h, "Arrow"));
                foreach (var thing in things) { var r = Place(h, thing); Assert.False(cover.FillContains(new Point(r.X + r.Width / 2, r.Y + r.Height / 2)), $"{step}: the thing is covered"); Assert.False(card.IntersectsWith(r), $"{step}: the card {card} is over the thing {r}"); Assert.False(arrow.IntersectsWith(r), $"{step}: the arrow is over the thing"); }
                Assert.False(arrow.IntersectsWith(card), $"{step}: the arrow is over the card"); Assert.True(cover.FillContains(new Point(card.X + 5, card.Y + 5)), step); var ring = Place(h, Tour<FrameworkElement>(h, "Ring")); ring.Inflate(80, 80); Assert.True(ring.IntersectsWith(arrow), $"{step}: the arrow is far away");
            }
            if (i < TourView.Steps.Length - 1) h.Click("Дальше");
        }
        Assert.Equal([("hello", "HomePage"), ("lists", "HomePage"), ("apps", "ListsPage"), ("sites", "ListsPage"), ("tree", "ListsPage"), ("stop", "ListsPage"), ("chrome", "SettingsPage"), ("awards", "HomePage"), ("flight", "HomePage"), ("start", "HomePage")], seen);
        Assert.All(new[] { "Начнём со списков", "Зелёное можно, красное нельзя", "Стоп-список", "Расширение для Chrome", "Первые два полёта пробные: лишнее окно их не сорвёт." }, t => Assert.Contains(t, told)); Assert.DoesNotContain("Пропустить", h.Buttons);
        for (int i = 0; i < 4; i++) h.Click("Назад"); Assert.Equal("Стоп-список", h.Named<TextBlock>("FixedName").Text); h.Click("Назад"); Assert.NotEqual("", h.Named<TextBox>("NameBox").Text); Assert.Equal("", h.Named<TextBlock>("FixedName").Text); /* back from the stop list to the list of the person */ for (int i = 0; i < 5; i++) h.Click("Дальше");
        h.Click("Понятно"); Assert.False(Shown(h)); Assert.Equal("HomePage", Page(h)); Assert.Equal("done", h.Store.Setting("tour")); h.Again(); h.Layout(); Assert.False(Shown(h)); h.Click("Настройки"); h.Click("Показать ещё раз"); Assert.True(Shown(h)); Assert.Contains("Добро пожаловать на борт", h.Texts);
    }, s => s.SetSetting("tour", "new"));

    /// <summary>What the arrow points at works at once: the tab opens the lists, a program can be added, and «Старт» starts.</summary>
    [Fact] public void The_person_can_press_what_the_arrow_points_at() => Hidden.Run(h =>
    {
        string Title() => Tour<TextBlock>(h, "TitleText").Text; h.Click("Дальше"); h.Click("Списки"); Assert.Equal("Добавь программы", Title()); Assert.Equal("ListsPage", Page(h)); h.Click("Дальше"); h.Type("LinkBox", "wikipedia.org"); h.Click("Разрешить Весь сайт wikipedia.org"); Assert.Single(h.Store.Rules(1)); Assert.Equal("Добавь сайты", Title()); var card = Place(h, Tour<Border>(h, "Card")); Assert.False(card.IntersectsWith(Place(h, h.Named<FrameworkElement>("AddSitePanel"))));
        h.Click("Дальше"); h.Click("Дальше"); h.Click("Дальше"); h.Click("Как поставить"); Assert.Contains("Скопировать путь", h.Buttons); Press(h, "DialogNo"); Assert.Equal("Расширение для Chrome", Title()); Assert.Contains("Не на связи. Без него Chrome в полёте под запретом", Texts(h)); for (int i = 0; i < 3; i++) h.Click("Дальше"); Assert.Equal("Можно лететь", Title()); h.Click("Старт"); Assert.False(Shown(h)); Assert.Equal("done", h.Store.Setting("tour"));
    }, s => s.SetSetting("tour", "new"));

    [Fact] public void It_can_be_skipped_and_read_in_another_language() => Hidden.Run(h => { h.Speak("English"); Assert.Contains("Welcome aboard", h.Texts); Assert.Equal("en", h.Store.Setting("language")); h.Click("Next"); h.Click("Next"); Assert.Contains("Add apps", h.Texts); h.Click("Skip"); Assert.False(Shown(h)); Assert.Equal(("ListsPage", "done"), (Page(h), h.Store.Setting("tour"))); }, s => s.SetSetting("tour", "new"));
    [Fact] public void Those_who_have_flown_are_not_taught() => Hidden.Run(h => Assert.False(Shown(h)), s => { s.SetSetting("tour", "new"); Fly(s, 10); });

    [Fact] public void The_journal_is_cleared_after_a_question() => On("settings", h =>
    {
        Assert.Contains("В нём 2 записи", Texts(h)); h.Click("Очистить"); h.Click("Отмена"); Assert.Equal(2, h.Store.JournalLines()); h.Click("Очистить"); h.Named<Button>("DialogYes").RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); h.Layout(); Assert.Equal(0, h.Store.JournalLines()); Assert.Contains("Сейчас он пуст", Texts(h)); Assert.DoesNotContain("Очистить", h.Buttons);
    }, s => { for (int i = 0; i < 2; i++) s.AddViolation(Guid.NewGuid(), "Telegram", DateTimeOffset.Now, 2, "cleared"); });

    [Fact] public void A_copy_replaces_everything_only_after_a_yes() => On("settings", h =>
    {
        var p = h.Named<SettingsPage>("SettingsPage"); string copy = Path.Combine(h.Store.Folder, "mine.db"); File.Copy(Directory.GetFiles(h.Store.Copies).Single(), copy); Fly(h.Store, 10); h.Store.AddSubject("Fyzika", "comet"); p.Offer(copy); h.Layout(); Assert.Contains(Texts(h), t => t.Contains("В копии: 1 список, 1 полёт, очков 30.") && t.Contains("Сейчас: 2 списка, 2 полёта, очков 40.")); h.Click("Отмена"); Assert.Equal(40, h.Store.Points());
        p.Offer(copy); h.Layout(); h.Click("Взять из копии"); Assert.Equal((30.0, 1), (h.Store.Points(), h.Store.Subjects().Count)); h.Click("Полёт"); Assert.Contains("На пути к МКС", h.Texts); File.WriteAllText(copy, "hello"); p.Offer(copy); h.Layout(); Assert.Contains("Этот файл не подходит", h.Texts); Assert.DoesNotContain("Отмена", h.Buttons); h.Click("Закрыть");
    }, s => Fly(s, 30));

    static void Press(Hidden h, string button) { h.Named<Button>(button).RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); h.Layout(); }

    /// <summary>The person is asked twice, and nothing happens before the second yes. The buttons change places, so a double click cannot answer both questions.</summary>
    [Fact] public void Progress_is_reset_only_after_two_questions() => On("settings", h =>
    {
        var row = h.Named<WrapPanel>("DialogButtons").Children; Assert.Contains("2 полёта, очков 250", Texts(h)); h.Click("Сбросить…"); Assert.Contains("Сбросить прогресс?", h.Texts); Assert.Same(h.Named<Button>("DialogYes"), row[0]); Press(h, "DialogNo"); Assert.Equal(250, h.Store.Points());
        h.Click("Сбросить…"); Press(h, "DialogYes"); Assert.Contains("Точно начать с нуля?", h.Texts); Assert.Contains(Texts(h), t => t.StartsWith("Пропадёт: 2 полёта, очков 250.")); Assert.Same(h.Named<Button>("DialogNo"), row[0]); Assert.Equal(250, h.Store.Points()); Press(h, "DialogNo"); Assert.Equal((250.0, Visibility.Collapsed), (h.Store.Points(), h.Named<UIElement>("DialogShade").Visibility));
        h.Click("Сбросить…"); Press(h, "DialogYes"); Press(h, "DialogYes"); Assert.Equal(0, h.Store.Points()); Assert.Contains("Полётов ещё не было", h.Texts); Assert.DoesNotContain("Сбросить…", h.Buttons); h.Click("Полёт"); Assert.Contains("На пути к краю космоса", h.Texts); Assert.Equal(0, Skin.Leg); h.Click("Статистика"); Assert.Contains(Loc.T("stats.none"), h.Texts);
        h.Click("Списки"); h.Click("Удалить"); Assert.Same(h.Named<Button>("DialogYes"), row[0]); Assert.Same(h.Window.FindResource("Primary"), h.Named<Button>("DialogYes").Style); // other questions look as before
    }, s => { s.AddSubject("Fyzika", "comet"); Fly(s, 50); Fly(s, 200); });

    [Fact] public void Trouble_with_the_copy_keeps_the_progress() => On("settings", h => { Directory.Delete(h.Store.Copies, true); File.WriteAllText(h.Store.Copies, ""); h.Click("Сбросить…"); Press(h, "DialogYes"); Press(h, "DialogYes"); Assert.Contains("Прогресс не сброшен", h.Texts); h.Click("Закрыть"); Assert.Equal(50, h.Store.Points()); }, s => Fly(s, 50));

    [Fact] public void The_result_shows_what_is_new() => Hidden.Run(h =>
    {
        var r = new FlightResult(true, null, "", 50, 50, 40, 90, [], 1, false) { Awards = ["iss", "clean"] }; void Show(FlightResult x) { h.Invoke("Show", h.Named<UIElement>("ResultPage")); h.Invoke("FillResult", x); h.Layout(); } Show(r); var t = Texts(h); Assert.Contains("Новые ачивки", t); Assert.Contains("МКС", t); Assert.Contains("Чистый полёт", t); Assert.Contains(t, x => x.StartsWith("На высоте 36 тысяч километров"));
        Show(r with { Arrived = false, Reason = BreakReason.Stopped, Awards = [], After = 55 }); t = Texts(h); Assert.DoesNotContain("Новые ачивки", t); Assert.Contains(t, x => x.Contains("получишь ачивку «Возвращение»")); Assert.DoesNotContain(t, x => x.StartsWith("На высоте"));
        h.Click("Статистика"); Assert.True(h.Named<RadioButton>("NavStats").IsChecked);
    });

    [Fact] public void Colours_of_the_window_follow_the_route() { try { Hidden.Run(h => { Assert.Equal(3, Skin.Leg); Assert.Equal(System.Windows.Media.Color.FromRgb(0x0B, 0x18, 0x22), ((System.Windows.Media.SolidColorBrush)h.Window.FindResource("Panel")).Color); Assert.Contains("Юпитер", h.Texts); Assert.Contains("630 млн км", Texts(h)); Assert.Equal(7, h.Named<Canvas>("Hints").Children.OfType<Border>().Count(b => b.Tag is Mark)); }, s => Fly(s, 1500)); } finally { Hidden.Run(h => Assert.Equal(0, Skin.Leg)); } }

    static List<string> Tips(Hidden h, bool circles) => [.. h.Named<Canvas>("Hints").Children.OfType<Border>().Where(b => b.Tag is Mark == circles).Select(b => Plain((string)b.ToolTip))];
    [Fact] public void Circles_on_the_path_tell_what_they_are() => Hidden.Run(h => Assert.Equal(["Край космоса\n100 км от Земли\nЗдесь проходит линия Кармана, 100 километров. Выше воздуха почти нет, и крылья не держат.", "Неизвестная точка\nЕщё 30 мин учёбы", "Неизвестная точка\nЕщё 44 мин учёбы"], Tips(h, true).Take(3)), s => Fly(s, 30));

    /// <summary>The scene is made aside, so its things come a moment later.</summary>
    static void Ready(Hidden h, Func<List<string>, bool> tips, string what) => h.Until(() => tips(Tips(h, false)), what);

    /// <summary>What was earned stands on the main screen, and the mouse finds out what it is.</summary>
    [Fact] public void Things_of_the_scene_follow_the_achievements() => Hidden.Run(h =>
    {
        Ready(h, t => t.Count(x => x.StartsWith("Первый полёт\nПервый полёт, который дошёл до конца\nВ 1965 году")) == 1 && t.Count(x => x.StartsWith("Чистый полёт\nПолёт без единого предупреждения\nНа всём небе")) == 1, "the first two things"); var space = h.Named<PanoramaView>("Space"); Assert.Equal(["clean", "first", "space"], space.Earned.Except(["lark", "guitar", "newYear", "cosmonautics", "smallStep", "sputnik"]).Distinct().Order());
        Fly(h.Store, 90); h.Invoke("ShowHome"); h.Layout(); Ready(h, t => t.Exists(x => x.StartsWith("МКС\n400 км от Земли\nСтанция облетает")) && t.Exists(x => x.StartsWith("Телескоп «Чандра»\nОн видит")) && t.Exists(x => x.StartsWith("Дальний рейс\nЗавершённый полёт от полутора часов\nПолярная крачка")) && t.Exists(x => x.StartsWith("108 минут\n1 ч 48 мин учёбы за день\nКорабль «Восток»")), "what the second flight has brought"); Assert.DoesNotContain(Tips(h, false), t => t.StartsWith("Черепахи"));
        h.Controller.ResetProgress(); h.Invoke("OnDataReplaced"); h.Click("Полёт"); Ready(h, t => t.Count == 0, "everything is gone"); Assert.Empty(space.Earned);
    }, s => Fly(s, 30));

    // ---- the screens the rocket has left ----

    const string Before = "Предыдущий экран", After = "Следующий экран", ToRocket = "Вернуться к ракете";
    /// <summary>One flight a day, always at nine in the morning, the last one yesterday: so the achievements for a day do not depend on the hour of the check.</summary>
    static void Fly(Store s, params (double Minutes, int Rounds)[] flights) => History.Write(s.Folder, flights.Select((f, i) => History.Fly(DateTime.Today.AddDays(i - flights.Length).AddHours(9), f.Minutes, true, 3, f.Rounds)).ToList());
    static string[] Focus(Hidden h) => [.. h.Named<PanoramaView>("Space").Earned.Where(Awards.Focus.Contains).Except(["lark", "guitar", "newYear", "cosmonautics", "smallStep", "sputnik"]).Order()];

    /// <summary>Two flights, the second one over the Moon: what the first one has brought stays with the Earth, and the new screen begins empty.</summary>
    [Fact] public void Every_screen_keeps_its_own_things_and_can_be_opened_again() => Hidden.Run(h =>
    {
        void Now() { Assert.Contains("На пути к Марсу", h.Texts); Assert.Contains("Марс", h.Texts); Assert.Equal(1, Skin.Leg); Assert.NotNull(h.Named<PanoramaView>("Space").Position); Assert.DoesNotContain(ToRocket, h.Buttons); Assert.DoesNotContain(After, h.Buttons); /* what is ahead stays a surprise */ Assert.Contains(Before, h.Buttons); }
        void Past() { Assert.Contains("Земля — Луна", h.Texts); Assert.Contains("Луна", h.Texts); Assert.Contains("Пройдено " + Plain(Core.Texts.Day(DateTimeOffset.Now.AddDays(-1))), Texts(h)); Assert.Equal(0, Skin.Leg); Assert.Null(h.Named<PanoramaView>("Space").Position); Assert.Contains(ToRocket, h.Buttons); Assert.Contains(After, h.Buttons); Assert.DoesNotContain(Before, h.Buttons); Assert.DoesNotContain(h.Texts, t => t.StartsWith("До Марса")); }
        Now(); Assert.Empty(Focus(h)); Ready(h, t => t.Exists(x => x.StartsWith("Телескоп «Джеймс Уэбб»")) && t.Exists(x => x == "Земля") && !t.Exists(x => x.StartsWith("Первый полёт")) && !t.Exists(x => x.StartsWith("МКС")), "only what belongs to the way to Mars"); Assert.Equal("Дальше ракета ещё не летала", h.Named<Button>("Later").ToolTip); Assert.Equal("Предыдущий экран\nЗемля — Луна", h.Named<Button>("Earlier").ToolTip);
        h.Click(Before); Past(); Assert.Equal(["first", "gagarin", "lettuce", "marathon", "tern", "tomato"], Focus(h)); Ready(h, t => new[] { "Первый полёт", "Марафон", "Первый помидор", "Космический салат", "МКС", "Черепахи" }.All(n => t.Exists(x => x.StartsWith(n))) && !t.Exists(x => x.StartsWith("Телескоп «Джеймс Уэбб»")), "everything from the way to the Moon"); Assert.Equal(6, Tips(h, true).Count); Assert.DoesNotContain(Tips(h, true), t => t.StartsWith("Неизвестная точка")); Assert.Equal("Следующий экран\nЛуна — Марс", h.Named<Button>("Later").ToolTip);
        h.Click("25"); Past(); h.Click(After); Now(); Assert.Empty(Focus(h)); h.Click(Before); Past(); h.Click(ToRocket); Now(); // another plan for the next flight does not turn the page
        // Everywhere else and at the start of a flight the rocket is where it is
        foreach (string page in new[] { "Списки", "Ачивки", "Статистика", "Настройки" }) { h.Click(Before); Past(); h.Click(page); Assert.Equal(1, Skin.Leg); h.Click("Полёт"); Now(); } h.Click(Before); h.Named<RadioButton>("NavFlight").RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); h.Layout(); Now();
        h.Click(Before); Past(); h.Click("Старт"); Now(); Assert.Equal(250, h.Store.Points());
    }, s => Fly(s, (150, 6), (100, 4)));

    [Fact] public void Before_the_Moon_there_is_nothing_to_go_back_to() => Hidden.Run(h => { Assert.DoesNotContain(Before, h.Buttons); Assert.DoesNotContain(After, h.Buttons); Assert.Equal(Visibility.Collapsed, h.Named<UIElement>("Pager").Visibility); }, s => Fly(s, 209));

    /// <summary>From the end of the route back to the Earth and forward again, in every language: each screen once, and no title lies over the place it is about, even in the smallest window.</summary>
    [Theory] [InlineData("ru")] [InlineData("en")] [InlineData("cs")] public void All_screens_can_be_turned_over_like_pages(string code) => Hidden.Run(h =>
    {
        Loc.Use(code); h.Width = 1064; h.Height = 581; h.Layout(); var title = h.Named<TextBlock>("WayTitle"); var space = h.Named<PanoramaView>("Space"); string before = Loc.T("home.earlier"), after = Loc.T("home.later"); int last = Legs.Count - 1;
        void On(int leg) { Assert.Equal((leg, leg), (Skin.Leg, space.Leg)); if (leg < last) Assert.Equal(Legs.Name(leg), title.Text); Assert.Contains(Legs.Goal(leg).Name, h.Texts); Assert.Equal((leg > 0, leg < last, leg < last), (h.Buttons.Contains(before), h.Buttons.Contains(after), h.Buttons.Contains(Loc.T("home.toRocket")))); Fits(); }
        void Fits() { double right = title.TranslatePoint(new(title.ActualWidth, 0), h.Root).X; Assert.True(right < space.GoalLeft, $"{code}: «{title.Text}» ends at {right:0}, the goal begins at {space.GoalLeft:0}"); }
        On(last); for (int leg = last - 1; leg >= 0; leg--) { h.Click(before); On(leg); } for (int leg = 1; leg <= last; leg++) { h.Click(after); On(leg); }
        foreach (var s in Route.Stops.Skip(1)) { title.Text = Loc.T("home.way", s.To); h.Invoke("FitTitle"); h.Layout(5); Fits(); } // the titles of the way itself have the same buttons before them
    }, s => Fly(s, 77000));

    /// <summary>When several things share a place, the text is about the one that is there at this moment.</summary>
    [Fact] public void The_text_follows_what_stands_there_now() => Hidden.Run(h =>
    {
        Ready(h, t => t.Count >= 8, "the things"); var space = h.Named<PanoramaView>("Space"); var shared = space.Standing().ToList(); var fresh = typeof(PanoramaView).GetProperty("Fresh")!; var hints = h.Named<Canvas>("Hints").Children.OfType<Border>().Where(b => b.Tag is not Mark).ToList(); Assert.Equal(shared.Count, hints.Count);
        var earned = h.Store.Awards().Select(a => a.Code).Where(Awards.Focus.Contains).ToList(); Assert.InRange(earned.Count, 40, 48); foreach (string code in earned.Where(c => Gifts.Station([c]) is null && Gifts.Grown(c, earned) == c))
        {
            space.Fresh = new HashSet<string> { code }; foreach (var hint in hints) hint.RaiseEvent((RoutedEventArgs)Activator.CreateInstance(typeof(ToolTipEventArgs), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, [true], null)!); Assert.True(hints.Exists(b => ((string)b.ToolTip).StartsWith(Awards.Name(code) + "\n")), code + " is not among\n" + string.Join("\n", hints.Select(b => ((string)b.ToolTip).Split('\n')[0])));
        }
    }, s => History.Write(s.Folder, Awards.Feats.SelectMany(f => { var (before, last) = History.Way(f); return before.Append(last); }).Select(f => f with { Points = .1 })));

    /// <summary>A new version knows more achievements: what the flights so far have earned sparkles at the first start, and only then.</summary>
    [Fact] public void New_achievements_for_old_flights_are_shown_at_the_first_start()
    {
        Hidden.Run(h => { Assert.Contains("pilot", h.Store.News); Assert.Equal(h.Store.News, h.Named<PanoramaView>("Space").Fresh); h.Click("Ачивки"); var t = Texts(h); Assert.Contains("Пилот", t); Assert.Contains("Получена " + Plain(Core.Texts.Day(History.Way(Awards.Feats.First(f => f.Code == "pilot")).Last.Ended)), t); }, s => { var (before, last) = History.Way(Awards.Feats.First(f => f.Code == "pilot")); History.Write(s.Folder, [.. before, last]); });
        Hidden.Run(h => { Assert.Empty(h.Store.News); Assert.Empty(h.Named<PanoramaView>("Space").Fresh); }, s => Fly(s, 30));
    }
}
