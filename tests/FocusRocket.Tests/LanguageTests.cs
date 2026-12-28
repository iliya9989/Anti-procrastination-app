using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using FocusRocket.Core;

namespace FocusRocket.Tests;

/// <summary>Tests that switch the language of the whole program may not run beside the others.</summary>
[CollectionDefinition("language", DisableParallelization = true)] public class LanguageCollection;

[Collection("language")]
public partial class LanguageTests : IDisposable
{
    public void Dispose() => Loc.Use("ru");
    static string Root() { var d = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(d!.FullName, "FocusRocket.sln"))) d = d.Parent; return d.FullName; }
    [GeneratedRegex(@"\{\d\}")] private static partial Regex Place();
    [GeneratedRegex(@"""([a-z]+\.[A-Za-z]+)""")] private static partial Regex Key();
    [GeneratedRegex(@"\{ui:T ([a-z]+\.[A-Za-z]+)\}")] private static partial Regex InXaml();
    [GeneratedRegex("[А-Яа-яЁё]")] private static partial Regex Cyrillic();
    static string Plain(string key) => key.Split('|')[0];

    [Fact] public void Czech_English_and_Russian_are_there() => Assert.Equal(["cs", "en", "ru"], Language.Codes);

    [Fact] public void Every_language_has_the_same_texts_with_the_same_places_for_values()
    {
        var ru = new Language("ru"); var problems = new List<string>();
        foreach (var other in Language.Codes.Select(c => new Language(c)))
        {
            problems.AddRange(ru.Texts.Keys.Select(Plain).Except(other.Texts.Keys.Select(Plain)).Select(k => $"{other.Code}: no {k}")); problems.AddRange(other.Texts.Keys.Select(Plain).Except(ru.Texts.Keys.Select(Plain)).Select(k => $"{other.Code}: extra {k}"));
            foreach (var (key, text) in other.Texts)
            {
                var want = ru.Texts.First(t => Plain(t.Key) == Plain(key)).Value; if (!Place().Matches(want).Select(m => m.Value).ToHashSet().SetEquals(Place().Matches(text).Select(m => m.Value))) problems.Add($"{other.Code}: other values in {key}");
                if (key.Contains('|')) foreach (string form in other.Code == "en" ? new[] { "one", "many" } : ["one", "few", "many"]) if (!other.Texts.ContainsKey(Plain(key) + "|" + form)) problems.Add($"{other.Code}: no form «{form}» in {key}"); if (string.IsNullOrWhiteSpace(text)) problems.Add($"{other.Code}: empty {key}");
            }
        }
        Assert.Empty(problems);
    }

    [Fact] public void The_code_uses_only_existing_texts_and_no_text_is_forgotten()
    {
        var known = new Language("ru").Texts.Keys.Select(Plain).Where(k => k[0] != '@').ToHashSet(); var used = new HashSet<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(Root(), "src"), "*.*", SearchOption.AllDirectories).Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\")))
            if (f.EndsWith(".xaml")) used.UnionWith(InXaml().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value)); else if (f.EndsWith(".cs")) used.UnionWith(Key().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value).Where(k => known.Contains(k) || File.ReadAllText(f).Contains($"Loc.T(\"{k}\"") || File.ReadAllText(f).Contains($"Loc.N(\"{k}\"")));
        used.UnionWith(Key().Matches(File.ReadAllText(Path.Combine(Root(), "setup", "Setup.cs"))).Select(m => m.Groups[1].Value).Where(k => k.StartsWith("setup.") || known.Contains(k))); // the installer reads the same files
        used.UnionWith(Route.Stops.SelectMany(s => new[] { "name", "to", "of" }.Select(x => $"route.{s.Key}.{x}"))); used.UnionWith(Route.Meetings.SelectMany(m => new[] { "meet." + m.Key, "fact." + m.Key })); used.UnionWith(Route.Stops.Skip(1).Select(s => "fact." + s.Key)); used.UnionWith(Awards.Focus.SelectMany(a => new[] { "award." + a, $"award.{a}Text", "thing." + a })); used.UnionWith(Awards.Groups.Select(g => "award." + g.Group)); used.UnionWith(FocusRocket.App.Ui.TourView.Steps.SelectMany(t => new[] { "tour." + t, $"tour.{t}Text" })); used.UnionWith(FocusRocket.App.Scene.Icons.Names.Select(n => "icon." + n)); used.UnionWith(["kind.site", "kind.section", "kind.page", "kind.channel", "kind.video", "kind.playlist", "ask.noPausesText", "ask.noRoundPauseText", "ask.stopText"]); // put together from parts
        Assert.Empty(used.Except(known)); Assert.Empty(known.Except(used));
    }

    /// <summary>The flag is drawn in the file of the language, so a new language brings its own.</summary>
    [Fact] public void Every_language_has_a_flag_and_a_place_in_the_list()
    {
        Assert.All(Language.Codes, c => { var l = new Language(c); Assert.Equal(12, l.Flag.Count); Assert.All(l.Flag, row => Assert.Equal(18, row.Length)); Assert.InRange(FocusRocket.App.Scene.Flags.Get(c).Data.Distinct().Count(), 3, 10); });
        Assert.Equal(Language.Codes, Language.All.Select(l => l.Code).Order()); Assert.Equal(Language.All.Select(l => l.Name).Order(StringComparer.InvariantCulture), Language.All.Select(l => l.Name));
    }

    /// <summary>A Windows in a language nobody has translated yet gets English.</summary>
    [Theory] [InlineData("de-DE", "en")] [InlineData("sk-SK", "en")] [InlineData("zh-CN", "en")] [InlineData("cs-CZ", "cs")] [InlineData("ru-KZ", "ru")] [InlineData("en-AU", "en")] public void Without_an_installer_the_language_of_Windows_counts(string windows, string code)
    {
        var was = System.Globalization.CultureInfo.CurrentUICulture; try { System.Globalization.CultureInfo.CurrentUICulture = new(windows); Assert.Equal(code, Loc.ForNewPerson(AppContext.BaseDirectory)); } finally { System.Globalization.CultureInfo.CurrentUICulture = was; }
    }

    /// <summary>The first start speaks the language the installer was used in; without its file, or with a spoiled one, that of Windows.</summary>
    [Fact] public void A_new_person_meets_the_language_of_the_installer()
    {
        string dir = Directory.CreateTempSubdirectory("focus-rocket-test-").FullName, file = Path.Combine(dir, "language.txt"); try { Assert.Equal(Loc.ForSystem(), Loc.ForNewPerson(dir)); foreach (string code in Language.Codes) { File.WriteAllText(file, code + "\n"); Assert.Equal(code, Loc.ForNewPerson(dir)); } File.WriteAllText(file, "klingon"); Assert.Equal(Loc.ForSystem(), Loc.ForNewPerson(dir)); } finally { Directory.Delete(dir, true); }
    }

    [Fact] public void There_is_no_Russian_in_the_other_texts() => Assert.All(Language.Codes.Where(c => c != "ru"), c => Assert.DoesNotContain(new Language(c).Texts, t => Cyrillic().IsMatch(t.Value)));

    /// <summary>A text that is the same in two languages is most likely one that nobody has translated. The real cases are named here.</summary>
    [Fact] public void Nothing_is_left_untranslated()
    {
        string[] same = ["home.pomodoro", "home.start", "mini.stop", "set.languageNote", "stats.range", "common.sep", "result.way", "home.open", "award.start", "award.pilot", "award.garden"]; var en = new Language("en").Texts;
        foreach (string code in Language.Codes.Where(c => c != "en")) Assert.Empty(new Language(code).Texts.Where(t => t.Key[0] != '@' && en.TryGetValue(t.Key, out var other) && other == t.Value && t.Value.Count(char.IsLetter) > 0 && !same.Contains(t.Key) && !t.Key.StartsWith("meet.") && !t.Key.StartsWith("route.") && !t.Key.StartsWith("name.") && !t.Key.StartsWith("kind.") && !t.Key.StartsWith("icon.") && !t.Key.StartsWith("time.") && !t.Key.StartsWith("km.")).Select(t => $"{code}: {t.Key} = {t.Value}"));
    }

    [Fact] public void There_is_no_Russian_left_in_the_code()
    {
        var bad = Directory.GetFiles(Path.Combine(Root(), "src"), "*.*", SearchOption.AllDirectories).Where(f => (f.EndsWith(".cs") || f.EndsWith(".xaml")) && !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
            .SelectMany(f => File.ReadLines(f).Select(l => (f, l: l.Split("//")[0])).Where(x => Cyrillic().IsMatch(x.l) && !x.l.TrimStart().StartsWith('*') && !x.l.Contains("UPDATE violations") && !x.l.Contains("проверка сбоя")).Select(x => Path.GetFileName(x.f) + ": " + x.l.Trim()));
        Assert.Empty(bad);
    }

    [Theory] [InlineData("ru", 1, "1 круг")] [InlineData("ru", 3, "3 круга")] [InlineData("ru", 8, "8 кругов")] [InlineData("ru", 11, "11 кругов")] [InlineData("ru", 21, "21 круг")] [InlineData("en", 1, "1 round")] [InlineData("en", 2, "2 rounds")] [InlineData("en", 21, "21 rounds")]
    [InlineData("cs", 1, "1 kolo")] [InlineData("cs", 2, "2 kola")] [InlineData("cs", 4, "4 kola")] [InlineData("cs", 5, "5 kol")] [InlineData("cs", 12, "12 kol")] [InlineData("cs", 21, "21 kol")] [InlineData("cs", 23, "23 kol")]
    public void Numbers_go_with_the_right_word(string code, int n, string want) => Assert.Equal(want, new Language(code).N("home.rounds", n));

    [Fact] public void Numbers_and_the_route_follow_the_language()
    {
        Loc.Use("en"); string P(string s) => s.Replace('\u00A0', ' '); Assert.Equal("1 h 15 min", P(Texts.Duration(75))); Assert.Equal("192,200 km", P(Texts.Distance(192_200))); Assert.Equal("78.0 million km", P(Texts.Distance(78e6))); Assert.Equal("37.8", Texts.Points(37.81));
        Assert.Equal("50 minutes take you to the edge of space.", Route.Forecast(0, 50)); Assert.Equal("On the way to the Moon", Loc.T("home.way", Route.At(100).Next!.To)); Assert.Equal("This app is not on the allow list", new AccessPolicy([], []).Judge(new AppId("x.exe")).Why);
        Loc.Use("cs"); Assert.Equal("37,8", Texts.Points(37.81)); Assert.Equal("78,0 mil. km", P(Texts.Distance(78e6))); Assert.Equal("Za 50 minut doletíš k hranici vesmíru.", Route.Forecast(0, 50)); Assert.Equal("Na cestě k Měsíci", Loc.T("home.way", Route.At(100).Next!.To)); Assert.Equal("Po 50 minutách letu: 217 773 km od Země, k Měsíci zbývá 1 h 5 min.", P(Route.Forecast(95, 50))); Assert.Equal("27. prosince", Texts.Day(new DateTimeOffset(DateTime.Now.Year, 12, 27, 10, 0, 0, TimeSpan.Zero)));
        Loc.Use("ru"); Assert.Equal("37,8", Texts.Points(37.81)); Assert.Equal("За 50 минут долетишь до края космоса.", Route.Forecast(0, 50));
    }

    [Fact] public void An_unknown_language_becomes_English() { Loc.Use("xx"); Assert.Equal("en", Loc.Now.Code); Assert.Contains(Loc.ForSystem(), Language.Codes); Assert.Equal("no.such", Loc.T("no.such")); }

    [Fact] public void The_extension_speaks_the_same_languages()
    {
        foreach (var code in Language.Codes) { using var j = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "src", "extension", "_locales", code, "messages.json"))); Assert.NotEqual("", j.RootElement.GetProperty("description").GetProperty("message").GetString()); }
    }
}
