using System.Globalization;
using System.Text.Json;

namespace FocusRocket.Core;

/// <summary>
/// One language of the interface: a file Languages/xx.json with all the texts, also those of the installer, and with its flag. To add a
/// language, add a file and the short one the Chrome extension needs; tests check that nothing is missing in them.
/// </summary>
public sealed class Language
{
    const string Folder = "FocusRocket.Core.Languages.";
    public const string Default = "en";

    readonly Dictionary<string, string> _texts = [];
    readonly string _plural;

    public string Code { get; }
    /// <summary>How the language calls itself.</summary>
    public string Name => _texts["@name"];
    public CultureInfo Culture { get; }
    /// <summary>A picture of 18 × 12 pixels, one letter for each.</summary>
    public IReadOnlyList<string> Flag => _texts["@flag"].Split('\n');
    /// <summary>Plural forms are kept as «key|few».</summary>
    public IReadOnlyDictionary<string, string> Texts => _texts;

    public static IReadOnlyList<string> Codes { get; } = [.. typeof(Language).Assembly.GetManifestResourceNames().Where(n => n.StartsWith(Folder, StringComparison.Ordinal)).Select(n => n[Folder.Length..^5]).Order()];
    /// <summary>In the order for a list to choose from.</summary>
    public static IReadOnlyList<Language> All => Everything.Value;
    static readonly Lazy<IReadOnlyList<Language>> Everything = new(() => [.. Codes.Select(c => new Language(c)).OrderBy(l => l.Name, StringComparer.InvariantCulture)]);

    public Language(string code)
    {
        Code = code;
        using var file = typeof(Language).Assembly.GetManifestResourceStream(Folder + code + ".json") ?? throw new ArgumentException("no language " + code);
        using var json = JsonDocument.Parse(file);
        foreach (var p in json.RootElement.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.Object) foreach (var form in p.Value.EnumerateObject()) _texts[p.Name + "|" + form.Name] = form.Value.GetString()!;
            else _texts[p.Name] = p.Value.ValueKind == JsonValueKind.Array ? string.Join('\n', p.Value.EnumerateArray().Select(row => row.GetString())) : p.Value.GetString()!;
        Culture = CultureInfo.GetCultureInfo(_texts["@culture"]);
        _plural = _texts["@plural"];
    }

    public override string ToString() => Name;

    /// <summary>A missing text shows its key: it is easy to notice and does not stop the program.</summary>
    public string T(string key, params object?[] values) => _texts.TryGetValue(key, out var text) ? values.Length == 0 ? text : string.Format(Culture, text, values) : key;

    /// <summary>A text with a number: {0} is the number, the other values follow.</summary>
    public string N(string key, int number, params object?[] values) => T(key + "|" + Form(number), [number, .. values]);

    string Form(int n) => _plural switch
    {
        "russian" => n % 100 is >= 11 and <= 14 ? "many" : n % 10 == 1 ? "one" : n % 10 is >= 2 and <= 4 ? "few" : "many", // 1 минута, 2 минуты, 5 минут, but 11 минут and 21 минута
        "czech" => n == 1 ? "one" : n is >= 2 and <= 4 ? "few" : "many", // 1 minuta, 2 minuty, 5 minut and also 21 minut
        _ => n == 1 ? "one" : "many",
    };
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

    /// <summary>For the first start: the language the installer was used in. It leaves a small file beside the program.</summary>
    /// <param name="program">The folder of the program.</param>
    public static string ForNewPerson(string program)
    {
        try { if (Path.Combine(program, "language.txt") is var file && File.Exists(file) && File.ReadAllText(file).Trim() is var code && Language.Codes.Contains(code)) return code; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return ForSystem();
    }

    public static string T(string key, params object?[] values) => Now.T(key, values);
    public static string N(string key, int number, params object?[] values) => Now.N(key, number, values);
}
