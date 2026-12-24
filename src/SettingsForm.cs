using Microsoft.Win32;

namespace PixelWorkers;

/// <summary>Every change applies at once, on the characters behind this window; there is nothing to confirm.</summary>
sealed class SettingsForm : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const int Wide = 360, Tall = 633, Bar = 52, Edge = 16;
    static readonly Tool[] Tools = [Tool.Codex, Tool.Claude, Tool.Antigravity];
    static SettingsForm? _open;

    readonly Settings _s;
    readonly Action _apply;
    readonly Func<Tool, Hook> _hook;
    readonly Action<Tool> _connect;
    readonly Panel _main, _who;
    readonly System.Windows.Forms.Timer _beat = new() { Interval = 130 };
    readonly Dictionary<Tool, Ios.Tile> _cards = [];
    readonly List<Ios.Tile> _crowd = [];
    readonly Label _title;
    readonly Bubble _frame = new();
    readonly List<Ios.Slider> _sliders = [];
    (Point, Rectangle) _placed;
    readonly Ios.Switch _shown;
    Tool _tool;

    public static bool IsOpen => _open != null;
    public static void Shut() => _open?.Close();

    /// <summary>Keeps the bubble above its character. Waits while a slider is being dragged, so it is not pulled from under the mouse.</summary>
    public static void Follow(Point tip, Rectangle area)
    {
        if (_open is { } f && !f._sliders.Any(q => q.Dragging)) f.Place(tip, area);
    }

    public static void Open(Settings s, Action changed, Point tip, Rectangle area, Func<Tool, Hook>? hook = null, Action<Tool>? connect = null)
    {
        void Apply() { changed(); try { s.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        if (_open == null) { _open = new SettingsForm(s, Apply, hook ?? (_ => Hook.Ready), connect ?? (_ => { })); _open.FormClosed += (_, _) => _open = null; _open.Place(tip, area); _open._frame.Show(); _open.Show(_open._frame); }
        _open.Activate();
    }

    SettingsForm(Settings s, Action apply, Func<Tool, Hook> hook, Action<Tool> connect)
    {
        (_s, _apply, _hook, _connect) = (s, apply, hook, connect);
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Pixel Workers 설정"; Font = new Font("Malgun Gothic", 10f); BackColor = Ios.Back; ForeColor = Ios.Ink;
        FormBorderStyle = FormBorderStyle.None; TopMost = true; KeyPreview = true; DoubleBuffered = true;
        if (Overlay.Film) Opacity = 0;
        StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; ClientSize = new Size(Wide, Tall);

        Panel Page() => new() { Size = ClientSize, BackColor = Ios.Back };
        Label Title(string t) => new()
        {
            Text = t, Font = new Font(Font.FontFamily, 11f, FontStyle.Bold), Bounds = new Rectangle(90, 0, Wide - 180, Bar), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Ios.Ink,
        };
        Ios.Link Done() { var b = new Ios.Link { Text = "완료", Bounds = new Rectangle(Wide - 76, 8, 60, 36), Where = TextFormatFlags.Right, Font = new Font(Font, FontStyle.Bold) }; b.Click += (_, _) => Close(); return b; }

        // ---- the first page
        _main = Page();
        var y = Bar + 4;
        void Group(params Control[] rows)
        {
            var g = new Ios.Group { Left = Edge, Top = y, Width = Wide - 2 * Edge };
            var at = 2;
            foreach (var r in rows) { r.SetBounds(Ios.Group.Side, at, g.Width - 2 * Ios.Group.Side, 48); at += 49; g.Controls.Add(r); }
            g.Height = at + 1;
            _main.Controls.Add(g);
            y += g.Height + 16;
        }

        var top = new Ios.Group { Left = Edge, Top = y, Width = Wide - 2 * Edge, Height = 124 };
        foreach (var tool in Tools)
        {
            var card = new Ios.Tile { Bounds = new Rectangle(10 + _cards.Count * 104, 10, 100, 104), Text = tool.ToString(), Beat = _cards.Count, Logo = Stage.Logo(tool), Font = new Font(Font.FontFamily, 9.5f) };
            card.Click += (_, _) => Choose(tool);
            _cards[tool] = card;
            top.Controls.Add(card);
        }
        _main.Controls.Add(top);
        y += top.Height + 16;

        var size = new Ios.Slider { Text = "크기", Min = Settings.MinZoom, Max = Settings.MaxZoom, Value = s.Zoom };
        size.Moved += v => { s.Zoom = v; _apply(); };
        var stroll = new Ios.Switch { Text = "쉴 때 돌아다니기", Checked = s.Stroll };
        stroll.CheckedChanged += (_, _) => { s.Stroll = stroll.Checked; _apply(); };
        Group(size, stroll);

        var gauges = new Ios.Switch { Text = "남은 사용량 보기", Checked = s.Gauges };
        var clear = new Ios.Slider { Text = "투명도", Max = 90, Step = 10, Unit = "%", Value = s.GaugeClear, Enabled = s.Gauges };
        var scale = new Ios.Slider { Text = "크기", Min = 10, Max = 200, Step = 10, Unit = "%", Value = s.GaugeSize, Enabled = s.Gauges };
        scale.Moved += v => { s.GaugeSize = v; _apply(); };
        gauges.CheckedChanged += (_, _) => { s.Gauges = scale.Enabled = clear.Enabled = gauges.Checked; _apply(); };
        clear.Moved += v => { s.GaugeClear = v; _apply(); };
        Group(gauges, scale, clear);
        _sliders.AddRange([size, clear, scale]);

        var auto = new Ios.Switch { Text = "Windows 시작 시 실행" };
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) auto.Checked = k?.GetValue("PixelWorkers") != null;
        auto.CheckedChanged += (_, _) =>
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (auto.Checked) k.SetValue("PixelWorkers", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("PixelWorkers", false);
        };
        var quit = new Ios.Link { Text = "앱 종료", Colour = Ios.Red, Where = TextFormatFlags.Left };
        quit.Click += (_, _) => Application.Exit();
        Group(auto, quit);

        var version = new Label { Text = "v" + Updater.Current, Bounds = new Rectangle(0, y - 8, Wide, 22), TextAlign = ContentAlignment.MiddleCenter, ForeColor = Ios.Faint, Font = new Font(Font.FontFamily, 9f) };
        var head = Title("설정");
        _main.Controls.AddRange([version, head, Done()]);

        // ---- who plays one tool
        _who = Page(); _who.Visible = false;
        var back = new Ios.Link { Text = "‹ 설정", Bounds = new Rectangle(Edge, 8, 72, 36), Where = TextFormatFlags.Left };
        back.Click += (_, _) => Back();
        _title = Title("");
        var see = new Ios.Group { Left = Edge, Top = Bar + 4, Width = Wide - 2 * Edge, Height = 52 };
        _shown = new Ios.Switch { Text = "보이기", Bounds = new Rectangle(Ios.Group.Side, 2, see.Width - 2 * Ios.Group.Side, 48) };
        _shown.CheckedChanged += (_, _) =>
        {
            if (_shown.Checked == !s.Hidden.Contains(_tool)) return;       // only the page being filled in
            if (_shown.Checked) s.Hidden.Remove(_tool); else s.Hidden.Add(_tool);
            Dress(); _apply();
        };
        see.Controls.Add(_shown);
        var grid = new Ios.Group { Left = Edge, Top = Bar + 72, Width = Wide - 2 * Edge, Height = 6 * 70 + 12 };
        foreach (var (id, name) in Sprites.Characters)
        {
            var i = _crowd.Count;
            var t = new Ios.Tile { Who = id, AccessibleName = name, Beat = i * 7 + i / 5, Bounds = new Rectangle(7 + i % 5 * 63, 8 + i / 5 * 70, 61, 66) };
            t.Click += (_, _) => { s.Hidden.Remove(_tool); s.Roles[_tool] = id; Sprites.SetRoles(s.Roles); _apply(); Back(); };
            _crowd.Add(t); grid.Controls.Add(t);
        }
        _who.Controls.AddRange([back, _title, Done(), see, grid]);

        Controls.AddRange([_main, _who]);
        Dress();
        ResumeLayout(false);
        PerformAutoScale();
        using (var shape = Stage.Rounded(0, 0, Width, Height, LogicalToDeviceUnits(Bubble.Radius))) Region = new Region(shape);

        var moves = Native.AnimationsOn();
        _beat.Tick += (_, _) =>
        {
            if (_cards.Any(c => c.Value.Hook != _hook(c.Key))) Dress();        // connected, or not any more
            if (moves) foreach (var t in _main.Visible ? _cards.Values.AsEnumerable() : _crowd) if (t.On) { t.Beat++; t.Invalidate(); }
        };
        _beat.Start();
    }

    void Place(Point tip, Rectangle area)
    {
        if (_placed == (tip, area)) return;
        _placed = (tip, area);
        int gap = LogicalToDeviceUnits(10), tail = LogicalToDeviceUnits(Bubble.Tail);
        Location = new Point(Math.Clamp(tip.X - Width / 2, area.Left + gap, area.Right - gap - Width), Math.Max(area.Top + gap, tip.Y - tail - Height));
        _frame.Draw(Bounds, tip.X, DeviceDpi / 96f);
    }

    void Choose(Tool tool)
    {
        if (_hook(tool) != Hook.Ready) { _connect(tool); Dress(); return; }
        _tool = tool; _title.Text = tool.ToString();
        _shown.Checked = !_s.Hidden.Contains(tool);
        Dress();
        _who.Visible = true; _main.Visible = false;
        if (!Overlay.Film) _crowd.First(t => t.Chosen).Focus();
    }

    void Back()
    {
        Dress();
        _main.Visible = true; _who.Visible = false;
        if (!Overlay.Film) _cards[_tool].Focus();
    }

    void Dress()
    {
        foreach (var (tool, c) in _cards) { c.Who = Sprites.RoleOf(tool); c.On = !_s.Hidden.Contains(tool); c.Hook = _hook(tool); c.Invalidate(); }
        if (_tool is Tool.Gear or Tool.Mouse) return;
        foreach (var t in _crowd) { t.Chosen = t.Who == Sprites.RoleOf(_tool); t.On = !_s.Hidden.Contains(_tool); t.Invalidate(); }
    }

    protected override bool ShowWithoutActivation => Overlay.Film;
    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!Overlay.Film && IsHandleCreated) BeginInvoke(Close);           // a click anywhere else puts it away
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { if (_who.Visible) Back(); else Close(); }
        base.OnKeyDown(e);
    }
    protected override void Dispose(bool all)
    {
        if (all && !_gone)
        {
            _gone = true;
            _beat.Dispose();
            Owner = null;                       // the frame would otherwise dispose this window once more
            _frame.Dispose();
        }
        base.Dispose(all);
    }
    bool _gone;

    /// <summary>For tests: draws both pages, light and dark, and makes the clicks a person makes. Saves no settings.</summary>
    public static void Shoot(string file)
    {
        using var sheet = new Bitmap(4 * (Wide + 60), Tall + 180);
        var log = new List<string>();
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.SlateGray);
            for (var i = 0; i < 2; i++)
            {
                Ios.ForceDark = i == 0;
                var s = new Settings { Hidden = [Tool.Antigravity], GaugeClear = 40 };
                var applied = 0;
                var hooks = new Dictionary<Tool, Hook> { [Tool.Codex] = Hook.Ready, [Tool.Claude] = Hook.Ready, [Tool.Antigravity] = Hook.Ready };
                using var f = new SettingsForm(s, () => applied++, t => hooks[t], t => { hooks[t] = Hook.Busy; log.Add($"connect {t}"); }) ;
                f._beat.Stop();
                void Take(int at)
                {
                    Application.DoEvents();
                    f.Place(new Point(-6000 + (at % 2 == 0 ? 60 : 500), 700), new Rectangle(-6000, 0, 1920, 1032));
                    using var b = new Bitmap(f.Width, f.Height);
                    f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                    g.ResetTransform(); g.TranslateTransform(at * (Wide + 60) + 30 - f.Left, 30 - f.Top);
                    f._frame.Shoot(g);
                    using var skin = new TextureBrush(b); skin.TranslateTransform(f.Left, f.Top);
                    using var shape = Stage.Rounded(f.Left, f.Top, f.Width, f.Height, Bubble.Radius);
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.FillPath(skin, shape);
                }
                if (i == 1) (hooks[Tool.Claude], hooks[Tool.Antigravity]) = (Hook.Open, Hook.Open);
                f.Show(); f.Dress();
                if (i == 1) { f._cards[Tool.Antigravity].PerformClick(); log.Add($"asked, still on main {f._main.Visible}, card {f._cards[Tool.Antigravity].Hook}"); }
                Take(i * 2);
                (hooks[Tool.Claude], hooks[Tool.Antigravity]) = (Hook.Ready, Hook.Ready);
                f.Dress();
                f._cards[Tool.Claude].PerformClick(); Take(i * 2 + 1);
                f._crowd[6].PerformClick(); Application.DoEvents();
                f._cards[Tool.Antigravity].PerformClick(); f._crowd[9].PerformClick();
                f._cards[Tool.Codex].PerformClick(); f._shown.Checked = false; f.Back();
                f._sliders[0].Reach(f._sliders[0].Width); f._sliders[1].Reach(0); f._sliders[2].Reach(0);
                var again = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(s))!;
                log.Add($"roles {string.Join(", ", again.Roles)}; hidden {string.Join(", ", again.Hidden)}; zoom {again.Zoom}; clear {again.GaugeClear}; gauge {again.GaugeSize}; back on main {f._main.Visible}; applied {applied}");
                Sprites.SetRoles([]);
            }
        }
        Ios.ForceDark = null;

        // Opening, following and closing, on the real screen but fully see-through. The stage then takes it to its own gear.
        var area = Screen.PrimaryScreen!.WorkingArea;
        Open(new Settings(), () => { }, new Point(900, 984), area);
        var right = _open!.Location == new Point(900 - _open.Width / 2, 984 - Bubble.Tail - _open.Height);
        Application.DoEvents();
        var (one, owned) = (_open!.Location, _open.Owner == _open._frame && _open._frame.Visible);
        Follow(new Point(1300, 900), area);
        var two = _open.Location;
        Shut(); Application.DoEvents();
        for (var i = 0; i < 20; i++) { Open(new Settings(), () => { }, new Point(900, 984), area); Application.DoEvents(); Shut(); Application.DoEvents(); }
        log.Add($"opened in place {right}, taken to the gear {one}, with frame {owned}, followed to {two}, closed {!IsOpen}");
        sheet.Save(file);
        File.WriteAllLines(file + ".txt", log);
    }
}
