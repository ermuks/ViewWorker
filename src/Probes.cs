using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PixelWorkers;

public enum Tool { Codex, Claude, Antigravity, Gear, Mouse }      // the gear is the settings and the mouse an update, not tools
public enum Activity { Idle, Working, Waiting, Unknown }

/// <summary>One project of one tool, which is one character on screen.</summary>
public record Project(Tool Tool, string Key, string Name, Activity Activity, DateTimeOffset LastActive, bool AppRunning, string Link,
    string Question = "");      // set when the last answer ended in a question, rather than the app being blocked on one

/// <summary>Reads what the three tools already write to disk. Never writes, never holds a lock between polls.</summary>
public class Probes(string home, string localAppData, bool ignoreProcesses = false)
{
    static readonly TimeSpan Recent = TimeSpan.FromDays(7);
    static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(30);
    static readonly TimeSpan QuestionAge = TimeSpan.FromMinutes(30);
    const int MaxIdlePerTool = 3;

    readonly Dictionary<Tool, (List<Project> Projects, DateTimeOffset At)> _good = [];
    readonly Dictionary<string, (DateTime Mtime, DesktopSession? S)> _desktopCache = [];
    public readonly Dictionary<Tool, string> Errors = [];

    public readonly Dictionary<Tool, double> Cost = [];

    record Entry(string Key, string Name, Activity Activity, DateTimeOffset At, string Link = "", string Question = "");
    record DesktopSession(string Cwd, string Title, DateTimeOffset At, bool Archived);

    public List<Project> Poll()
    {
        var all = new List<Project>();
        FindStarts();
        foreach (var (tool, read) in new (Tool, Func<(List<Entry>, bool)>)[]
                 { (Tool.Codex, Codex), (Tool.Claude, Claude), (Tool.Antigravity, Antigravity) })
        {
            var t0 = Stopwatch.GetTimestamp();
            try
            {
                var (entries, running) = read();
                _good[tool] = (Summarize(tool, entries, running), DateTimeOffset.Now);
                Errors.Remove(tool);
            }
            catch (Exception e) { Errors[tool] = e.GetType().Name + ": " + e.Message; }

            Cost[tool] = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            if (!_good.TryGetValue(tool, out var g)) continue;
            // A short read failure keeps the last answer; a lasting one must not pose as a real state.
            all.AddRange(DateTimeOffset.Now - g.At > GiveUp
                ? g.Projects.Select(p => p with { Activity = Activity.Unknown }) : g.Projects);
        }
        return all;
    }

    static List<Project> Summarize(Tool tool, List<Entry> entries, bool running)
    {
        var projects = entries.GroupBy(e => e.Key, StringComparer.OrdinalIgnoreCase).Select(g =>
        {
            var latest = g.MaxBy(e => e.At)!;
            var a = g.Any(e => e.Activity == Activity.Waiting) ? Activity.Waiting
                  : g.Any(e => e.Activity == Activity.Working) ? Activity.Working : Activity.Idle;
            var name = g.Where(e => e.Name != "").OrderByDescending(e => e.At).FirstOrDefault()?.Name ?? tool.ToString();
            // A double click should land on the conversation that made the character work or ask.
            var link = g.Where(e => e.Link != "").OrderByDescending(e => e.Activity == a).ThenByDescending(e => e.At).FirstOrDefault()?.Link ?? "";
            return new Project(tool, tool + "|" + g.Key.ToLowerInvariant(), name, a, latest.At, running, link,
                a == Activity.Waiting && g.All(e => e.Activity != Activity.Waiting || e.Question != "")
                    ? g.Where(e => e.Question != "").MaxBy(e => e.At)!.Question : "");
        }).OrderByDescending(p => p.LastActive).ToList();

        var busy = projects.Where(p => p.Activity != Activity.Idle).ToList();
        var idle = projects.Where(p => p.Activity == Activity.Idle).ToList();
        var shown = idle.Where(p => DateTimeOffset.Now - p.LastActive < Recent).Take(Math.Max(0, MaxIdlePerTool - busy.Count)).ToList();
        if (busy.Count + shown.Count == 0) shown = idle.Take(1).ToList();   // every tool in use keeps one character
        return [.. busy, .. shown];
    }

    // ---- Codex: the thread database records a status for each turn
    (List<Entry>, bool) Codex()
    {
        var state = Path.Combine(home, ".codex", "state_5.sqlite");
        var history = Path.Combine(home, ".codex", "thread_history_1.sqlite");
        if (!File.Exists(state)) return ([], false);
        var started = StartOf("codex");
        var now = DateTimeOffset.Now;
        var list = new List<Entry>();

        using var db = Open(state);
        using var hist = Open(history);
        using var turn = hist.CreateCommand();
        turn.CommandText = "select status, started_at, turn_id, final_agent_item_id from thread_turns where thread_id=$id order by rollout_ordinal desc limit 1";
        var id = turn.Parameters.Add("$id", SqliteType.Text);

        using var item = hist.CreateCommand();
        item.CommandText = "select item_json from thread_items where thread_id=$id and turn_id=$turn and item_id=$item";
        var itemKeys = new[] { "$id", "$turn", "$item" }.Select(k => item.Parameters.Add(k, SqliteType.Text)).ToArray();

        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            select t.id, t.cwd, t.project_id, p.name, substr(coalesce(nullif(t.name,''), t.title), 1, 200), t.updated_at, coalesce(t.thread_source,'')
            from threads t left join projects p on p.id = t.project_id
            where t.archived = 0 order by t.updated_at desc limit 120
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var at = DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(5));
            var working = false;
            var question = "";
            if (started != null && now - at < TimeSpan.FromHours(3))
            {
                id.Value = r.GetString(0);
                using var t = turn.ExecuteReader();
                // A crash leaves "inProgress" behind for good, so the turn must be newer than the running app.
                if (t.Read())
                {
                    working = t.GetString(0) == "inProgress" && !t.IsDBNull(1)
                              && DateTimeOffset.FromUnixTimeSeconds(t.GetInt64(1)) >= started.Value.AddSeconds(-5);
                    if (t.GetString(0) == "completed" && !t.IsDBNull(3) && r.GetString(6) == "user" && now - at < QuestionAge)
                    {
                        (itemKeys[0].Value, itemKeys[1].Value, itemKeys[2].Value) = (r.GetString(0), t.GetString(2), t.GetString(3));
                        if (item.ExecuteScalar() is string json && CodexAsks(json)) question = t.GetString(2);
                    }
                }
            }
            var cwd = CleanPath(r.GetString(1));
            var adHoc = cwd.Contains(@"\Documents\Codex\", StringComparison.OrdinalIgnoreCase);
            var title = r.GetString(6) == "user" ? OneLine(r.GetString(4)) : "";
            list.Add(new Entry(
                r.IsDBNull(2) ? cwd : r.GetString(2),
                !r.IsDBNull(3) ? r.GetString(3) : adHoc ? title : Leaf(cwd),
                working ? Activity.Working : question != "" ? Activity.Waiting : Activity.Idle, at,
                r.GetString(6) == "user" ? "codex://threads/" + Uri.EscapeDataString(r.GetString(0)) : "", question));
        }
        return (list, started != null);
    }

    static bool CodexAsks(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var j = doc.RootElement;
        return j.TryGetProperty("questions", out var q) && q.ValueKind == JsonValueKind.Array && q.GetArrayLength() > 0 || EndsAsking(Str(j, "text"));
    }

    /// <summary>True when the last line of an answer is a question to the user.</summary>
    static bool EndsAsking(string text)
    {
        var end = text.TrimEnd().TrimEnd(' ', '*', '_', '`', '"', ')', '\u201d');
        return end.EndsWith('?') || end.EndsWith('\uff1f');
    }

    // ---- Claude: every live session keeps a small status file; the desktop app lists the past ones
    (List<Entry>, bool) Claude()
    {
        var list = new List<Entry>();
        var titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var roots = new[] { Path.Combine(localAppData, "Claude-Data"),
                            Path.Combine(localAppData, "Packages", "Claude_pzs8sxrjxfjjc", "LocalCache", "Local", "Claude-Data") };
        foreach (var file in roots.Where(Directory.Exists).SelectMany(d => Directory.GetDirectories(d, "claude*"))
                     .Select(d => Path.Combine(d, "claude-code-sessions")).Where(Directory.Exists)
                     .SelectMany(d => Directory.EnumerateFiles(d, "local_*.json", SearchOption.AllDirectories)))
        {
            if (ReadDesktop(file) is not { } s) continue;
            titles[Path.GetFileNameWithoutExtension(file)] = s.Title;
            if (!s.Archived) list.Add(new Entry(s.Cwd, ClaudeName(s.Cwd, s.Title), Activity.Idle, s.At, ClaudeLink(Path.GetFileNameWithoutExtension(file))));
        }

        var live = Path.Combine(home, ".claude", "sessions");
        var any = false;
        if (Directory.Exists(live))
            foreach (var file in Directory.EnumerateFiles(live, "*.json"))
            {
                try
                {
                    using var doc = JsonDocument.Parse(ReadShared(file));
                    var j = doc.RootElement;
                    if (!IsAlive(j.GetProperty("pid").GetInt32(), Str(j, "procStart"))) continue;
                    var cwd = CleanPath(Str(j, "cwd"));
                    if (Leaf(cwd) == Live.Place) continue;          // our own question about the usage
                    any = true;
                    var title = titles.GetValueOrDefault(Str(j, "hostSessionId"), Str(j, "name"));
                    var a = Str(j, "status") switch
                    { "busy" => Activity.Working, "waiting" => Activity.Waiting, _ => Activity.Idle };

                    var ms = j.TryGetProperty("statusUpdatedAt", out var u) ? u.GetInt64() : j.GetProperty("startedAt").GetInt64();
                    var at = DateTimeOffset.FromUnixTimeMilliseconds(ms);
                    var question = a == Activity.Idle && DateTimeOffset.Now - at < QuestionAge ? ClaudeQuestion(Str(j, "sessionId")) : "";
                    if (question != "") a = Activity.Waiting;
                    list.Add(new Entry(cwd, ClaudeName(cwd, title), a, at, ClaudeLink(Str(j, "hostSessionId")), question));
                }
                catch (Exception e) when (e is JsonException or IOException or KeyNotFoundException) { } // file being rewritten
            }
        return (list, any || StartOf("claude") != null);
    }

    readonly Dictionary<string, (string File, DateTime Mtime, string Question)> _transcripts = [];

    /// <summary>The id of the session's last answer if that answer ends in a question, else "".</summary>
    string ClaudeQuestion(string session)
    {
        var projects = Path.Combine(home, ".claude", "projects");
        if (session == "" || !Directory.Exists(projects)) return "";
        if (!_transcripts.TryGetValue(session, out var c) || !File.Exists(c.File))
        {
            var found = Directory.EnumerateDirectories(projects).Select(d => Path.Combine(d, session + ".jsonl")).FirstOrDefault(File.Exists);
            if (found == null) return "";
            c = (found, default, "");
        }
        var mtime = File.GetLastWriteTimeUtc(c.File);
        if (mtime != c.Mtime) _transcripts[session] = c = (c.File, mtime, LastQuestion(c.File));
        return c.Question;
    }

    static string LastQuestion(string file)
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        s.Seek(-Math.Min(s.Length, 256 * 1024), SeekOrigin.End);        // transcripts grow to 100 MB and more
        using var r = new StreamReader(s);
        foreach (var line in r.ReadToEnd().Split('\n').Reverse())
        {
            if (!line.StartsWith('{') || !line.Contains("\"type\":\"assistant\"")) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var j = doc.RootElement;
                if (Str(j, "type") != "assistant" || j.TryGetProperty("isSidechain", out var side) && side.ValueKind == JsonValueKind.True) continue;
                var text = j.GetProperty("message").GetProperty("content").EnumerateArray().LastOrDefault(b => Str(b, "type") == "text");
                return text.ValueKind == JsonValueKind.Object && EndsAsking(Str(text, "text")) ? Str(j, "uuid") : "";
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
        }
        return "";
    }

    // Terminal sessions have no desktop id, so they carry no link.
    static string ClaudeLink(string id) => id.StartsWith("local_") ? "claude://code/continue?session=" + Uri.EscapeDataString(id) : "";

    static string ClaudeName(string cwd, string title) =>
        cwd.Contains(@"\scratch-workspaces\", StringComparison.OrdinalIgnoreCase) ? OneLine(title) : Leaf(cwd);

    DesktopSession? ReadDesktop(string file)
    {
        var mtime = File.GetLastWriteTimeUtc(file);
        if (_desktopCache.TryGetValue(file, out var c) && c.Mtime == mtime) return c.S;
        DesktopSession? s = null;
        try
        {
            using var doc = JsonDocument.Parse(ReadShared(file));
            var j = doc.RootElement;
            var cwd = CleanPath(Str(j, "cwd"));
            if (cwd != "" && j.TryGetProperty("lastActivityAt", out var at))
                s = new DesktopSession(cwd, Str(j, "title"), DateTimeOffset.FromUnixTimeMilliseconds(at.GetInt64()),
                    j.TryGetProperty("isArchived", out var x) && x.ValueKind == JsonValueKind.True);
        }
        catch (Exception e) when (e is JsonException or IOException) { return c.S; }
        _desktopCache[file] = (mtime, s);
        return s;
    }

    // ---- Antigravity: conversation index, plus the step status in each conversation's own database
    (List<Entry>, bool) Antigravity()
    {
        var dir = Path.Combine(home, ".gemini", "antigravity");
        var index = Path.Combine(dir, "conversation_summaries.db");
        if (!File.Exists(index)) return ([], false);
        var started = StartOf("Antigravity");
        var list = new List<Entry>();
        using var db = Open(index);
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            select conversation_id, title, last_modified_time, workspace_uris, status, nesting_depth
            from conversation_summaries where killed = 0 order by last_modified_time desc limit 60
            """;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            var at = DateTimeOffset.Parse(r.GetString(2), System.Globalization.CultureInfo.InvariantCulture);
            var file = Path.Combine(dir, "conversations", r.GetString(0) + ".db");
            var wal = File.Exists(file + "-wal") ? new DateTimeOffset(File.GetLastWriteTimeUtc(file + "-wal")) : at;
            var a = Activity.Idle;
            // Reading a database can touch its WAL, so that time only decides whether to look, never what is shown.
            if (started != null && (at >= started || wal >= started))
            {
                if (at >= started && r.GetString(4) is not ("" or "CASCADE_RUN_STATUS_IDLE")) a = Activity.Working;
                a = LastStep(file) switch { 1 or 2 or 8 => Activity.Working, 9 => Activity.Waiting, _ => a };
            }
            var folder = FirstFolder(r.GetString(3));
            var title = r.GetInt64(5) == 0 ? OneLine(r.GetString(1)) : "";
            list.Add(new Entry(folder != "" ? folder : r.GetString(0), folder != "" ? Leaf(folder) : title, a, at));
        }
        return (list, started != null);
    }

    // Step status: 1 pending, 2 running, 3 done, 6 cancelled, 7 error, 8 generating, 9 waiting for the user.
    static long LastStep(string file)
    {
        if (!File.Exists(file)) return 0;
        using var db = Open(file);
        using var cmd = db.CreateCommand();
        cmd.CommandText = "select status from steps order by idx desc limit 1";
        return cmd.ExecuteScalar() as long? ?? 0;
    }

    static string FirstFolder(string uris)
    {
        if (!uris.StartsWith('[')) return "";
        using var doc = JsonDocument.Parse(uris);
        var first = doc.RootElement.EnumerateArray().FirstOrDefault();
        if (first.ValueKind != JsonValueKind.String) return "";
        var path = Uri.UnescapeDataString(first.GetString()!.Replace("file:///", "")).Replace('/', '\\');
        return CleanPath(path);
    }

    // ---- shared helpers
    internal static SqliteConnection Open(string file)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = file, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 1 }.ToString());
        c.Open();
        return c;
    }

    readonly Dictionary<string, DateTimeOffset> _starts = new(StringComparer.OrdinalIgnoreCase);

    long _polls;

    void FindStarts()
    {
        if (_polls++ % 5 != 0) return;      // walking the process list is the dearest step; every 10 s is enough
        _starts.Clear();
        if (ignoreProcesses) return;
        foreach (var p in Process.GetProcesses())
            using (p)
                try
                {
                    var name = p.ProcessName;
                    if (!name.Equals("codex", StringComparison.OrdinalIgnoreCase) && !name.Equals("claude", StringComparison.OrdinalIgnoreCase)
                        && !name.Equals("Antigravity", StringComparison.OrdinalIgnoreCase)) continue;
                    var s = new DateTimeOffset(p.StartTime);
                    if (!_starts.TryGetValue(name, out var first) || s < first) _starts[name] = s;
                }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }

    DateTimeOffset? StartOf(string process) =>
        ignoreProcesses ? DateTimeOffset.MinValue.AddDays(1) : _starts.TryGetValue(process, out var s) ? s : null;

    bool IsAlive(int pid, string procStart)
    {
        if (ignoreProcesses) return true;
        try
        {
            using var p = Process.GetProcessById(pid);
            // Windows reuses process ids, so the start time has to match as well.
            return !long.TryParse(procStart, out var ft) || Math.Abs(p.StartTime.ToFileTimeUtc() - ft) < 10_000_000;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { return false; }
    }

    internal static string ReadShared(string file)
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    static string Str(JsonElement j, string name) =>
        j.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    static string CleanPath(string p) => (p.StartsWith(@"\\?\") ? p[4..] : p).TrimEnd('\\', '/');
    static string Leaf(string p) => Path.GetFileName(p) is { Length: > 0 } s ? s : p;
    static string OneLine(string s) => string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
