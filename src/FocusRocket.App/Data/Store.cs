using System.Globalization;
using System.IO;
using System.Text.Json;
using FocusRocket.Core;
using Microsoft.Data.Sqlite;

namespace FocusRocket.App.Data;

public sealed record Subject(long Id, string Name);
public sealed record StoredRule(long Id, Rule Rule);

/// <summary>One SQLite file with everything the program remembers. Points are never stored as a number: they are the sum of the flights.</summary>
public sealed class Store : IDisposable
{
    const int SchemaVersion = 1, BackupsKept = 7;
    const string FileName = "focus-rocket.db";
    readonly SqliteConnection _db;

    public string Folder { get; }
    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FocusRocket");

    public Store(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
        _db = Open(Path.Combine(folder, FileName), SqliteOpenMode.ReadWriteCreate);
        Run("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA foreign_keys=ON;");
        long version = One<long>("PRAGMA user_version");
        if (version > SchemaVersion) throw new InvalidOperationException("База создана более новой версией Focus Rocket.");
        if (version == 0) Create();
        BackUpOncePerDay();
    }

    static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        c.Open();
        return c;
    }

    void Create()
    {
        using var t = _db.BeginTransaction();
        Run("""
            CREATE TABLE subjects(id INTEGER PRIMARY KEY, name TEXT NOT NULL, position INTEGER NOT NULL, hidden INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE rules(id INTEGER PRIMARY KEY, subject_id INTEGER REFERENCES subjects(id), kind TEXT NOT NULL, value TEXT NOT NULL, title TEXT NOT NULL);
            CREATE UNIQUE INDEX rules_once ON rules(ifnull(subject_id, 0), kind, value);
            CREATE TABLE flights(id TEXT PRIMARY KEY, subject_id INTEGER NOT NULL, subject TEXT NOT NULL, started_at TEXT NOT NULL, ended_at TEXT NOT NULL, planned_s REAL NOT NULL,
                studied_s REAL NOT NULL, arrived INTEGER NOT NULL, reason TEXT, reason_text TEXT, points REAL NOT NULL, trial INTEGER NOT NULL, warnings INTEGER NOT NULL);
            CREATE TABLE study_days(flight_id TEXT NOT NULL REFERENCES flights(id), day TEXT NOT NULL, seconds REAL NOT NULL, PRIMARY KEY(flight_id, day));
            CREATE TABLE violations(id INTEGER PRIMARY KEY, flight_id TEXT NOT NULL, name TEXT NOT NULL, at TEXT NOT NULL, seconds REAL NOT NULL, outcome TEXT NOT NULL);
            CREATE TABLE achievements(code TEXT PRIMARY KEY, at TEXT NOT NULL, flight_id TEXT NOT NULL);
            CREATE TABLE service_windows(app_key TEXT PRIMARY KEY, title TEXT NOT NULL);
            CREATE TABLE settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE current_flight(one INTEGER PRIMARY KEY CHECK(one = 1), data TEXT NOT NULL, saved_at TEXT NOT NULL);
            """);
        foreach (var (name, rules) in Defaults.Subjects) { long id = AddSubject(name); foreach (var r in rules) AddRule(id, r); }
        foreach (var r in Defaults.StopList) AddRule(null, r);
        Run($"PRAGMA user_version = {SchemaVersion}");
        t.Commit();
    }

    // ---- lists ----

    public List<Subject> Subjects() => Many("SELECT id, name FROM subjects WHERE hidden = 0 ORDER BY position, id", r => new Subject(r.GetInt64(0), r.GetString(1)));

    public long AddSubject(string name)
    {
        Run("INSERT INTO subjects(name, position) VALUES($n, (SELECT ifnull(max(position), 0) + 1 FROM subjects))", ("$n", name));
        return One<long>("SELECT last_insert_rowid()");
    }

    public long CopySubject(long from, string name)
    {
        long id = AddSubject(name);
        Run("INSERT INTO rules(subject_id, kind, value, title) SELECT $to, kind, value, title FROM rules WHERE subject_id = $from ORDER BY id", ("$to", id), ("$from", from));
        return id;
    }

    public void RenameSubject(long id, string name) => Run("UPDATE subjects SET name = $n WHERE id = $i", ("$n", name), ("$i", id));

    /// <summary>The subject leaves the lists, its past flights stay in the statistics.</summary>
    public void HideSubject(long id) => Run("UPDATE subjects SET hidden = 1 WHERE id = $i", ("$i", id));

    /// <param name="subject">null is the stop list.</param>
    public List<StoredRule> Rules(long? subject) =>
        Many("SELECT id, kind, value, title FROM rules WHERE subject_id IS $s ORDER BY id", r => new StoredRule(r.GetInt64(0), new(Enum.Parse<RuleKind>(r.GetString(1)), r.GetString(2), r.GetString(3))), ("$s", subject));

    public void AddRule(long? subject, Rule r) => Run("INSERT OR IGNORE INTO rules(subject_id, kind, value, title) VALUES($s, $k, $v, $t)", ("$s", subject), ("$k", r.Kind.ToString()), ("$v", r.Value), ("$t", r.Title));
    public void RemoveRule(long id) => Run("DELETE FROM rules WHERE id = $i", ("$i", id));

    /// <summary>Programs that are always skipped: they were marked during a trial flight.</summary>
    public List<Rule> ServiceWindows() => Many("SELECT app_key, title FROM service_windows ORDER BY title", r => new Rule(RuleKind.App, r.GetString(0), r.GetString(1)));
    public void AddServiceWindow(string appKey, string title) => Run("INSERT OR IGNORE INTO service_windows VALUES($k, $t)", ("$k", appKey), ("$t", title));

    public void RemoveServiceWindow(string appKey) => Run("DELETE FROM service_windows WHERE app_key = $k", ("$k", appKey));

    // ---- flights ----

    public double Points() => One<double>("SELECT ifnull(sum(points), 0.0) FROM flights");
    public long FlightCount() => One<long>("SELECT count(*) FROM flights");

    public void SaveCurrent(FlightData d) => Run("INSERT INTO current_flight VALUES(1, $d, $a) ON CONFLICT(one) DO UPDATE SET data = $d, saved_at = $a", ("$d", JsonSerializer.Serialize(d)), ("$a", Now()));

    public FlightData? LoadCurrent() => One<string>("SELECT data FROM current_flight") is { } json ? JsonSerializer.Deserialize<FlightData>(json) : null;

    /// <summary>The result and the end of the current flight are one step: points cannot be lost or given twice.</summary>
    public void Finish(FlightData d, double points)
    {
        using var t = _db.BeginTransaction();
        bool isNew = Run("""
            INSERT OR IGNORE INTO flights VALUES($id, $si, $s, $st, $en, $pl, $sd, $ar, $re, $rt, $po, $tr, $wa)
            """, ("$id", d.Id.ToString()), ("$si", d.SubjectId), ("$s", d.SubjectName), ("$st", d.StartedAt.ToString("O")), ("$en", Now()), ("$pl", d.Planned.TotalSeconds), ("$sd", d.Studied.TotalSeconds),
            ("$ar", d.State == FlightState.Arrived ? 1 : 0), ("$re", d.Reason?.ToString()), ("$rt", d.ReasonText), ("$po", points), ("$tr", d.Trial ? 1 : 0), ("$wa", d.Warnings)) > 0;
        if (isNew) foreach (var (day, s) in d.SecondsByDay) Run("INSERT INTO study_days VALUES($f, $d, $s)", ("$f", d.Id.ToString()), ("$d", day), ("$s", s));
        Run("DELETE FROM current_flight");
        t.Commit();
    }

    public void AddViolation(Guid flight, string name, DateTimeOffset at, double seconds, string outcome) =>
        Run("INSERT INTO violations(flight_id, name, at, seconds, outcome) VALUES($f, $n, $a, $s, $o)", ("$f", flight.ToString()), ("$n", name), ("$a", at.ToString("O")), ("$s", seconds), ("$o", outcome));

    /// <summary>For the watchdog: the number of the unfinished flight or null. False when the file could not be read, which proves nothing.</summary>
    public static bool TryCurrentFlight(string folder, out string? id)
    {
        id = null;
        try
        {
            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return true;
            using var c = Open(path, SqliteOpenMode.ReadWrite);
            using var q = c.CreateCommand();
            q.CommandText = "SELECT json_extract(data, '$.Id') FROM current_flight";
            id = q.ExecuteScalar() as string;
            return true;
        }
        catch (SqliteException) { return false; }
    }

    // ---- settings and copies ----

    public string? Setting(string key) => One<string>("SELECT value FROM settings WHERE key = $k", ("$k", key));
    public void SetSetting(string key, string value) => Run("INSERT INTO settings VALUES($k, $v) ON CONFLICT(key) DO UPDATE SET value = $v", ("$k", key), ("$v", value));

    void BackUpOncePerDay()
    {
        string dir = Path.Combine(Folder, "backups"), today = Path.Combine(dir, $"focus-rocket-{DateTime.Now:yyyy-MM-dd}.db");
        if (File.Exists(today)) return;
        Directory.CreateDirectory(dir);
        using (var copy = Open(today, SqliteOpenMode.ReadWriteCreate)) _db.BackupDatabase(copy);
        foreach (var old in Directory.GetFiles(dir, "focus-rocket-*.db").OrderDescending().Skip(BackupsKept)) File.Delete(old);
    }

    static string Now() => DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture);

    int Run(string sql, params (string, object?)[] args) { using var c = Command(sql, args); return c.ExecuteNonQuery(); }

    T? One<T>(string sql, params (string, object?)[] args) { using var c = Command(sql, args); return c.ExecuteScalar() is T v ? v : default; }

    List<T> Many<T>(string sql, Func<SqliteDataReader, T> read, params (string, object?)[] args)
    {
        using var c = Command(sql, args);
        using var r = c.ExecuteReader();
        var res = new List<T>();
        while (r.Read()) res.Add(read(r));
        return res;
    }

    SqliteCommand Command(string sql, (string, object?)[] args)
    {
        var c = _db.CreateCommand();
        c.CommandText = sql;
        foreach (var (k, v) in args) c.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return c;
    }

    public void Dispose() => _db.Dispose();
}
