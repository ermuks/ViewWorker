using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PixelWorkers;

public enum Link { Unknown, Missing, SignedOut, Ready }
/// <summary>What the card of a tool offers: choosing a character, connecting, or waiting for that.</summary>
public enum Hook { Ready, Open, Busy }

/// <summary>
/// Asks the official command line tools for the figures of this moment. The tools use their own sign-in;
/// no password or token is ever read here. None of these questions costs any usage.
/// </summary>
public partial class Live(string home, string localAppData, bool test)
{
    public const string Place = "PixelUsage";
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(40);
    readonly ConcurrentDictionary<Tool, List<Gauge>> _last = [];
    readonly ConcurrentDictionary<Tool, Link> _links = [];
    readonly ConcurrentDictionary<Tool, Process> _busy = [];
    readonly SemaphoreSlim _one = new(1);

    public List<Gauge> Of(Tool t) => _last.GetValueOrDefault(t) ?? [];
    public Link LinkOf(Tool t) => _links.GetValueOrDefault(t);

    public async Task Refresh()
    {
        if (!await _one.WaitAsync(0)) return;
        try { await Task.WhenAll(Ask(Tool.Codex, "codex", Codex), Ask(Tool.Claude, "claude", Claude), Ask(Tool.Antigravity, "agy", Antigravity)); }
        finally { _one.Release(); }
    }

    async Task Ask(Tool tool, string name, Func<string, Task<(Link, List<Gauge>)>> ask)
    {
        if (Find(name) is not { } exe) { _links[tool] = Link.Missing; return; }
        try
        {
            var (link, got) = await ask(exe);
            // No figures can also be the network: only the tool itself can say whether it is signed in.
            if (link == Link.Unknown && !await SignedIn(tool, exe)) link = Link.SignedOut;
            if (link != Link.Unknown) _links[tool] = link;
            if (got.Count > 0) _last[tool] = got;
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OperationCanceledException or System.ComponentModel.Win32Exception) { Errors[tool] = $"{e.GetType().Name} {e.Message}"; }
    }
    /// <summary>For --dump.</summary>
    public readonly ConcurrentDictionary<Tool, string> Errors = [];

    // ---- Codex: its app server answers one question per line
    async Task<(Link, List<Gauge>)> Codex(string exe)
    {
        var line = await Run(exe, "app-server", async (p, stop) =>
        {
            async Task Say(string s) { await p.StandardInput.WriteLineAsync(s.AsMemory(), stop); await p.StandardInput.FlushAsync(stop); }
            await Say("""{"id":1,"method":"initialize","params":{"clientInfo":{"name":"pixel-workers","version":"1"}}}""");
            while (await p.StandardOutput.ReadLineAsync(stop) is { } l)
            {
                using var m = JsonDocument.Parse(l);
                if (!m.RootElement.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.Number) continue;
                if (id.GetInt32() == 1) { await Say("""{"method":"initialized"}"""); await Say("""{"id":2,"method":"account/rateLimits/read"}"""); }
                if (id.GetInt32() == 2) return l;
            }
            return "";
        });
        if (line == "") return (Link.Unknown, []);
        using var doc = JsonDocument.Parse(line);
        if (!doc.RootElement.TryGetProperty("result", out var result)) return (Link.Unknown, []);
        var all = new List<Gauge>();
        foreach (var slot in new[] { "primary", "secondary" })
        {
            if (!result.GetProperty("rateLimits").TryGetProperty(slot, out var w) || w.ValueKind != JsonValueKind.Object) continue;
            DateTimeOffset? resets = w.TryGetProperty("resetsAt", out var t) && t.ValueKind == JsonValueKind.Number ? DateTimeOffset.FromUnixTimeSeconds(t.GetInt64()) : null;
            all.Add(new Gauge(Tool.Codex, Usage.Window(w.GetProperty("windowDurationMins").GetInt64()), Usage.Rest(w.GetProperty("usedPercent").GetDouble()), DateTimeOffset.Now, resets));
        }
        return (Link.Ready, all);
    }

    // ---- Claude: "Current week (Fable): 12% used · resets Dec 26, 12pm (Asia/Seoul)"
    async Task<(Link, List<Gauge>)> Claude(string exe)
    {
        var text = await Run(exe, "-p /usage --output-format json --no-session-persistence --safe-mode --strict-mcp-config", Silent);
        using var doc = JsonDocument.Parse(text);
        var said = doc.RootElement.GetProperty("result").GetString() ?? "";
        var all = ReadClaude(said, DateTimeOffset.Now);
        if (all.Count > 0) return (Link.Ready, all);
        // Signed out it still answers, with the cost of the session or an error, but never with a limit.
        return (said.Contains("Failed to authenticate") ? Link.SignedOut : Link.Unknown, all);
    }

    public static List<Gauge> ReadClaude(string said, DateTimeOffset now)
    {
        var all = new List<Gauge>();
        foreach (Match m in ClaudeLine().Matches(said))
        {
            var name = m.Groups["week"] is { Success: true } w ? w.Value == "all models" ? "주간" : w.Value.Replace(" only", "") : "5시간";
            all.Add(new Gauge(Tool.Claude, name, Usage.Rest(double.Parse(m.Groups["used"].Value, CultureInfo.InvariantCulture)), now, Resets(m.Groups["at"].Value, now)));
        }
        return all;
    }

    [GeneratedRegex(@"^Current (?:session|week \((?<week>[^)]+)\)): (?<used>\d+(?:\.\d+)?)% used(?: · resets (?<at>[^(\r\n]+))?", RegexOptions.Multiline)]
    private static partial Regex ClaudeLine();

    static DateTimeOffset? Resets(string s, DateTimeOffset now)
    {
        // Local time; the year is only written when it is another one.
        string[] forms = ["MMM d, h:mmtt", "MMM d, htt", "MMM d, yyyy, h:mmtt", "MMM d, yyyy, htt", "h:mmtt", "htt"];
        if (!DateTime.TryParseExact(s.Trim(), forms, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return null;
        var at = new DateTimeOffset(t);
        return !s.Contains(',') && at < now ? at.AddDays(1) : at;
    }

    // ---- Antigravity: groups of models, each with a 5-hour and a weekly limit
    async Task<(Link, List<Gauge>)> Antigravity(string exe)
    {
        var text = await Run(exe, "usage --json", Silent);
        if (!text.TrimStart().StartsWith('{')) return (Link.Unknown, []);
        var all = ReadAntigravity(text, DateTimeOffset.Now);
        return (all.Count > 0 ? Link.Ready : Link.Unknown, all);
    }

    /// <summary>One gauge per window, for Antigravity's own Gemini models; the note names the other groups too.</summary>
    public static List<Gauge> ReadAntigravity(string json, DateTimeOffset now)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("command", out var c) || !c.TryGetProperty("data", out var d) || !d.TryGetProperty("groups", out var groups)) return [];
        var found = new List<(string Window, string Group, double Left, DateTimeOffset? Resets)>();
        foreach (var g in groups.EnumerateArray())
            foreach (var b in g.GetProperty("buckets").EnumerateArray())
            {
                if (b.TryGetProperty("disabled", out var off) && off.ValueKind == JsonValueKind.True) continue;
                if (!b.TryGetProperty("remaining_fraction", out var f) || f.ValueKind != JsonValueKind.Number) continue;
                var id = b.GetProperty("id").GetString() ?? "";
                var window = id.EndsWith("5h") ? "5시간" : id.EndsWith("weekly") ? "주간" : null;
                if (window == null) continue;
                DateTimeOffset? resets = b.TryGetProperty("reset_time", out var r) && r.ValueKind == JsonValueKind.String && r.TryGetDateTimeOffset(out var at) ? at : null;
                found.Add((window, id.StartsWith("gemini") ? "Gemini" : id.StartsWith("3p") ? "Claude·GPT" : id, Math.Clamp(f.GetDouble() * 100, 0, 100), resets));
            }
        return found.GroupBy(x => x.Window).OrderBy(x => x.Key == "주간").Select(x =>
        {
            var own = x.FirstOrDefault(q => q.Group == "Gemini", x.First());
            return new Gauge(Tool.Antigravity, x.Key, own.Left, now, own.Resets, x.Count() > 1 ? string.Join(", ", x.Select(q => $"{q.Group} {q.Left:F0}%")) : null);
        }).ToList();
    }

    // ---- running and finding the tools
    static Task<string> Silent(Process p, CancellationToken stop)
    {
        p.StandardInput.Close();                        // nobody is there to answer a question back
        return p.StandardOutput.ReadToEndAsync(stop);
    }

    async Task<string> Run(string exe, string args, Func<Process, CancellationToken, Task<string>> talk)
    {
        var place = Path.Combine(Path.GetTempPath(), Place);
        Directory.CreateDirectory(place);
        var info = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = place,
        };
        Clean(info);
        using var p = Process.Start(info)!;
        p.ErrorDataReceived += (_, _) => { };
        p.BeginErrorReadLine();
        using var stop = new CancellationTokenSource(Patience);
        try { return await talk(p, stop.Token); }
        finally { End(p); }
    }

    /// <summary>Another Claude session or an API key in the surroundings would answer for the wrong account.</summary>
    static void Clean(ProcessStartInfo info)
    {
        foreach (var k in info.Environment.Keys.Where(k => k.StartsWith("CLAUDE", StringComparison.OrdinalIgnoreCase) || k.StartsWith("ANTHROPIC", StringComparison.OrdinalIgnoreCase)).ToList()) info.Environment.Remove(k);
    }

    string? Find(string name)
    {
        IEnumerable<string> places = [Path.Combine(home, "bin")];
        if (!test)
        {
            // The registry too: a tool installed after this app started is not in its own PATH yet.
            string Kept(RegistryKey root, string key) { using var k = root.OpenSubKey(key); return k?.GetValue("Path") as string ?? ""; }
            var packages = Path.Combine(localAppData, "Microsoft", "WinGet", "Packages");
            places = string.Join(';', Environment.GetEnvironmentVariable("PATH"), Kept(Registry.CurrentUser, "Environment"), Kept(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"))
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(d => Environment.ExpandEnvironmentVariables(d.Trim('"'))).Where(Path.IsPathFullyQualified)
                .Concat([Path.Combine(home, ".local", "bin"), Path.Combine(localAppData, "agy", "bin"), Path.Combine(localAppData, "Microsoft", "WinGet", "Links")])
                .Concat(name != "codex" && Directory.Exists(packages) ? Directory.GetDirectories(packages, Package(name) + "_*") : []);
        }
        return places.Distinct().SelectMany(d => new[] { Path.Combine(d, name + ".exe"), Path.Combine(d, name + ".cmd") }).FirstOrDefault(File.Exists);
    }

    static string Package(string name) => name == "claude" ? "Anthropic.ClaudeCode" : "Google.AntigravityCLI";

    // ---- connecting
    /// <summary>Not knowing yet counts as connected, so nothing asks for a sign-in only because the network is away.</summary>
    public Hook HookOf(Tool t) => _busy.ContainsKey(t) ? Hook.Busy : LinkOf(t) switch
    {
        Link.SignedOut => Hook.Open,
        Link.Missing when t != Tool.Codex => Hook.Open,         // Codex leaves its figures in its logs as well
        _ => Hook.Ready,
    };

    /// <summary>Opens the official installer and sign-in in a window of their own. Asking again starts over, in case the window was lost.</summary>
    public async Task Connect(Tool t)
    {
        var name = t switch { Tool.Codex => "codex", Tool.Claude => "claude", _ => "agy" };
        if (_busy.TryRemove(t, out var before)) End(before);
        if (Find(name) == null)
        {
            if (!await Show(t, $"echo {t} 공식 CLI를 설치합니다. ({Package(name)}) & echo. & pause & winget install --exact --id {Package(name)} --source winget")) return;
        }
        if (Find(name) is not { } exe) return;
        if (!await SignedIn(t, exe) && !await Show(t, $"\"{exe}\" {(t == Tool.Claude ? "auth login" : "login")}")) return;
        await _one.WaitAsync(); _one.Release();         // a question asked before the sign-in must not count
        await Refresh();
    }

    async Task<bool> Show(Tool t, string what)
    {
        var info = new ProcessStartInfo("cmd.exe", $"/s /c \"{what} || (pause & exit 1)\"") { UseShellExecute = false, WorkingDirectory = home, CreateNoWindow = test };
        Clean(info);
        Process p;
        try { p = Process.Start(info)!; } catch (System.ComponentModel.Win32Exception) { return false; }
        _busy[t] = p;
        await p.WaitForExitAsync();
        // Started over meanwhile: the newer one carries on.
        return _busy.TryRemove(new(t, p)) && p.ExitCode == 0;
    }

    async Task<bool> SignedIn(Tool t, string exe)
    {
        var ok = false;
        await Run(exe, t switch { Tool.Codex => "login status", Tool.Claude => "auth status", _ => "login --status" }, async (p, stop) =>
        {
            var said = await Silent(p, stop);
            await p.WaitForExitAsync(stop);
            ok = p.ExitCode == 0;
            return said;
        });
        return ok;
    }

    static void End(Process p) { try { p.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { } }
}
