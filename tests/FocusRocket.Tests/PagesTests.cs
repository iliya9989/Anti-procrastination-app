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
        var t = Texts(h); Assert.Contains("Следующая точка: Луна. Осталось 1 ч 50 мин учёбы.", t); string today = Core.Texts.Day(DateTimeOffset.Now); Assert.Equal(2, t.Count(x => x == today)); Assert.Contains("ещё 1 ч 50 мин", t); Assert.Contains("Спутники связи", t); Assert.DoesNotContain("Комета", t); Assert.Equal(3, t.Count(x => x == "Получена " + today)); Assert.Equal(1, t.Count(x => x == "Пока нет")); // the first flight, a clean one and a comeback, but not five in a row
    }, s => { Fly(s, 0, 1, false); Fly(s, 100); });

    [Fact] public void A_new_person_sees_the_whole_route_as_question_marks() => On("awards", h => { var t = Texts(h); Assert.Contains("Следующая точка: Край космоса. Осталось 25 мин учёбы.", t); Assert.Equal(4, t.Count(x => x == "Пока нет")); Assert.All(Route.Meetings, m => Assert.DoesNotContain(m.Name, t)); Assert.Equal(13, Hidden.All(h.Root).OfType<SignView>().Count(v => !v.Open)); });

    [Fact] public void Statistics_of_this_week_the_last_one_and_all_the_time() => On("stats", h =>
    {
        var t = Texts(h); Assert.Contains("Эта неделя", t); Assert.Contains("1 ч 15 мин", t); Assert.Contains("1 из 2", t); Assert.Contains("очков потеряно из-за 1 срыва", t); Assert.Contains("17,5", t); Assert.Contains("Лишнее окно", t); Assert.Contains("Предупреждений не было.", t);
        h.Click("Неделей раньше"); t = Texts(h); Assert.Contains("Прошлая неделя", t); Assert.Contains("30 мин", t); Assert.Contains("1 из 1", t); Assert.Contains("очков потеряно, срывов не было", t); Assert.DoesNotContain("Неделей раньше", h.Buttons); h.Click("Неделей позже"); Assert.Contains("Эта неделя", Texts(h)); Assert.DoesNotContain("Неделей позже", h.Buttons);
        h.Click("Всё время"); t = Texts(h); Assert.Contains("1 ч 45 мин", t); Assert.Contains("2 из 3", t); Assert.Contains("Учёба по неделям", t); Assert.DoesNotContain("Неделей раньше", h.Buttons);
    }, s => { Fly(s, 30, 7); Fly(s, 50); Fly(s, 25, 0, false); });

    [Fact] public void After_a_quiet_week_the_page_opens_where_the_study_was() => On("stats", h => { Assert.Contains("Прошлая неделя", Texts(h)); h.Click("Неделей позже"); Assert.Contains("На этой неделе полётов не было.", Texts(h)); }, s => Fly(s, 30, 7));
    [Fact] public void Statistics_without_flights_explain_themselves() => On("stats", h => { Assert.Contains(Loc.T("stats.none"), h.Texts); h.Click("Всё время"); Assert.Contains(Loc.T("stats.none"), h.Texts); });

    [Fact] public void Language_changes_at_once_and_is_remembered() => On("settings", h => { h.Click("English"); Assert.Contains("Settings", h.Texts); Assert.Contains("Animations", h.Texts); Assert.Equal("en", h.Store.Setting("language")); h.Click("Lists"); Assert.Contains("Allow lists", h.Texts); h.Click("Settings"); h.Click("Русский"); Assert.Contains("Анимации", h.Texts); });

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

    /// <summary>Check 68: a new person learns what allow lists, the tree of rules and the stop list are.</summary>
    [Fact] public void A_new_person_is_told_everything_once() => Hidden.Run(h =>
    {
        Assert.True(Shown(h)); var told = new List<string>(); for (int i = 0; i < 6; i++) { told.AddRange(Texts(h)); Assert.Equal(i > 0, h.Buttons.Contains("Назад")); if (i < 5) h.Click("Дальше"); }
        Assert.All(new[] { "Белые списки", "Решает самое узкое правило", "Стоп-список", "Расширение для Chrome", "Пока не на связи", "Первые два полёта пробные: лишнее окно их не сорвёт." }, t => Assert.Contains(t, told)); h.Click("Назад"); Assert.Contains("Расширение для Chrome", Texts(h)); h.Click("Как поставить"); Assert.Contains("Скопировать путь", h.Buttons); h.Named<Button>("DialogNo").RaiseEvent(new(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        h.Click("Дальше"); h.Click("Заполнить первый список"); Assert.False(Shown(h)); Assert.True(h.Named<RadioButton>("NavLists").IsChecked); Assert.Equal("done", h.Store.Setting("tour")); h.Again(); h.Layout(); Assert.False(Shown(h));
        h.Store.AddRule(1, new(RuleKind.Site, "wikipedia.org", "wikipedia.org")); h.Click("Настройки"); h.Click("Показать ещё раз"); Assert.True(Shown(h)); for (int i = 0; i < 5; i++) h.Click("Дальше"); Assert.DoesNotContain("Потом", h.Buttons); h.Click("Понятно"); Assert.False(Shown(h)); Assert.True(h.Named<RadioButton>("NavSettings").IsChecked); // there is something in the list already
    }, s => s.SetSetting("tour", "new"));

    [Fact] public void It_can_be_skipped_and_read_in_another_language() => Hidden.Run(h => { h.Click("English"); Assert.Contains("Welcome aboard", h.Texts); Assert.Equal("en", h.Store.Setting("language")); h.Click("Next"); h.Click("Skip"); Assert.False(Shown(h)); Assert.True(h.Named<RadioButton>("NavFlight").IsChecked); }, s => s.SetSetting("tour", "new"));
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

    [Fact] public void The_result_shows_what_is_new() => Hidden.Run(h =>
    {
        var r = new FlightResult(true, null, "", 50, 50, 40, 90, [], 1, false) { Awards = ["iss", "clean"] }; void Show(FlightResult x) { h.Invoke("Show", h.Named<UIElement>("ResultPage")); h.Invoke("FillResult", x); h.Layout(); } Show(r); var t = Texts(h); Assert.Contains("Новые ачивки", t); Assert.Contains("МКС", t); Assert.Contains("Чистый полёт", t); Assert.Contains(t, x => x.StartsWith("На высоте 36 тысяч километров"));
        Show(r with { Arrived = false, Reason = BreakReason.Stopped, Awards = [], After = 55 }); t = Texts(h); Assert.DoesNotContain("Новые ачивки", t); Assert.Contains(t, x => x.Contains("получишь ачивку «Возвращение»")); Assert.DoesNotContain(t, x => x.StartsWith("На высоте"));
        h.Click("Статистика"); Assert.True(h.Named<RadioButton>("NavStats").IsChecked);
    });

    [Fact] public void Colours_of_the_window_follow_the_route() { try { Hidden.Run(h => { Assert.Equal(3, Skin.Leg); Assert.Equal(System.Windows.Media.Color.FromRgb(0x0B, 0x18, 0x22), ((System.Windows.Media.SolidColorBrush)h.Window.FindResource("Panel")).Color); Assert.Contains("Юпитер", h.Texts); Assert.Contains("630 млн км", Texts(h)); Assert.Equal(3, h.Named<Canvas>("Hints").Children.Count); }, s => Fly(s, 1500)); } finally { Hidden.Run(h => Assert.Equal(0, Skin.Leg)); } }

    [Fact] public void Circles_on_the_path_tell_what_they_are() => Hidden.Run(h => { var tips = h.Named<Canvas>("Hints").Children.OfType<Border>().Select(b => Plain((string)b.ToolTip)).ToList(); Assert.Equal(["Край космоса\n100 км от Земли", "Неизвестная точка\nЕщё 30 мин учёбы", "Неизвестная точка\nЕщё 44 мин учёбы"], tips); }, s => Fly(s, 30));
}
