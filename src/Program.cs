using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PixelWorkers;

static class Program
{
    static readonly Tool[] Tools = [Tool.Codex, Tool.Claude, Tool.Antigravity];

    // Developer switches: --dump FILE writes the states, --sheet FILE draws every pose, --home DIR reads a fake user folder,
    // --connect TOOL (with --dump and --home) signs in to an imitation, --bench FILE times the polling, --cursor X pretends the mouse is there,
    // --feed URL (this computer only) replaces GitHub, --update-now accepts the update at once, --unseen shows nothing.
    [STAThread]
    static void Main(string[] args)
    {
        string? Arg(string n) => Array.IndexOf(args, n) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;
        var fake = Arg("--home");
        var probes = new Probes(fake ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            fake != null ? Path.Combine(fake, "Local") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), fake != null);

        var home = fake ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var local = fake != null ? Path.Combine(fake, "Local") : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var live = new Live(home, local, fake != null);
        var usage = new Usage(home, local, live);

        if (Arg("--dump") is { } dump)
        {
            var lines = probes.Poll().Select(p => $"{p.Tool,-12}{p.Activity,-9}{(p.AppRunning ? "on " : "off")} {p.LastActive.ToLocalTime():MM-dd HH:mm} {p.Name}  -> {Opener.Target(p)}");
            live.Refresh().Wait();
            if (Arg("--connect") is { } who && fake != null)                // twice: the first window is lost, the second one works
            {
                var t = Enum.Parse<Tool>(who);
                var states = new List<string> { $"before {live.HookOf(t)}" };
                var lost = Task.Run(() => live.Connect(t)); Thread.Sleep(3000); states.Add($"window open {live.HookOf(t)}");
                var again = Task.Run(() => live.Connect(t)); Task.WaitAll(lost, again); states.Add($"after {live.HookOf(t)}");
                lines = lines.Append("connect " + string.Join(", ", states)).ToList();
            }
            var left = usage.Read();
            lines = lines.Concat(Tools.Select(t => $"{t} {live.LinkOf(t)} {live.HookOf(t)} {live.Errors.GetValueOrDefault(t)}"));
            File.WriteAllLines(dump, lines.Concat(left.Select(q => q.ToString())).Concat(probes.Errors.Select(e => $"ERROR {e.Key} {e.Value}")));
            return;
        }
        if (Arg("--bench") is { } bench)
        {
            var me = System.Diagnostics.Process.GetCurrentProcess();
            var log = new List<string>();
            for (var i = 0; i < 40; i++)
            {
                probes.Poll(); me.Refresh();
                if (i % 13 == 0) log.Add($"poll {i}: cpu {me.TotalProcessorTime.TotalMilliseconds:F0} ms, handles {me.HandleCount}, {string.Join(" ", probes.Cost.Select(c => $"{c.Key} {c.Value:F1}ms"))}");
            }
            File.WriteAllLines(bench, log);
            return;
        }
        if (Arg("--sheet") is { } sheet) { SaveSheet(sheet); return; }

        if (Arg("--install") is { } place) { Updater.TakePlace(place, Arg("--after")); return; }
        Updater.Tidy(Arg("--after"));
        using var one = new Mutex(true, "PixelWorkers" + (fake != null ? "-test" : ""), out var first);
        if (!first) return;

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.SetColorMode(SystemColorMode.System);
        Application.EnableVisualStyles();
        var settings = Settings.Load();
        if (int.TryParse(Arg("--zoom"), out var zoom)) settings.Zoom = zoom;
        if (int.TryParse(Arg("--clear"), out var clear)) settings.GaugeClear = clear;
        if (int.TryParse(Arg("--gauge"), out var gauge)) settings.GaugeSize = gauge;
        Overlay.Film = Arg("--film") != null || args.Contains("--unseen");
        using var stage = new Stage(settings);
        if (int.TryParse(Arg("--cursor"), out var cx)) stage.FakeCursorX = cx;
        stage.Show();
        if (Arg("--film") is { } film) Film.Play(stage, film, Application.Exit);
        using var tray = Tray(stage);
        var updater = new Updater(Arg("--feed"));

        void Look() { var q = usage.Read(); try { stage.BeginInvoke(() => stage.Update(q)); } catch (InvalidOperationException) { } }   // closing
        stage.Hooks = live.HookOf;
        stage.Connect = t => Task.Run(async () => { await live.Connect(t); Look(); });
        stage.Opened = () => { if (Tools.Any(t => live.HookOf(t) == Hook.Open)) Task.Run(async () => { await live.Refresh(); Look(); }); };     // signed in elsewhere
        using var stop = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            for (var n = 0; !stop.IsCancellationRequested; n++)
            {
                var q = n % 15 == 0 ? usage.Read() : null;
                var p = probes.Poll();
                try { stage.BeginInvoke(() => { if (q != null) stage.Update(q); stage.Update(p); }); } catch (InvalidOperationException) { return; }   // closing
                if (n % 300 == 2 && await updater.Check() is { } release)       // soon after the start, then every ten minutes
                    stage.BeginInvoke(() => { stage.Offer(updater, release); if (args.Contains("--update-now")) stage.Install(); });
                await Task.Delay(2000, stop.Token);
            }
        });
        _ = Task.Run(async () =>
        {
            for (var first = true; !stop.IsCancellationRequested; first = false)
            {
                if (first || settings.Gauges) { await live.Refresh(); Look(); }
                await Task.Delay(settings.Gauges ? TimeSpan.FromMinutes(5) : TimeSpan.FromSeconds(5), stop.Token);
            }
        });
        Application.Run();
        stop.Cancel();
        tray.Visible = false;
    }

    static NotifyIcon Tray(Stage stage)
    {
        var menu = new Ios.Menu();
        var hide = new ToolStripMenuItem("숨기기") { CheckOnClick = true };
        hide.CheckedChanged += (_, _) => stage.UserHidden = hide.Checked;
        menu.Items.AddRange([new ToolStripMenuItem("설정", null, (_, _) => stage.OpenSettings()), hide, new ToolStripSeparator(), new ToolStripMenuItem("종료", null, (_, _) => Application.Exit()) { Tag = Ios.Red }]);

        using var bmp = Sprites.Get(Tool.Gear, Pose.Sit, 0, false).Clone(new Rectangle(Sprites.CenterX - 12, 8, 24, 24), PixelFormat.Format32bppArgb);
        var icon = new NotifyIcon { Icon = System.Drawing.Icon.FromHandle(bmp.GetHicon()), Text = "Pixel Workers", ContextMenuStrip = menu, Visible = true };
        icon.DoubleClick += (_, _) => stage.OpenSettings();
        return icon;
    }

    static void SaveSheet(string file)
    {
        const int s = 4;
        if (Path.GetFileName(file).StartsWith("crowd"))
        {
            Pose[] show = [Pose.Walk, Pose.Work, Pose.Sleep, Pose.Ask];
            using var all = new Bitmap(4 * Sprites.W * 6, (Sprites.Characters.Count + 2) / 3 * Sprites.H * 3);
            using (var g = Graphics.FromImage(all))
            {
                g.Clear(Color.SlateGray);
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                for (var i = 0; i < Sprites.Characters.Count; i++)
                    for (var p = 0; p < 4; p++)
                        g.DrawImage(Sprites.Get(Sprites.Characters[i].Id, show[p], 2, false),
                            new Rectangle((i % 3 * 4 + p) * Sprites.W * 2, i / 3 * Sprites.H * 3, Sprites.W * 2, Sprites.H * 2));
            }
            all.Save(file);
            return;
        }
        var poses = Enum.GetValues<Pose>();
        using var bmp = new Bitmap(poses.Length * Sprites.W * s, 10 * Sprites.H * s);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.SlateGray);
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            foreach (var t in Enum.GetValues<Tool>())
                foreach (var p in poses)
                    for (var f = 0; f < 2; f++)
                        g.DrawImage(Sprites.Get(t, p, p == Pose.Ask ? 2 + f : f, false, f == 1), new Rectangle((int)p * Sprites.W * s, ((int)t * 2 + f) * Sprites.H * s, Sprites.W * s, Sprites.H * s));
        }
        bmp.Save(file);
    }
}
