using System.Text.Json;

namespace FocusRocket.App.Platform;

/// <summary>
/// The Chrome extension lives next to the person's data and not next to the program:
/// Chrome remembers the folder, and it must stay the same when the program is updated or moved.
/// </summary>
static class Extension
{
    static string Bundled => Path.Combine(AppContext.BaseDirectory, "extension");

    public static string Folder(string data) => Path.Combine(data, "extension");
    public static string Version { get; } = ReadVersion(Bundled);

    /// <summary>True when the files have become newer: Chrome keeps the old ones in its memory until the extension is loaded again.</summary>
    public static bool Prepare(string data)
    {
        try { return Renew(data); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; } // the old files stay and work, the next start tries again
    }

    static bool Renew(string data)
    {
        string to = Folder(data);
        bool first = !Directory.Exists(to), changed = false;
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(Bundled, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(to, Path.GetRelativePath(Bundled, f));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            if (File.Exists(copy) && File.ReadAllBytes(copy).AsSpan().SequenceEqual(File.ReadAllBytes(f))) continue;
            File.Copy(f, copy, true);
            changed = true;
        }
        return changed && !first;
    }

    static string ReadVersion(string folder)
    {
        try { using var m = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json"))); return m.RootElement.GetProperty("version").GetString() ?? ""; }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException) { return ""; }
    }
}
