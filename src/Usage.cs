using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PixelWorkers;

/// <summary>One limit of a plan. Left is null when the last known figure belongs to a window that is over.</summary>
public record Gauge(Tool Tool, string Name, double? Left, DateTimeOffset At, DateTimeOffset? Resets, string? Note = null)
{
    public bool Old => DateTimeOffset.Now - At > TimeSpan.FromMinutes(30);
}

/// <summary>
/// What is left of each plan: what the official tools answer, or else the figures the apps saved themselves. Only limits the plan really has are
/// reported by the apps, so a plan without a 5-hour limit simply yields no such gauge.
/// </summary>
public class Usage(string home, string localAppData, Live live)
{
    readonly Dictionary<string, (long Length, JsonElement? Limits, DateTimeOffset At)> _rollouts = [];

    public List<Gauge> Read()
    {
        var all = new List<Gauge>();
        foreach (var (tool, read) in new (Tool, Func<IEnumerable<Gauge>>)[] { (Tool.Codex, Codex), (Tool.Claude, Claude), (Tool.Antigravity, () => []) })
        {
            var now = live.Of(tool);
            try
            {
                var saved = now.Count > 0 && !now[0].Old ? [] : read().ToList();
                all.AddRange(saved.Count > 0 && (now.Count == 0 || saved[0].At > now[0].At) ? saved : now.Select(q => q.Resets < DateTimeOffset.Now ? q with { Left = null } : q));
            }
            catch (Exception e) when (e is IOException or SqliteException or JsonException or UnauthorizedAccessException or KeyNotFoundException or InvalidOperationException) { all.AddRange(now); }
        }
        return all;
    }

    /// <summary>Codex writes its limits into the conversation log with every answer.</summary>
    IEnumerable<Gauge> Codex()
    {
        var file = Path.Combine(home, ".codex", "state_5.sqlite");
        if (!File.Exists(file)) yield break;
        var logs = new List<string>();
        using (var db = Probes.Open(file))
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = "select rollout_path from threads order by updated_at desc limit 8";
            using var r = cmd.ExecuteReader();
            while (r.Read()) logs.Add(r.GetString(0));
        }
        var newest = logs.Where(File.Exists).Select(Limits).Where(x => x.Limits != null).OrderByDescending(x => x.At).FirstOrDefault();
        if (newest.Limits is not { } limits) yield break;
        foreach (var slot in new[] { "primary", "secondary" })
        {
            if (!limits.TryGetProperty(slot, out var w) || w.ValueKind != JsonValueKind.Object) continue;
            var minutes = w.GetProperty("window_minutes").GetInt64();
            DateTimeOffset? resets = w.TryGetProperty("resets_at", out var t) && t.ValueKind == JsonValueKind.Number ? DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()) : null;
            yield return new Gauge(Tool.Codex, Window(minutes), resets < DateTimeOffset.Now ? null : Rest(w.GetProperty("used_percent").GetDouble()), newest.At, resets);
        }
    }

    (JsonElement? Limits, DateTimeOffset At) Limits(string file)
    {
        using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (_rollouts.TryGetValue(file, out var c) && c.Length == s.Length) return (c.Limits, c.At);
        s.Seek(-Math.Min(s.Length, 512 * 1024), SeekOrigin.End);
        using var r = new StreamReader(s);
        foreach (var line in r.ReadToEnd().Split('\n').Reverse())
        {
            if (!line.StartsWith('{') || !line.Contains("\"rate_limits\"") || !line.Contains("\"token_count\"")) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var limits = doc.RootElement.GetProperty("payload").GetProperty("rate_limits");
                // Other ids are side limits of single models; "codex" is the plan itself.
                if (limits.ValueKind != JsonValueKind.Object || limits.TryGetProperty("limit_id", out var id) && id.GetString() is not (null or "codex")) continue;
                c = (s.Length, limits.Clone(), doc.RootElement.GetProperty("timestamp").GetDateTimeOffset());
                _rollouts[file] = c;
                return (c.Limits, c.At);
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
        }
        // Nothing new in the tail: an older figure from this log still counts.
        _rollouts[file] = c = (s.Length, c.Limits, c.At);
        return (c.Limits, c.At);
    }

    /// <summary>Claude Desktop keeps a history of the figures it has shown.</summary>
    IEnumerable<Gauge> Claude()
    {
        var root = Path.Combine(localAppData, "Claude-Data");
        if (!Directory.Exists(root)) yield break;
        var last = Directory.GetDirectories(root, "claude*").Select(d => Path.Combine(d, "plan-usage-history.json")).Where(File.Exists)
            .SelectMany(f => { using var doc = JsonDocument.Parse(Probes.ReadShared(f)); return doc.RootElement.GetProperty("samples").EnumerateArray().Select(x => x.Clone()).ToList(); })
            .OrderByDescending(x => x.GetProperty("t").GetInt64()).FirstOrDefault();
        if (last.ValueKind != JsonValueKind.Object) yield break;
        var at = DateTimeOffset.FromUnixTimeMilliseconds(last.GetProperty("t").GetInt64());
        foreach (var (key, name, window) in new[] { ("fh", "5시간", TimeSpan.FromHours(5)), ("sd", "주간", TimeSpan.FromDays(7)) })
            if (last.GetProperty("u").TryGetProperty(key, out var used) && used.ValueKind == JsonValueKind.Number)
                yield return new Gauge(Tool.Claude, name, DateTimeOffset.Now - at > window ? null : Rest(used.GetDouble()), at, null);
    }

    internal static string Window(long minutes) => minutes switch { 300 => "5시간", 10080 => "주간", < 1440 => $"{minutes / 60}시간", _ => $"{minutes / 1440}일" };
    internal static double Rest(double used) => Math.Clamp(100 - used, 0, 100);
}
