using System.Globalization;
using System.Text.Json;

namespace FocusRocket.Core;

/// <summary>
/// One language of the interface: a file Languages/xx.json with all the texts. To add a language, add a file;
/// a test checks that every file has the same keys and the same places for values.
/// </summary>
public sealed class Language
{
    const string Folder = "FocusRocket.Core.Languages.";
    public const string Default = "en";

    readonly Dictionary<string, string> _texts = [];
    readonly bool _slavic;

    public string Code { get; }
    /// <summary>How the language calls itself.</summary>
    public string Name => _texts["@name"];
    public CultureInfo Culture { get; }
    /// <summary>Plural forms are kept as «key|few».</summary>
    public IReadOnlyDictionary<string, string> Texts => _texts;

    public static IReadOnlyList<string> Codes { get; } = [.. typeof(Language).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Folder, StringComparison.Ordinal)).Select(n => n[Folder.Length..^5]).Order()];

    public Language(string code)
    {
        Code = code;
        using var file = typeof(Language).Assembly.GetManifestResourceStream(Folder + code + ".json") ?? throw new ArgumentException("no language " + code);
        using var json = JsonDocument.Parse(file);
        foreach (var p in json.RootElement.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Object) foreach (var form in p.Value.EnumerateObject()) _texts[p.Name + "|" + form.Name] = form.Value.GetString()!;
            else _texts[p.Name] = p.Value.GetString()!;
        Culture = CultureInfo.GetCultureInfo(_texts["@culture"]);
        _slavic = _texts["@plural"] == "slavic";
    }

    /// <summary>A missing text shows its key: it is easy to notice and does not stop the program.</summary>
    public string T(string key, params object?[] values) => _texts.TryGetValue(key, out var text) ? values.Length == 0 ? text : string.Format(Culture, text, values) : key;

    /// <summary>A text with a number: {0} is the number, the other values follow.</summary>
    public string N(string key, int number, params object?[] values) => T(key + "|" + Form(number), [number, .. values]);

    // 1 минута, 2 минуты, 5 минут, but 11 минут and 21 минута
    string Form(int n)
    {
        if (!_slavic) return n == 1 ? "one" : "many";
        int d = n % 10, h = n % 100;
        return h is >= 11 and <= 14 ? "many" : d == 1 ? "one" : d is >= 2 and <= 4 ? "few" : "many";
    }
}

/// <summary>The language in use now.</summary>
public static class Loc
{
    public static Language Now { get; private set; } = new("ru");
    public static event Action? Changed;

    public static void Use(string? code)
    {
        if (code is null || !Language.Codes.Contains(code)) code = Language.Default;
        if (code == Now.Code) return;
        Now = new(code);
        Changed?.Invoke();
    }

    /// <summary>The language of Windows if there is such a translation, otherwise English.</summary>
    public static string ForSystem() { string code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName; return Language.Codes.Contains(code) ? code : Language.Default; }

    public static string T(string key, params object?[] values) => Now.T(key, values);
    public static string N(string key, int number, params object?[] values) => Now.N(key, number, values);
}
