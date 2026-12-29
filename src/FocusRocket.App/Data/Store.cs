using System.Globalization;
using System.IO;
using System.Text.Json;
using FocusRocket.Core;
using Microsoft.Data.Sqlite;

namespace FocusRocket.App.Data;

/// <summary>A list the person flies with. It is also the subject of study in the statistics.</summary>
public sealed record Subject(long Id, string Name, string Icon) { public override string ToString() => Name; }
public sealed record StoredRule(long Id, Rule Rule);
/// <summary>The file with data was damaged. Copy is the time of the copy that took its place, or null when there was none.</summary>
public sealed record Restored(DateTime? Copy, string Damaged);

/// <summary>One SQLite file with everything the program remembers. Points are never stored as a number: they are the sum of the flights.</summary>
public sealed class Store : IDisposable
{
    const int SchemaVersion = 3, BackupsKept = 7, FirstTrials = 2, MoreTrials = 5;
    const string FileName = "focus-rocket.db";
    readonly SqliteConnection _db;

    public string Folder { get; }
    public Restored? Restored { get; }
    /// <summary>The achievements that were given when the file was opened: this version knows them, and the one before did not.</summary>
    public IReadOnlySet<string> News { get; private set; } = new HashSet<string>();
    public static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FocusRocket");

    /// <param name="language">For new data: the language of the interface and of the first list. By default the one the installer was used in, or that of Windows.</param>
    public Store(string folder, string? language = null)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, FileName);
        if (OpenSound(path) is { } sound) _db = sound; else (_db, Restored) = Restore(path);
        Run("PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA foreign_keys=ON;");
        Prepare(language);
        if (!File.Exists(Path.Combine(Copies, TodayCopy))) BackUpToday();
    }

    /// <summary>Brings the file to the present version and adds what older versions did not have.</summary>
    void Prepare(string? language)
    {
        long version = One<long>("PRAGMA user_version");
        if (version > SchemaVersion) throw new InvalidOperationException(Loc.T("crash.newer"));
        if (version == 0) Create(language ?? Loc.ForNewPerson(AppContext.BaseDirectory));
        else if (version < SchemaVersion) Upgrade(version);
        if (Setting("trials") is null) SetSetting("trials", (FlightCount() + MoreTrials).ToString()); // data from before release 0.1.3: more trial flights while the program is being tested
        News = Reward().Select(a => a.Code).ToHashSet(); // a new version may know more achievements: the flights so far bring them, with their own dates
    }

    /// <summary>Opens the file and makes sure it can be read to the end. Null when it is damaged.</summary>
    static SqliteConnection? OpenSound(string path)
    {
        var c = Open(path, SqliteOpenMode.ReadWriteCreate);
        try
        {
            using var q = c.CreateCommand();
            q.CommandText = "PRAGMA quick_check(1)";
            if (q.ExecuteScalar() is "ok") return c;
        }
        catch (SqliteException e) when (e.SqliteErrorCode is 11 or 26) { } // damaged or not a database at all
        c.Dispose();
        return null;
    }

    // The damaged file is kept: perhaps something can still be read from it
    (SqliteConnection, Restored) Restore(string path)
    {
        string aside = Path.Combine(Folder, $"damaged-{DateTime.Now:yyyy-MM-dd-HHmmss}.db");
        foreach (var tail in new[] { "", "-wal", "-shm" }) if (File.Exists(path + tail)) File.Move(path + tail, aside + tail, true);
        foreach (var copy in Directory.Exists(Copies) ? Directory.GetFiles(Copies, "focus-rocket-*.db").OrderDescending() : Enumerable.Empty<string>())
        {
            File.Copy(copy, path, true);
            if (OpenSound(path) is { } sound) return (sound, new(File.GetLastWriteTime(copy), aside));
        }
        File.Delete(path);
        return (Open(path, SqliteOpenMode.ReadWriteCreate), new(null, aside));
    }

    static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false, DefaultTimeout = 2 }.ToString());
        c.Open();
        return c;
    }

    // Each step brings the file one version forward. Before that a separate copy is made
    void Upgrade(long version)
    {
        BackUp($"before-version-{SchemaVersion}.db");
        using var t = _db.BeginTransaction();
        if (version < 2)
        {
            string icons = string.Join(' ', Scene.Icons.Names.Select((n, i) => $"WHEN {i} THEN '{n}'"));
            Run($"""
                ALTER TABLE subjects ADD COLUMN icon TEXT NOT NULL DEFAULT 'rocket';
                UPDATE subjects SET icon = CASE (id - 1) % {Scene.Icons.Names.Count} {icons} END;
                ALTER TABLE flights ADD COLUMN rounds INTEGER NOT NULL DEFAULT 1;
                UPDATE violations SET outcome = CASE outcome WHEN 'разрешено' THEN 'permitted' WHEN 'служебное окно' THEN 'service' WHEN 'пауза' THEN 'pause' WHEN 'срыв' THEN 'broken' WHEN 'убрано' THEN 'cleared' WHEN 'пробный полёт' THEN 'trial' ELSE outcome END;
                INSERT OR IGNORE INTO settings VALUES('language', 'ru');
                """); // the first release spoke only Russian and wrote the outcomes in words
        }
        if (version < 3)
            Run("""
                ALTER TABLE rules ADD COLUMN allow INTEGER NOT NULL DEFAULT 1;
                ALTER TABLE rules ADD COLUMN owner TEXT NOT NULL DEFAULT '';
                UPDATE rules SET allow = 0 WHERE subject_id IS NULL;
                """); // before release 0.1.4 a list had only allowed things
        Run($"PRAGMA user_version = {SchemaVersion}");
        t.Commit();
    }

    void Create(string language)
    {
        using var t = _db.BeginTransaction();
        Run("""
            CREATE TABLE subjects(id INTEGER PRIMARY KEY, name TEXT NOT NULL, position INTEGER NOT NULL, hidden INTEGER NOT NULL DEFAULT 0, icon TEXT NOT NULL);
            CREATE TABLE rules(id INTEGER PRIMARY KEY, subject_id INTEGER REFERENCES subjects(id), kind TEXT NOT NULL, value TEXT NOT NULL, title TEXT NOT NULL, allow INTEGER NOT NULL DEFAULT 1, owner TEXT NOT NULL DEFAULT '');
            CREATE UNIQUE INDEX rules_once ON rules(ifnull(subject_id, 0), kind, value);
            CREATE TABLE flights(id TEXT PRIMARY KEY, subject_id INTEGER NOT NULL, subject TEXT NOT NULL, started_at TEXT NOT NULL, ended_at TEXT NOT NULL, planned_s REAL NOT NULL,
                studied_s REAL NOT NULL, arrived INTEGER NOT NULL, reason TEXT, reason_text TEXT, points REAL NOT NULL, trial INTEGER NOT NULL, warnings INTEGER NOT NULL, rounds INTEGER NOT NULL DEFAULT 1);
            CREATE TABLE study_days(flight_id TEXT NOT NULL REFERENCES flights(id), day TEXT NOT NULL, seconds REAL NOT NULL, PRIMARY KEY(flight_id, day));
            CREATE TABLE violations(id INTEGER PRIMARY KEY, flight_id TEXT NOT NULL, name TEXT NOT NULL, at TEXT NOT NULL, seconds REAL NOT NULL, outcome TEXT NOT NULL);
            CREATE TABLE achievements(code TEXT PRIMARY KEY, at TEXT NOT NULL, flight_id TEXT NOT NULL);
            CREATE TABLE service_windows(app_key TEXT PRIMARY KEY, title TEXT NOT NULL);
            CREATE TABLE settings(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE current_flight(one INTEGER PRIMARY KEY CHECK(one = 1), data TEXT NOT NULL, saved_at TEXT NOT NULL);
            """);
        AddSubject(new Language(language).T("lists.first"), Scene.Icons.Names[0]);
        SetSetting("language", language);
        SetSetting("trials", FirstTrials.ToString());
        foreach (var r in Defaults.StopList) AddRule(null, r);
        Run($"PRAGMA user_version = {SchemaVersion}");
        t.Commit();
    }

    // ---- lists ----

    public List<Subject> Subjects() => Many("SELECT id, name, icon FROM subjects WHERE hidden = 0 ORDER BY position, id", r => new Subject(r.GetInt64(0), r.GetString(1), r.GetString(2)));

    /// <summary>A new list is empty.</summary>
    public long AddSubject(string name, string icon)
    {
        Run("INSERT INTO subjects(name, icon, position) VALUES($n, $c, (SELECT ifnull(max(position), 0) + 1 FROM subjects))", ("$n", name), ("$c", icon));
        return One<long>("SELECT last_insert_rowid()");
    }

    public long CopySubject(long from, string name)
    {
        long id = AddSubject(name, One<string>("SELECT icon FROM subjects WHERE id = $i", ("$i", from))!);
        Run("INSERT INTO rules(subject_id, kind, value, title, allow, owner) SELECT $to, kind, value, title, allow, owner FROM rules WHERE subject_id = $from ORDER BY id", ("$to", id), ("$from", from));
        return id;
    }

    public void RenameSubject(long id, string name) => Run("UPDATE subjects SET name = $n WHERE id = $i", ("$n", name), ("$i", id));

    public void SetIcon(long id, string icon) => Run("UPDATE subjects SET icon = $c WHERE id = $i", ("$c", icon), ("$i", id));

    /// <summary>The subject leaves the lists, its past flights stay in the statistics.</summary>
    public void HideSubject(long id) => Run("UPDATE subjects SET hidden = 1 WHERE id = $i", ("$i", id));

    /// <summary>Puts a list on another place among the others, counted from 0.</summary>
    public void MoveSubject(long id, int place)
    {
        var ids = Subjects().Select(s => s.Id).ToList();
        if (!ids.Remove(id)) return;
        ids.Insert(Math.Clamp(place, 0, ids.Count), id);
        using var t = _db.BeginTransaction();
        for (int i = 0; i < ids.Count; i++) Run("UPDATE subjects SET position = $p WHERE id = $i", ("$p", i + 1), ("$i", ids[i]));
        t.Commit();
    }

    /// <param name="subject">null is the stop list.</param>
    public List<StoredRule> Rules(long? subject) =>
        Many("SELECT id, kind, value, title, allow, owner FROM rules WHERE subject_id IS $s ORDER BY id", r => new StoredRule(r.GetInt64(0), new(Enum.Parse<RuleKind>(r.GetString(1)), r.GetString(2), r.GetString(3)) { Allow = r.GetInt64(4) != 0, Owner = r.GetString(5) }), ("$s", subject));

    /// <summary>Adds a rule, or gives the one that is already there the new colour. Everything on the stop list is forbidden.</summary>
    public void AddRule(long? subject, Rule r) => Run("""
        INSERT INTO rules(subject_id, kind, value, title, allow, owner) VALUES($s, $k, $v, $t, $a, $o)
        ON CONFLICT(ifnull(subject_id, 0), kind, value) DO UPDATE SET allow = excluded.allow, owner = CASE excluded.owner WHEN '' THEN owner ELSE excluded.owner END
        """, ("$s", subject), ("$k", r.Kind.ToString()), ("$v", r.Value), ("$t", r.Title), ("$a", subject is not null && r.Allow ? 1 : 0), ("$o", r.Owner));

    /// <summary>The rule stays in its place in the list. If there is already such a rule, the old one goes away and the other one gets the colour.</summary>
    public void ReplaceRule(long id, Rule r)
    {
        long? subject = Many("SELECT subject_id FROM rules WHERE id = $i", x => x.IsDBNull(0) ? (long?)null : x.GetInt64(0), ("$i", id)).FirstOrDefault();
        if (Run("UPDATE OR IGNORE rules SET kind = $k, value = $v, title = $t, allow = $a, owner = $o WHERE id = $i", ("$k", r.Kind.ToString()), ("$v", r.Value), ("$t", r.Title), ("$a", subject is not null && r.Allow ? 1 : 0), ("$o", r.Owner), ("$i", id)) > 0) return;
        RemoveRule(id);
        AddRule(subject, r);
    }

    public void SetAllow(long id, bool allow) => Run("UPDATE rules SET allow = $a WHERE id = $i AND subject_id IS NOT NULL", ("$a", allow ? 1 : 0), ("$i", id));
    public void RemoveRule(long id) => Run("DELETE FROM rules WHERE id = $i", ("$i", id));
    public void RemoveRules(IEnumerable<long> ids) { using var t = _db.BeginTransaction(); foreach (long id in ids) RemoveRule(id); t.Commit(); }

    /// <summary>Programs that are always skipped: they were marked during a trial flight.</summary>
    public List<Rule> ServiceWindows() => Many("SELECT app_key, title FROM service_windows ORDER BY title", r => new Rule(RuleKind.App, r.GetString(0), r.GetString(1)));
    public void AddServiceWindow(string appKey, string title) => Run("INSERT OR IGNORE INTO service_windows VALUES($k, $t)", ("$k", appKey), ("$t", title));

    public void RemoveServiceWindow(string appKey) => Run("DELETE FROM service_windows WHERE app_key = $k", ("$k", appKey));

    // ---- flights ----

    public double Points() => One<double>("SELECT ifnull(sum(points), 0.0) FROM flights");
    public long FlightCount() => One<long>("SELECT count(*) FROM flights");

    /// <summary>So many first flights do not break because of forbidden windows.</summary>
    public int TrialFlights => int.TryParse(Setting("trials"), out int n) ? n : FirstTrials;
    public bool IsTrial => FlightCount() < TrialFlights;

    public void SaveCurrent(FlightData d) => Run("INSERT INTO current_flight VALUES(1, $d, $a) ON CONFLICT(one) DO UPDATE SET data = $d, saved_at = $a", ("$d", JsonSerializer.Serialize(d)), ("$a", Now()));

    public FlightData? LoadCurrent() => One<string>("SELECT data FROM current_flight") is { } json ? JsonSerializer.Deserialize<FlightData>(json) : null;

    // ---- achievements ----

    /// <summary>Gives everything the flights have earned and that is not there yet. If it cannot be written down now, the next time will do.</summary>
    /// <returns>Only the new ones, in the order they were earned.</returns>
    List<Award> Reward()
    {
        try
        {
            var earned = Core.Awards.From(Flown());
            if (earned.Count == One<long>("SELECT count(*) FROM achievements")) return [];
            using var t = _db.BeginTransaction();
            var fresh = earned.Where(a => Run("INSERT OR IGNORE INTO achievements VALUES($c, $a, $f)", ("$c", a.Code), ("$a", a.At.ToString("O")), ("$f", a.Flight)) > 0).ToList();
            t.Commit();
            return fresh;
        }
        catch (SqliteException) { return []; }
    }

    /// <summary>All flights, from the first to the last, as the achievements see them.</summary>
    List<Flown> Flown()
    {
        var days = Many("SELECT flight_id, day, seconds / 60 FROM study_days ORDER BY day", r => (Flight: r.GetString(0), Day: DateOnly.Parse(r.GetString(1), CultureInfo.InvariantCulture), Minutes: r.GetDouble(2))).ToLookup(x => x.Flight, x => (x.Day, x.Minutes));
        return Many("SELECT id, started_at, ended_at, arrived, warnings, points, studied_s / 60, rounds, subject_id FROM flights ORDER BY started_at, ended_at",
            r => new Flown(r.GetString(0), Time(r.GetString(1)), Time(r.GetString(2)), r.GetInt64(3) != 0, (int)r.GetInt64(4), r.GetDouble(5), r.GetDouble(6), (int)r.GetInt64(7), r.GetInt64(8), [.. days[r.GetString(0)]]));
    }

    /// <summary>Where every count of the achievements stands now.</summary>
    public Tally Counts() => Core.Awards.Follow(Flown()).Counts;

    /// <summary>From the first to the last. Those that came with the same flight stand in the order of the page.</summary>
    public List<Award> Awards()
    {
        var order = Core.Awards.Places.Concat(Core.Awards.Focus).Select((code, i) => (code, i)).ToDictionary(x => x.code, x => x.i);
        return [.. Many("""
            SELECT a.code, a.at, a.flight_id, ifnull(way.points, 0.0) FROM achievements a
            LEFT JOIN (SELECT id, sum(points) OVER (ORDER BY started_at, ended_at ROWS UNBOUNDED PRECEDING) AS points FROM flights) way ON way.id = a.flight_id
            """, r => new Award(r.GetString(0), Time(r.GetString(1)), r.GetString(2), r.GetDouble(3))).Where(a => order.ContainsKey(a.Code)).OrderBy(a => a.At).ThenBy(a => order[a.Code])];
    }

    static DateTimeOffset Time(string s) => DateTimeOffset.Parse(s, CultureInfo.InvariantCulture);

    /// <summary>The result and the end of the current flight are one step: points cannot be lost or given twice.</summary>
    /// <returns>The achievements this flight has brought.</returns>
    public List<Award> Finish(FlightData d, double points)
    {
        using var t = _db.BeginTransaction();
        bool isNew = Run("""
            INSERT OR IGNORE INTO flights(id, subject_id, subject, started_at, ended_at, planned_s, studied_s, arrived, reason, reason_text, points, trial, warnings, rounds)
            VALUES($id, $si, $s, $st, $en, $pl, $sd, $ar, $re, $rt, $po, $tr, $wa, $ro)
            """, ("$id", d.Id.ToString()), ("$si", d.SubjectId), ("$s", d.SubjectName), ("$st", d.StartedAt.ToString("O")), ("$en", Now()), ("$pl", d.Planned.TotalSeconds), ("$sd", d.Studied.TotalSeconds),
            ("$ar", d.State == FlightState.Arrived ? 1 : 0), ("$re", d.Reason?.ToString()), ("$rt", d.ReasonText), ("$po", points), ("$tr", d.Trial ? 1 : 0), ("$wa", d.Warnings), ("$ro", d.Rounds)) > 0;
        if (isNew) foreach (var (day, s) in d.SecondsByDay) Run("INSERT INTO study_days VALUES($f, $d, $s)", ("$f", d.Id.ToString()), ("$d", day), ("$s", s));
        Run("DELETE FROM current_flight");
        t.Commit();
        var fresh = isNew ? Reward() : [];
        if (isNew) BackUpToday();
        return fresh;
    }

    // ---- statistics ----

    /// <summary>The first day of study, or null when there were no flights yet.</summary>
    public DateOnly? FirstDay() => One<string>("SELECT min(day) FROM study_days") is { } d ? DateOnly.Parse(d, CultureInfo.InvariantCulture) : null;

    public DateOnly? LastDay() => One<string>("SELECT max(day) FROM study_days") is { } d ? DateOnly.Parse(d, CultureInfo.InvariantCulture) : null;

    /// <summary>
    /// Everything about the days from the first to the last one, both included. Time goes to the day it was spent on, so a flight through
    /// midnight is in two days; the flight itself belongs to the day it began. A removed list keeps its name here.
    /// </summary>
    public Summary Between(DateOnly first, DateOnly last)
    {
        string a = first.ToString("yyyy-MM-dd"), b = last.ToString("yyyy-MM-dd");
        const string subject = "ifnull((SELECT name FROM subjects WHERE id = f.subject_id), f.subject)", began = "substr(f.started_at, 1, 10) BETWEEN $a AND $b"; // the time is kept as the clock showed it then
        var days = Many("SELECT day, sum(seconds) / 60 FROM study_days WHERE day BETWEEN $a AND $b GROUP BY day", r => (r.GetString(0), r.GetDouble(1)), ("$a", a), ("$b", b)).ToDictionary(x => x.Item1, x => x.Item2);
        var flights = Many($"SELECT f.arrived, f.reason, f.studied_s / 60 - f.points FROM flights f WHERE {began}", r => (Arrived: r.GetInt64(0) != 0, Reason: r.IsDBNull(1) ? null : r.GetString(1), Lost: r.GetDouble(2)), ("$a", a), ("$b", b));
        return new(
            [.. Enumerable.Range(0, last.DayNumber - first.DayNumber + 1).Select(first.AddDays).Select(d => (d, days.GetValueOrDefault(d.ToString("yyyy-MM-dd"))))],
            Many($"SELECT {subject}, sum(s.seconds) / 60 AS m FROM study_days s JOIN flights f ON f.id = s.flight_id WHERE s.day BETWEEN $a AND $b GROUP BY f.subject_id ORDER BY m DESC", r => new Row(r.GetString(0), r.GetDouble(1)), ("$a", a), ("$b", b)),
            flights.Count(f => f.Arrived), flights.Count(f => !f.Arrived), flights.Where(f => !f.Arrived).Sum(f => f.Lost),
            [.. flights.Where(f => !f.Arrived).GroupBy(f => Enum.TryParse(f.Reason, out BreakReason r) ? r : BreakReason.Stopped).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2)],
            // What was permitted «for study» or turned out to be a window of the system did not distract
            Many("SELECT name, count(*) AS n FROM violations WHERE substr(at, 1, 10) BETWEEN $a AND $b AND outcome NOT IN ('permitted', 'service') GROUP BY name ORDER BY n DESC, name", r => new Row(r.GetString(0), r.GetInt64(1)), ("$a", a), ("$b", b)));
    }

    /// <summary>The journal of what has distracted. Flights, points and achievements stay. The copies forget it as well, otherwise it would only seem to be gone.</summary>
    public void ClearJournal()
    {
        const string forget = "DELETE FROM violations; VACUUM";
        Run(forget);
        foreach (var file in Directory.Exists(Copies) ? Directory.GetFiles(Copies, "*.db") : [])
            try { using var c = Open(file, SqliteOpenMode.ReadWrite); using var q = c.CreateCommand(); q.CommandText = forget; q.ExecuteNonQuery(); } catch (SqliteException) { } // a damaged copy, or a very old one
        BackUpToday();
    }
    public long JournalLines() => One<long>("SELECT count(*) FROM violations");

    /// <param name="outcome">permitted, service, pause, broken, cleared or trial.</param>
    public void AddViolation(Guid flight, string name, DateTimeOffset at, double seconds, string outcome) =>
        Run("INSERT INTO violations(flight_id, name, at, seconds, outcome) VALUES($f, $n, $a, $s, $o)", ("$f", flight.ToString()), ("$n", name), ("$a", at.ToString("O")), ("$s", seconds), ("$o", outcome));

    internal List<string> Outcomes() => Many("SELECT outcome FROM violations ORDER BY id", r => r.GetString(0));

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

    /// <summary>Tries a real record. False when the disk is full, the file is taken by another program or may not be changed.</summary>
    public bool CanSave() { try { SetSetting("checked", Now()); return true; } catch (SqliteException) { return false; } }

    public string Copies => Path.Combine(Folder, "backups");
    public DateTime? LastCopy() => Directory.Exists(Copies) ? Directory.GetFiles(Copies, "focus-rocket-*.db").Select(File.GetLastWriteTime).OrderDescending().Cast<DateTime?>().FirstOrDefault() : null;

    public Contents Contents() => ContentsOf(_db);
    static Contents ContentsOf(SqliteConnection c)
    {
        double Ask(string sql) { using var q = c.CreateCommand(); q.CommandText = sql; return Convert.ToDouble(q.ExecuteScalar(), CultureInfo.InvariantCulture); }
        return new((int)Ask("SELECT count(*) FROM subjects WHERE hidden = 0"), (int)Ask("SELECT count(*) FROM flights"), Ask("SELECT ifnull(sum(points), 0) FROM flights"));
    }

    /// <summary>What is in a copy. Null when the file is damaged, was made by a newer version or is something else. The file the program works with now is not a copy.</summary>
    public Contents? Look(string file)
    {
        if (Path.GetFullPath(file).Equals(Path.GetFullPath(Path.Combine(Folder, FileName)), StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            return With(file, c =>
            {
                using var q = c.CreateCommand();
                q.CommandText = "PRAGMA quick_check(1)";
                if (q.ExecuteScalar() is not "ok") return null;
                q.CommandText = "PRAGMA user_version";
                return q.ExecuteScalar() is >= 1L and <= SchemaVersion ? ContentsOf(c) : null;
            });
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Everything becomes as it was in the copy, in one step. What was here goes to a copy of its own first.</summary>
    public void TakeCopy(string file)
    {
        BackUp($"before-return-{DateTime.Now:yyyy-MM-dd-HHmmss}.db");
        With(file, c => { c.BackupDatabase(_db); return true; });
        Run("PRAGMA journal_mode=WAL");
        Prepare(null);
        BackUpToday();
    }

    /// <summary>
    /// The rocket goes back to the Earth: flights, points, achievements, statistics and the journal are gone, lists and settings stay.
    /// What was here goes to a copy of its own first, and without that copy nothing is touched.
    /// </summary>
    public void ResetProgress()
    {
        BackUp($"before-reset-{DateTime.Now:yyyy-MM-dd-HHmmss}.db");
        long trials = Math.Max(0, TrialFlights - FlightCount()); // the person knows the program already, so the trial flights do not come back
        using (var t = _db.BeginTransaction())
        {
            Run("DELETE FROM study_days; DELETE FROM flights; DELETE FROM violations; DELETE FROM achievements; DELETE FROM current_flight");
            SetSetting("trials", trials.ToString());
            t.Commit();
        }
        BackUpToday();
    }

    /// <summary>SQLite puts its own files beside the one it reads. The copy may lie on a flash drive or among the others, so another one is read in its place.</summary>
    static T With<T>(string file, Func<SqliteConnection, T> read)
    {
        string aside = Path.Combine(Path.GetTempPath(), $"focus-rocket-reading-{Guid.NewGuid():N}.db");
        try
        {
            File.Copy(file, aside);
            File.SetAttributes(aside, FileAttributes.Normal); // from a place where nothing may be changed it comes with the same ban
            using var c = Open(aside, SqliteOpenMode.ReadWrite);
            return read(c);
        }
        finally { foreach (var tail in new[] { "", "-wal", "-shm" }) File.Delete(aside + tail); }
    }

    static string TodayCopy => $"focus-rocket-{DateTime.Now:yyyy-MM-dd}.db";

    /// <summary>Every flight renews the copy of the day, so nothing is lost even if the program stays open for a week. Trouble with copies is not a reason to stop.</summary>
    void BackUpToday()
    {
        try
        {
            BackUp(TodayCopy);
            foreach (var old in Directory.GetFiles(Copies, "focus-rocket-*.db").OrderDescending().Skip(BackupsKept)) File.Delete(old);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SqliteException) { }
    }

    // The new copy takes the place of the old one only when it is ready
    void BackUp(string name)
    {
        string path = Path.Combine(Directory.CreateDirectory(Copies).FullName, name), fresh = path + ".new";
        File.Delete(fresh);
        using (var copy = Open(fresh, SqliteOpenMode.ReadWriteCreate)) _db.BackupDatabase(copy);
        File.Move(fresh, path, true);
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
