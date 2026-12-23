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
    const string Feed = "https://api.github.com/repos/ermuks/ViewWorker/releases/latest";
    const string Asset = "PixelWorkers.zip", Aside = ".old";

    public static readonly Version Current = Three(typeof(Updater).Assembly.GetName().Version!);
    static readonly string Here = AppContext.BaseDirectory;

    readonly string _feed;
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(5) };

    /// <param name="testFeed">Another feed for tests; only this computer is accepted.</param>
    public Updater(string? testFeed = null)
    {
        _feed = testFeed != null && new Uri(testFeed).IsLoopback ? testFeed : Feed;
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("PixelWorkers", Current.ToString()));
    }

    /// <summary>The newest release if it is newer than this app; null when there is none or GitHub cannot be reached.</summary>
    public async Task<Release?> Check()
    {
        try
        {
            using var doc = JsonDocument.Parse(await _http.GetStringAsync(_feed));
            var j = doc.RootElement;
            if (!Version.TryParse(j.GetProperty("tag_name").GetString()?.TrimStart('v'), out var v) || Three(v) <= Current) return null;
            foreach (var a in j.GetProperty("assets").EnumerateArray())
                if (a.GetProperty("name").GetString() == Asset && a.TryGetProperty("digest", out var d) && d.GetString() is { } sum && sum.StartsWith("sha256:"))
                    return new Release(Three(v), a.GetProperty("browser_download_url").GetString()!, sum[7..]);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException) { }
        return null;
    }

    /// <summary>Downloads, checks and swaps in the release, then starts it. Throws with the old version intact if anything fails.</summary>
    public async Task Install(Release r, Action<int> progress)
    {
        var work = Directory.CreateTempSubdirectory("PixelWorkers-").FullName;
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
            Swap(fresh);
            Restart(exe);
        }
        finally { try { Directory.Delete(work, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    /// <summary>Windows lets a running program be renamed but not overwritten, so the old files step aside first.</summary>
    static void Swap(string fresh)
    {
        var undo = new Stack<Action>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(fresh, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(Here, Path.GetRelativePath(fresh, file));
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

    static void Restart(string exe)
    {
        var start = new ProcessStartInfo(Path.Combine(Here, exe)) { UseShellExecute = false };
        var args = Environment.GetCommandLineArgs().Skip(1).ToList();
        if (args.IndexOf("--after") is >= 0 and var i) args.RemoveRange(i, Math.Min(2, args.Count - i));
        foreach (var a in args) start.ArgumentList.Add(a);
        start.ArgumentList.Add("--after"); start.ArgumentList.Add(Environment.ProcessId.ToString());
        Process.Start(start);
    }

    /// <summary>After an update: waits for the old version to leave, then removes its files.</summary>
    public static void Tidy(string? after)
    {
        if (int.TryParse(after, out var pid))
            try { using var p = Process.GetProcessById(pid); p.WaitForExit(15000); }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
        foreach (var f in Directory.EnumerateFiles(Here, "*" + Aside, SearchOption.AllDirectories))
            try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static Version Three(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
