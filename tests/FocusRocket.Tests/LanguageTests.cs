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

    [Fact] public void Russian_and_English_are_there() => Assert.Equal(["en", "ru"], Language.Codes);

    [Fact] public void Every_language_has_the_same_texts_with_the_same_places_for_values()
    {
        var ru = new Language("ru"); var problems = new List<string>();
        foreach (var other in Language.Codes.Select(c => new Language(c)))
        {
            problems.AddRange(ru.Texts.Keys.Select(Plain).Except(other.Texts.Keys.Select(Plain)).Select(k => $"{other.Code}: no {k}")); problems.AddRange(other.Texts.Keys.Select(Plain).Except(ru.Texts.Keys.Select(Plain)).Select(k => $"{other.Code}: extra {k}"));
            foreach (var (key, text) in other.Texts)
            {
                var want = ru.Texts.First(t => Plain(t.Key) == Plain(key)).Value; if (!Place().Matches(want).Select(m => m.Value).ToHashSet().SetEquals(Place().Matches(text).Select(m => m.Value))) problems.Add($"{other.Code}: other values in {key}");
                if (key.Contains('|') && !other.Texts.ContainsKey(Plain(key) + "|many")) problems.Add($"{other.Code}: no form «many» in {key}"); if (string.IsNullOrWhiteSpace(text)) problems.Add($"{other.Code}: empty {key}");
            }
        }
        Assert.Empty(problems);
    }

    [Fact] public void The_code_uses_only_existing_texts_and_no_text_is_forgotten()
    {
        var known = new Language("ru").Texts.Keys.Select(Plain).Where(k => k[0] != '@').ToHashSet(); var used = new HashSet<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(Root(), "src"), "*.*", SearchOption.AllDirectories).Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\")))
            if (f.EndsWith(".xaml")) used.UnionWith(InXaml().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value)); else if (f.EndsWith(".cs")) used.UnionWith(Key().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value).Where(k => known.Contains(k) || File.ReadAllText(f).Contains($"Loc.T(\"{k}\"") || File.ReadAllText(f).Contains($"Loc.N(\"{k}\"")));
        used.UnionWith(Route.Stops.SelectMany(s => new[] { "name", "to", "of" }.Select(x => $"route.{s.Key}.{x}"))); used.UnionWith(Route.Meetings.SelectMany(m => new[] { "meet." + m.Key, "fact." + m.Key })); used.UnionWith(Awards.Focus.SelectMany(a => new[] { "award." + a, $"award.{a}Text" })); used.UnionWith(FocusRocket.App.Ui.TourView.Steps.SelectMany(t => new[] { "tour." + t, $"tour.{t}Text" })); used.UnionWith(FocusRocket.App.Scene.Icons.Names.Select(n => "icon." + n)); used.UnionWith(["kind.site", "kind.section", "kind.page", "kind.channel", "kind.video", "kind.playlist", "ask.noPausesText", "ask.noRoundPauseText", "ask.stopText"]); // put together from parts
        Assert.Empty(used.Except(known)); Assert.Empty(known.Except(used));
    }

    [Fact] public void There_is_no_Russian_in_the_English_texts() => Assert.DoesNotContain(new Language("en").Texts, t => Cyrillic().IsMatch(t.Value));

    [Fact] public void There_is_no_Russian_left_in_the_code()
    {
        var bad = Directory.GetFiles(Path.Combine(Root(), "src"), "*.*", SearchOption.AllDirectories).Where(f => (f.EndsWith(".cs") || f.EndsWith(".xaml")) && !f.Contains("\\obj\\") && !f.Contains("\\bin\\"))
            .SelectMany(f => File.ReadLines(f).Select(l => (f, l: l.Split("//")[0])).Where(x => Cyrillic().IsMatch(x.l) && !x.l.TrimStart().StartsWith('*') && !x.l.Contains("UPDATE violations") && !x.l.Contains("проверка сбоя")).Select(x => Path.GetFileName(x.f) + ": " + x.l.Trim()));
        Assert.Empty(bad);
    }

    [Theory] [InlineData("ru", 1, "1 круг")] [InlineData("ru", 3, "3 круга")] [InlineData("ru", 8, "8 кругов")] [InlineData("ru", 11, "11 кругов")] [InlineData("ru", 21, "21 круг")] [InlineData("en", 1, "1 round")] [InlineData("en", 2, "2 rounds")] [InlineData("en", 21, "21 rounds")]
    public void Numbers_go_with_the_right_word(string code, int n, string want) => Assert.Equal(want, new Language(code).N("home.rounds", n));

    [Fact] public void Numbers_and_the_route_follow_the_language()
    {
        Loc.Use("en"); string P(string s) => s.Replace('\u00A0', ' '); Assert.Equal("1 h 15 min", P(Texts.Duration(75))); Assert.Equal("192,200 km", P(Texts.Distance(192_200))); Assert.Equal("78.0 million km", P(Texts.Distance(78e6))); Assert.Equal("37.8", Texts.Points(37.81));
        Assert.Equal("50 minutes take you to the edge of space.", Route.Forecast(0, 50)); Assert.Equal("On the way to the Moon", Loc.T("home.way", Route.At(100).Next!.To)); Assert.Equal("This app is not on the allow list", new AccessPolicy([], []).Judge(new AppId("x.exe")).Why);
        Loc.Use("ru"); Assert.Equal("37,8", Texts.Points(37.81)); Assert.Equal("За 50 минут долетишь до края космоса.", Route.Forecast(0, 50));
    }

    [Fact] public void An_unknown_language_becomes_English() { Loc.Use("xx"); Assert.Equal("en", Loc.Now.Code); Assert.Contains(Loc.ForSystem(), Language.Codes); Assert.Equal("no.such", Loc.T("no.such")); }

    [Fact] public void The_extension_speaks_the_same_languages()
    {
        foreach (var code in Language.Codes) { using var j = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "src", "extension", "_locales", code, "messages.json"))); Assert.NotEqual("", j.RootElement.GetProperty("description").GetProperty("message").GetString()); }
    }
}
