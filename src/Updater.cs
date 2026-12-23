using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace PixelWorkers;

public record Release(Version Version, string Url, string Sha256);

/// <summary>Finds a newer release on GitHub and puts it in the place of the running files.</summary>
public class Updater
{
    // Plain downloads: the GitHub API allows only 60 questions an hour for everyone behind one address.
    const string Feed = "https://github.com/ermuks/ViewWorker/releases/";
    const string Asset = "PixelWorkers.zip", Aside = ".old", TempName = "PixelWorkers-";

    public static readonly Version Current = Three(typeof(Updater).Assembly.GetName().Version!);
    static readonly string Here = AppContext.BaseDirectory;

    readonly string _feed;
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(5) };

    /// <param name="testFeed">Another feed for tests; only this computer is accepted.</param>
    public Updater(string? testFeed = null)
    {
        _feed = testFeed != null && new Uri(testFeed).IsLoopback ? testFeed : Feed;
        _http.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PixelWorkers", Current.ToString()));
    }

    /// <summary>The newest release if it is newer than this app; null when there is none or GitHub cannot be reached.</summary>
    public async Task<Release?> Check()
    {
        try
        {
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(_feed + "latest/download/latest.json"));
            var j = doc.RootElement;
            if (Version.TryParse(j.GetProperty("version").GetString(), out var v) && Three(v) > Current && j.GetProperty("sha256").GetString() is { Length: 64 } sum)
                return new Release(Three(v), $"{_feed}download/v{Three(v)}/{Asset}", sum);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { }
        return null;
    }

    /// <summary>
    /// Downloads and checks the release, then starts it from a temporary folder to take the place of this app.
    /// This app must close right after. It never replaces its own file: a single-file program still reads from it while running.
    /// </summary>
    public async Task Install(Release r, Action<int> progress)
    {
        using (File.Create(Path.Combine(Here, "update.tmp"), 1, FileOptions.DeleteOnClose)) { }     // a folder we may not write to fails here, not halfway
        var work = Directory.CreateTempSubdirectory(TempName).FullName;
        try
        {
            var zip = Path.Combine(work, Asset);
            using (var answer = await _http.GetAsync(r.Url, HttpCompletionOption.ResponseHeadersRead))
            {
                answer.EnsureSuccessStatusCode();
                var total = answer.Content.Headers.ContentLength ?? 0;
                await using var from = await answer.Content.ReadAsStreamAsync();
                await using var to = File.Create(zip);
                var buffer = new byte[81920];
                long done = 0;
                for (int n; (n = await from.ReadAsync(buffer)) > 0;)
                {
                    await to.WriteAsync(buffer.AsMemory(0, n));
                    done += n;
                    if (total > 0) progress((int)(done * 100 / total));
                }
            }
            await using (var s = File.OpenRead(zip))
                if (!Convert.ToHexString(await SHA256.HashDataAsync(s)).Equals(r.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The download does not match its checksum.");

            var fresh = Path.Combine(work, "new");
            ZipFile.ExtractToDirectory(zip, fresh);             // refuses entries that point outside the folder
            var exe = Path.GetFileName(Environment.ProcessPath!);
            if (!File.Exists(Path.Combine(fresh, exe))) throw new InvalidDataException("The download has no " + exe);
            Start(Path.Combine(fresh, exe), ["--install", Here, .. Args()]);
        }
        catch { Remove(work); throw; }
    }

    /// <summary>Runs in the new version, from the temporary folder: waits for the old one to close, takes its place and starts there.</summary>
    public static void TakePlace(string target, string? after)
    {
        WaitFor(after);
        try { Swap(Here, target); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }      // the old version is back in place and offers the update again
        Start(Path.Combine(target, Path.GetFileName(Environment.ProcessPath!)), Args());
    }

    /// <summary>The old files step aside first, so that any failure can put them back.</summary>
    static void Swap(string fresh, string home)
    {
        var undo = new Stack<Action>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(fresh, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(home, Path.GetRelativePath(fresh, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (File.Exists(target))
                {
                    File.Move(target, target + Aside, true);
                    undo.Push(() => File.Move(target + Aside, target, true));
                }
                undo.Push(() => File.Delete(target));
                File.Copy(file, target);
            }
        }
        catch
        {
            foreach (var step in undo) step();
            throw;
        }
    }

    /// <summary>What this app was started with, without the words that belong to an update.</summary>
    static List<string> Args()
    {
        var args = Environment.GetCommandLineArgs().Skip(1).ToList();
        foreach (var word in new[] { "--after", "--install" })
            if (args.IndexOf(word) is >= 0 and var i) args.RemoveRange(i, Math.Min(2, args.Count - i));
        return args;
    }

    static void Start(string exe, IEnumerable<string> args)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
        foreach (var a in args) start.ArgumentList.Add(a);
        start.ArgumentList.Add("--after"); start.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(start)?.Dispose();
    }

    static void WaitFor(string? process)
    {
        if (int.TryParse(process, out var pid))
            try { using var p = Process.GetProcessById(pid); p.WaitForExit(15000); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    static void Remove(string folder)
    {
        try { Directory.Delete(folder, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>After an update: waits for the helper to leave, then removes what the update left behind.</summary>
    public static void Tidy(string? after)
    {
        if (after == null) return;
        WaitFor(after);
        foreach (var f in Directory.EnumerateFiles(Here, "*" + Aside, SearchOption.AllDirectories))
            try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        foreach (var d in Directory.EnumerateDirectories(Path.GetTempPath(), TempName + "*")) Remove(d);
    }

    static Version Three(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
