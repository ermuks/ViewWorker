using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace PixelWorkers;

/// <summary>One character: where it stands and what it is doing there.</summary>
class Actor(Project p)
{
    public Project P = p;
    public double X, Target;        // centre, in device pixels
    public bool Placed, Left;
    public DateTime Until;          // when a stroller picks its next move
    public DateTime CheerUntil;
    public bool Hover;
    public bool Held;               // in the hand or in the air

    public bool Walking => Math.Abs(X - Target) > 0.5;
    public bool Busy => P.Activity is Activity.Working or Activity.Waiting;
    public bool Gear => P.Tool == Tool.Gear;
    public string Answered = "";    // the question already looked at
    public bool Mouse => P.Tool == Tool.Mouse;
    public bool Helper => Gear || Mouse;       // stands for no project
    public bool Asleep => !Helper && P.Activity == Activity.Idle && (!P.AppRunning || DateTimeOffset.Now - P.LastActive > TimeSpan.FromMinutes(30));
    public bool Cheering => DateTime.Now < CheerUntil;

    public Pose Pose => Held ? Pose.Held : Walking ? Pose.Walk
        : P.Activity == Activity.Working ? Pose.Work
        : P.Activity == Activity.Waiting ? Pose.Ask
        : Cheering ? Pose.Cheer : Asleep ? Pose.Sleep : Pose.Sit;
}

/// <summary>A see-through window on top of everything that never takes the focus and lets the mouse through.</summary>
public class Overlay : Form
{
    protected const int Through = 0x20;
    public static bool Film;            // draw as always but show nothing on the screen, for tests

    protected Overlay()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
    }
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x08000000 | Through;    // layered, topmost, no taskbar button, no focus
            return p;
        }
    }
}

/// <summary>The plan gauges. A window of their own that never takes the mouse, whatever the characters beside it do.</summary>
sealed class GaugeBar : Overlay
{
    Surface? _surface;
    byte _alpha;

    public void Draw(Rectangle at, byte alpha, Action<Graphics> paint)
    {
        if (_surface == null || Size != at.Size) { _surface?.Dispose(); _surface = new Surface(at.Width, at.Height); }
        Bounds = at; _alpha = alpha;
        _surface.Graphics.ResetTransform();
        _surface.Graphics.Clear(Color.Transparent);
        paint(_surface.Graphics);
        if (!Visible) Show();
        _surface.Show(Handle, at.Location, alpha);
    }

    public void Shoot(Graphics g)
    {
        if (_surface == null || !Visible) return;
        using var look = new ImageAttributes();
        look.SetColorMatrix(new ColorMatrix { Matrix33 = _alpha / 255f });
        g.DrawImage(_surface.Picture, new Rectangle(Location, Size), 0, 0, Width, Height, GraphicsUnit.Pixel, look);
    }
}

/// <summary>
/// One character off the ground, in a window of its own, so the strip can stay low and cheap.
/// It hangs from the pointer, keeps the speed it was thrown with, and comes down under a parachute.
/// </summary>
sealed class Flight : Overlay
{
    const int Up = Sprites.ChuteH - 14;             // rows added above the character for the parachute
    readonly Surface _surface;
    readonly int _s;
    readonly double _dpi;
    readonly Rectangle _world;                      // side walls, and the floor as its bottom
    readonly Queue<(long T, double X, double Y)> _trail = [];
    double _vx, _vy, _y, _openFor;
    long _last;
    bool _hand = true, _chute;

    public readonly Actor Actor;
    public double X { get; private set; }           // the feet, in screen pixels
    public bool Landed { get; private set; }

    public Flight(Actor a, int scale, double dpi, Rectangle world)
    {
        Actor = a; _s = scale; _dpi = dpi; _world = world;
        Size = new Size(Sprites.W * scale, (Sprites.H + Up) * scale);
        Cursor = Cursors.Hand;
        _surface = new Surface(Width, Height);
    }

    public void HandTo(Point p)
    {
        X = p.X; _y = p.Y + (Actor.Gear ? 11 : 17) * _s;         // held by the top of the head, a gear by its hub
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        _trail.Enqueue((now, X, _y));
        while (Age(_trail.Peek().T, now) > .12) _trail.Dequeue();
        if (!Visible) { Paint(); Show(); }
        Paint();
    }

    public void LetGo()
    {
        if (!_hand) return;
        _hand = false;
        _last = System.Diagnostics.Stopwatch.GetTimestamp();
        while (_trail.Count > 0 && Age(_trail.Peek().T, _last) > .12) _trail.Dequeue();
        if (_trail.Count > 1)
        {
            // Measured up to the release, so a hand that stopped first just drops it.
            var (t, x, y) = _trail.Peek();
            var dt = Math.Max(.02, Age(t, _last));
            _vx = Math.Clamp((X - x) / dt, -3000 * _dpi, 3000 * _dpi);
            _vy = Math.Clamp((_y - y) / dt, -2000 * _dpi, 1500 * _dpi);
        }
        _trail.Clear();
        Native.SetExStyle(Handle, Through, false);                 // it can be caught in the air
    }

    public void Fly()
    {
        if (_hand || Landed) return;
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = Math.Min(.05, Age(_last, now));
        _last = now;

        double floor = _world.Bottom, half = 13 * _s;
        if (!_chute && _vy > 0 && floor - _y > 45 * _s) { _chute = true; _openFor = 0; }
        if (_chute)
        {
            _openFor += dt;
            var pull = 1 - Math.Exp(-5 * dt);
            _vy += (230 * _dpi - _vy) * pull;                      // drag wins over gravity: a steady, slow fall
            _vx += (Math.Sin(_openFor * 2.4) * 60 * _dpi - _vx) * (1 - Math.Exp(-1.6 * dt));
        }
        else _vy += 2600 * _dpi * dt;

        X += _vx * dt; _y += _vy * dt;
        if (X < _world.Left + half) { X = _world.Left + half; _vx = Math.Abs(_vx) * .5; }
        if (X > _world.Right - half) { X = _world.Right - half; _vx = -Math.Abs(_vx) * .5; }
        if (_y >= floor)
        {
            _y = floor;
            if (!_chute && _vy > 500 * _dpi) { _vy *= -.3; _vx *= .6; }     // a small bounce
            else { Landed = true; return; }
        }
        Paint();
    }

    public void Shoot(Graphics g) => g.DrawImage(_surface.Picture, (int)X - Sprites.CenterX * _s, (int)_y - Height);

    new void Paint()
    {
        var g = _surface.Graphics;
        g.Clear(Color.Transparent);
        void Put(Bitmap b, int row) => g.DrawImage(b, new Rectangle(0, row * _s, b.Width * _s, b.Height * _s), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
        if (_chute && !_hand) Put(Sprites.Chute(Actor.P.Tool, _openFor > .12), 0);
        var frame = Actor.Gear ? (int)Math.Floor(X / _s / 2) & 3 : (int)(Environment.TickCount64 / (_chute ? 320 : 160) % 2);
        Put(Sprites.Get(Actor.P.Tool, Pose.Held, frame, false, _hand), Up);
        _surface.Show(Handle, new Point((int)X - Sprites.CenterX * _s, (int)_y - Height));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || Landed) return;
        _hand = true; _chute = false; _trail.Clear();
        HandTo(MousePosition);
    }
    protected override void OnMouseMove(MouseEventArgs e) { if (_hand && Capture) HandTo(MousePosition); }
    protected override void OnMouseUp(MouseEventArgs e) => LetGo();
    protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) LetGo(); }
    protected override void Dispose(bool disposing) { if (disposing) _surface.Dispose(); base.Dispose(disposing); }

    static double Age(long from, long to) => System.Diagnostics.Stopwatch.GetElapsedTime(from, to).TotalSeconds;
}

/// <summary>
/// The strip standing on the taskbar. Only a character under the pointer takes the mouse; the rest of the
/// strip lets clicks through, since it covers status bars and chat boxes. It paints its own layered window,
/// because composing a see-through WPF window cost about 30 ms of CPU for every frame.
/// </summary>
public class Stage : Overlay
{
    readonly List<Actor> _actors = [];
    readonly Random _rng = new();
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 100 };
    readonly System.Windows.Forms.Timer _pointer = new() { Interval = 30 };      // quick, so that a click never beats the hover
    readonly System.Windows.Forms.Timer _fall = new() { Interval = 15 };
    readonly GaugeBar _bar = new();
    string _barDrawn = "";
    readonly List<Flight> _air = [];
    readonly Settings _settings;
    List<Project> _projects = [];
    List<Gauge> _gauges = [];
    int _gaugeOver = -1;
    Actor? _over, _press;
    Flight? _hand;
    Point _pressAt;
    bool _solid;
    readonly bool _motion = Native.AnimationsOn();      // the Windows "animation effects" switch
    Screen _screen = Screen.PrimaryScreen!;
    Surface? _surface;
    Font _font = null!, _small = null!;
    double _dpi = 1;
    long _tick;
    string _drawn = "";

    public int? FakeCursorX { get; set; }      // developer switch, to test hovering without moving the real mouse
    public bool UserHidden { get; set; }
    int S => Math.Max(1, (int)Math.Round(_settings.Zoom * _dpi));      // whole device pixels keep the art crisp

    public Stage(Settings settings)
    {
        _settings = settings;
        Sprites.SetRoles(settings.Roles);
        _actors.Add(new Actor(new Project(Tool.Gear, "gear", "설정", Activity.Idle, DateTimeOffset.Now, true, "")));
        Text = "Pixel Workers";
        Cursor = Cursors.Hand;
        _timer.Tick += (_, _) => Tick();
        _pointer.Tick += (_, _) => { if (Visible && FindOver()) Redraw(); };
        _fall.Tick += (_, _) => Fly();
        Load += (_, _) => { Relayout(); _timer.Start(); _pointer.Start(); };
    }

    // ---- the update, brought by a mouse
    Updater? _updater;
    Release? _release;
    bool _updating;

    public void Offer(Updater updater, Release release)
    {
        if (_updating) return;
        (_updater, _release) = (updater, release);
        Say($"v{release.Version} Update");
    }

    void Say(string text)
    {
        var p = new Project(Tool.Mouse, "mouse", text, Activity.Idle, DateTimeOffset.Now, true, "");
        if (_actors.Find(a => a.Mouse) is { } m) m.P = p;
        else
        {
            m = new Actor(p) { Placed = true };
            m.X = m.Target = FreeSpot(m, Home(m) ?? _screen.Bounds.Width / 2.0);
            _actors.Add(m);
        }
    }

    public async void Install()
    {
        if (_updating || _updater == null || _release is not { } r) return;
        _updating = true;
        Say($"v{r.Version} 받는 중");
        try
        {
            await _updater.Install(r, n => BeginInvoke(() => Say($"v{r.Version} 받는 중 {n}%")));
            Application.Exit();
        }
        catch (Exception e) when (e is IOException or HttpRequestException or TaskCanceledException or UnauthorizedAccessException
            or InvalidDataException or System.ComponentModel.Win32Exception)
        {
            _updating = false;
            Say($"v{r.Version} Update  ·  실패, 다시 더블클릭");
        }
    }

    public void OpenSettings()
    {
        var gear = _actors.Find(a => a.Gear)!;
        gear.Target = gear.X;                       // stands still while it speaks
        SettingsForm.Open(_settings, () => { Relayout(); Update(_projects); }, Mouth(gear), _screen.WorkingArea, Hooks, Connect);
        Opened();
    }
    /// <summary>Whether each tool is connected, how to connect it, and a chance to look again when the settings open.</summary>
    public Func<Tool, Hook> Hooks = _ => Hook.Ready;
    public Action<Tool> Connect = _ => { };
    public Action Opened = () => { };

    /// <summary>Where the tail of the bubble ends: just above the gear.</summary>
    Point Mouth(Actor gear) => new(_screen.Bounds.Left + (int)gear.X, _screen.WorkingArea.Bottom - 24 * S);

    void Relayout()
    {
        if (!IsHandleCreated) return;
        _screen = Screen.PrimaryScreen!;
        _dpi = DeviceDpi / 96.0;
        _font?.Dispose(); _small?.Dispose();
        _small = new Font("Malgun Gothic", (float)(10.5 * U), FontStyle.Bold, GraphicsUnit.Pixel);
        _font = new Font("Malgun Gothic", (float)(12 * _dpi), FontStyle.Bold, GraphicsUnit.Pixel);
        var height = Math.Max(Sprites.H * S + (int)(24 * _dpi), (int)(GaugeTall + 22 * _dpi));     // the gauges and their note
        Bounds = new Rectangle(_screen.Bounds.Left, _screen.WorkingArea.Bottom - height, _screen.Bounds.Width, height);
        _surface?.Dispose();
        _surface = new Surface(Width, Height);
        foreach (var a in _actors) if (a.Placed && !(a.Gear && SettingsForm.IsOpen)) a.X = a.Target = FreeSpot(a, Near(a, a.Target));
        _drawn = "";
    }

    public void Update(List<Project> projects)
    {
        _projects = projects;
        var shown = projects.Where(p => !_settings.Hidden.Contains(p.Tool)).Concat(_actors.Where(a => a.Helper).Select(a => a.P)).ToList();
        _actors.RemoveAll(a => !a.Held && shown.All(p => p.Key != a.P.Key));
        foreach (var project in shown)
        {
            var p = project;
            var a = _actors.Find(x => x.P.Key == p.Key);
            if (a != null && p.Question != "" && p.Question == a.Answered) p = p with { Activity = Activity.Idle };
            if (a == null) _actors.Add(a = new Actor(p));
            var (wasBusy, wasAsleep) = (a.Busy, a.Asleep);
            if (a.P.Activity == Activity.Working && p.Activity == Activity.Idle) a.CheerUntil = DateTime.Now.AddSeconds(6);
            a.P = p;
            if (!a.Placed)
            {
                // The same project starts at the same place each time, so its place can be learnt.
                uint h = 2166136261; foreach (var ch in p.Key) h = (h ^ ch) * 16777619;
                a.X = a.Target = FreeSpot(a, Home(a) ?? h % 1000 / 1000.0 * _screen.Bounds.Width);
                a.Placed = true;
                MakeWay(a);
            }
            else if (a.Busy != wasBusy || a.Asleep != wasAsleep) a.Target = FreeSpot(a, Near(a, a.X));
        }
    }

    /// <summary>Where the user put it down, if they ever did. It stays around there from then on.</summary>
    double? Home(Actor a) => _settings.Homes.TryGetValue(a.P.Key, out var part) ? part * _screen.Bounds.Width : null;
    /// <summary>How far it may stray from there: half of its own body.</summary>
    double Reach => 12 * S;
    double Near(Actor a, double x) => Home(a) is { } h ? a.Busy ? h : Math.Clamp(x, h - Reach, h + Reach) : x;

    double Desk => Math.Max(Sprites.W * S, 150 * _dpi);
    double Room(Actor a) => a.Busy ? Desk : 34 * S;
    /// <summary>What is kept free around a place the user chose: enough to stroll there and to work there.</summary>
    double Yard(Actor a) => Math.Max(a.Helper ? 0 : Desk, 34 * S + 2 * Reach);

    /// <summary>The place nearest to <paramref name="want"/> where nobody else stands or is heading.
    /// Whoever was put down by the user comes first: the others keep out of its yard, and it does not mind them.</summary>
    double FreeSpot(Actor me, double want)
    {
        double w = Room(me), max = _screen.Bounds.Width - GaugeRoom - w / 2;
        want = Math.Clamp(want, w / 2, max);
        var put = Home(me) != null;
        foreach (var yards in put ? new[] { false } : [true, false])        // on a full screen the yards are given up first
            for (var d = 0.0; d < _screen.Bounds.Width; d += 4 * S)
                foreach (var x in new[] { want - d, want + d })
                    if (x >= w / 2 && x <= max && _actors.All(o => o == me || !o.Placed || put && Home(o) == null
                        || Math.Abs(o.Target - x) >= (Room(o) + w) / 2 && !(yards && InYard(o, x, w))))
                        return x;
        return want;
    }

    bool InYard(Actor owner, double x, double w) => Home(owner) is { } h && Math.Abs(h - x) < (Yard(owner) + w) / 2;

    /// <summary>Sends away those who stand where the user has put <paramref name="owner"/>.</summary>
    void MakeWay(Actor owner)
    {
        foreach (var o in _actors)
            if (o != owner && o.Placed && !o.Held && Home(o) == null && InYard(owner, o.Target, Room(o))) o.Target = FreeSpot(o, o.Target);
    }

    // ---- the plan gauges, at the right end above the clock
    /// <summary>One unit of a gauge in pixels. All of them together never take more than half of the screen.</summary>
    double U => Math.Min(_dpi * _settings.GaugeSize / 100, _screen.Bounds.Width / 2.0 / Math.Max(1, Gauges.Count * 64));
    /// <summary>Too small to read a label: only the ring is left, and the mouse still brings up the note.</summary>
    bool Slim => _settings.GaugeSize < 70;
    double Cell => (Slim ? 44 : 64) * U;
    double GaugeTall => (Slim ? 42 : 58) * U;
    List<Gauge> Gauges => _settings.Gauges ? _gauges : [];
    double GaugeRoom => Gauges.Count == 0 ? 0 : Gauges.Count * Cell + 8 * _dpi;
    static readonly Dictionary<Tool, Image> Icons = [];

    public void Update(List<Gauge> gauges)
    {
        var was = (GaugeRoom, U);
        _gauges = gauges;
        if ((GaugeRoom, U) != was) Relayout();
    }

    internal static Image Logo(Tool t) => Icons.TryGetValue(t, out var i) ? i
        : Icons[t] = Image.FromStream(typeof(Stage).Assembly.GetManifestResourceStream(t + ".png")!);

    void ShowGauges()
    {
        if (!Visible || Gauges.Count == 0) { if (_bar.Visible) _bar.Hide(); _barDrawn = ""; return; }
        int w = (int)Math.Ceiling(GaugeRoom), h = (int)Math.Ceiling(GaugeTall + 2 * _dpi);
        var at = new Rectangle(Right - w, Bottom - h, w, h);
        var alpha = (byte)Math.Round(255 * (100 - _settings.GaugeClear) / 100.0);
        var key = $"{at},{alpha},{string.Join(';', Gauges)},{string.Join(';', Gauges.Select(q => q.Old))}";
        if (key == _barDrawn) return;
        _barDrawn = key;
        _bar.Draw(at, alpha, g => { g.TranslateTransform(w - Width, h - Height); DrawGauges(g); });
    }

    void DrawGauges(Graphics g)
    {
        var u = (float)U;
        for (var i = 0; i < Gauges.Count; i++)
        {
            var q = Gauges[i];
            var mid = (float)(Width - GaugeRoom + (i + .5) * Cell);
            float r = 17 * u, y = Height - (Slim ? 21 : 38) * u;
            var dim = q.Old || q.Left == null ? 110 : 255;
            using var disc = new SolidBrush(Color.FromArgb(235, 30, 30, 40));
            using var plate = Rounded(mid - 30.5f * u, Height - 19 * u, 61 * u, 17 * u, 4 * u);
            g.FillEllipse(disc, mid - r - 2 * u, y - r - 2 * u, 2 * r + 4 * u, 2 * r + 4 * u);
            using (var track = new Pen(Color.FromArgb(255, 70, 72, 88), 4 * u)) g.DrawEllipse(track, mid - r + 2 * u, y - r + 2 * u, 2 * r - 4 * u, 2 * r - 4 * u);
            if (q.Left is > 0 and var left)
            {
                var c = left > 50 ? Color.FromArgb(dim, 92, 214, 132) : left > 20 ? Color.FromArgb(dim, 255, 200, 61) : Color.FromArgb(dim, 255, 93, 93);
                using var arc = new Pen(c, 4 * u);
                g.DrawArc(arc, mid - r + 2 * u, y - r + 2 * u, 2 * r - 4 * u, 2 * r - 4 * u, -90, (float)(left * 3.6));
            }
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(Logo(q.Tool), mid - 9 * u, y - 9 * u, 18 * u, 18 * u);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            if (Slim) continue;
            g.FillPath(disc, plate);
            using var ink = new SolidBrush(Color.FromArgb(Math.Max(dim, 170), 255, 255, 255));
            g.DrawString($"{q.Name} {(q.Left is { } l ? $"{l:F0}%" : "?")}", _small, ink, new RectangleF(mid - 34 * u, Height - 19 * u, 68 * u, 17 * u), Centred);
        }
    }

    /// <summary>The details stay solid: they are only there while someone is reading them.</summary>
    void GaugeNote(Graphics g)
    {
        if (_gaugeOver >= 0 && _gaugeOver < Gauges.Count)
        {
            var q = Gauges[_gaugeOver];
            var need = q.Old && Hooks(q.Tool) != Hook.Ready;
            var text = $"{q.Tool} {q.Name}  ·  " + (q.Left is { } l ? q.Note ?? $"{l:F0}% 남음" : !need ? "앱을 열면 갱신돼요" : "")
                + (q.Resets is { } t && q.Left != null ? $"  ·  {t.ToLocalTime():M/d HH:mm} 초기화" : "") + (q.Old ? $"  ·  {q.At.ToLocalTime():M/d HH:mm} 기준" : "") + (need ? "  ·  설정에서 연결하기" : "");
            text = text.Replace("  ·    ·  ", "  ·  ");
            Pillow(g, text, Width - GaugeRoom + (_gaugeOver + .5) * Cell, Height - GaugeTall - 20 * _dpi, 420);
        }
    }

    internal static GraphicsPath Rounded(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        p.AddArc(x, y, 2 * r, 2 * r, 180, 90); p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
        p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90); p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
        p.CloseFigure();
        return p;
    }

    void Tick()
    {
        _tick++;
        if (_tick % 10 == 1)
        {
            var hide = _hand == null && _air.Count == 0 && (UserHidden || Native.FullscreenOn(_screen.Bounds));
            if (hide == Visible) { if (hide) Hide(); else { Show(); Relayout(); } }
            var now = Screen.PrimaryScreen!;
            if (now.Bounds != _screen.Bounds || now.WorkingArea != _screen.WorkingArea || DeviceDpi / 96.0 != _dpi) Relayout();
        }
        if (!Visible) { ShowGauges(); return; }

        ShowGauges();
        FindOver();
        foreach (var a in _actors) if (!a.Held) Step(a);
        if (SettingsForm.IsOpen && _actors.Find(a => a.Gear) is { Held: false, Walking: false } gear) SettingsForm.Follow(Mouth(gear), _screen.WorkingArea);
        Redraw();
    }

    /// <summary>Finds the character under the pointer; true when it is another one than before.</summary>
    bool FindOver()
    {
        if (_press != null || _hand != null) return false;
        Native.GetCursorPos(out var m);
        var floor = _screen.WorkingArea.Bottom;
        if (FakeCursorX is { } fx) { m.X = fx; m.Y = floor - 10; }
        var cell = (int)Math.Floor((m.X - _screen.Bounds.Left - (Width - GaugeRoom)) / Cell);
        var gauge = m.Y < floor && m.Y > floor - Math.Max(GaugeTall, 24 * _dpi) && cell >= 0 && cell < Gauges.Count ? cell : -1;
        var moved = gauge != _gaugeOver;
        _gaugeOver = gauge;
        // Only the nearest character answers to the mouse, also where two of them cross.
        var over = m.Y >= floor ? null : _actors
            .Where(a => !a.Held && m.Y > floor - (a.Pose == Pose.Work ? 25 : a.Mouse ? 31 : 21) * S && Math.Abs(m.X - _screen.Bounds.Left - a.X) < (a.Pose == Pose.Work ? Sprites.W / 2 : 13) * S)
            .MinBy(a => Math.Abs(m.X - _screen.Bounds.Left - a.X));
        foreach (var a in _actors) a.Hover = a == over;
        if (_solid != (over != null)) Native.SetExStyle(Handle, Through, !(_solid = over != null));
        if (over == _over) return moved;
        _over = over;
        return true;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || _hand != null) return;
        _press = _over; _pressAt = PointToScreen(e.Location);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var at = PointToScreen(e.Location);
        if (_hand == null && _press is { } a)
        {
            var slack = SystemInformation.DragSize;
            if (Math.Abs(at.X - _pressAt.X) <= slack.Width && Math.Abs(at.Y - _pressAt.Y) <= slack.Height) return;
            _hand = Lift(a.P.Key)!;
            a.Hover = false; _over = null;
            _hand.HandTo(at);
            Redraw();
        }
        else _hand?.HandTo(at);
    }

    protected override void OnMouseUp(MouseEventArgs e) => LetGo();
    protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) LetGo(); }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || _over is not { } a) return;
        if (a.Gear) { if (SettingsForm.IsOpen) SettingsForm.Shut(); else OpenSettings(); return; }
        if (a.Mouse) { Install(); return; }
        a.Answered = a.P.Question;                  // it has been heard, so it can stop calling
        Opener.Open(a.P);
        Update(_projects);
    }

    /// <summary>For tests: what the strip and everything in the air look like now, without the user's screen.</summary>
    public void Shoot(Graphics g)
    {
        if (_surface != null) g.DrawImage(_surface.Picture, Left, Top);
        _bar.Shoot(g);
        foreach (var f in _air) f.Shoot(g);
    }

    /// <summary>For tests: throws the character as a hand would.</summary>
    internal Flight? Lift(string key)
    {
        if (_actors.Find(a => a.P.Key.Contains(key)) is not { } a) return null;
        var b = _screen.Bounds;
        var f = new Flight(a, S, _dpi, Rectangle.FromLTRB(b.Left, b.Top, b.Right, _screen.WorkingArea.Bottom));
        _air.Add(f); a.Held = true; _fall.Start();
        return f;
    }

    /// <summary>For tests: many moves without the waiting, with work starting and ending in between. Tells how far each one got from its first place.</summary>
    internal string Rove(int moves, bool all)
    {
        if (all) foreach (var a in _actors) _settings.Homes[a.P.Key] = a.X / _screen.Bounds.Width;
        var from = _actors.ToDictionary(a => a, a => (Start: Home(a) ?? a.X, Far: 0.0));
        for (var i = 0; i < moves; i++)
        {
            if (i % 500 == 0)
                Update(_projects.Select(p => p with { Activity = i / 500 % 2 == 1 && p.Key.Contains("p1") ? Activity.Working : Activity.Idle, AppRunning = true, LastActive = DateTimeOffset.Now }).ToList());
            foreach (var a in _actors)
            {
                a.Until = a.CheerUntil = default;
                Step(a);
                if (from.TryGetValue(a, out var f)) from[a] = f with { Far = Math.Max(f.Far, Math.Abs(a.X - f.Start)) };
            }
        }
        var then = _projects;                        // gone and back, as after a restart, with the places read from the file's text
        _settings.Homes = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(_settings))!.Homes;
        Update(new List<Project>()); Update(then);
        var back = string.Join('\n', _actors.Where(a => Home(a) != null).Select(a => $"\nback {a.P.Key} at {a.X:F0}"));
        return string.Join('\n', from.Select(f => $"{f.Key.P.Key} put={Home(f.Key) != null} from={f.Value.Start:F0} farthest={f.Value.Far:F0} end={f.Key.X:F0}")) + $"\nreach={Reach}{back}";
    }

    void LetGo()
    {
        _press = null;
        _hand?.LetGo();
        _hand = null;
    }

    void Fly()
    {
        foreach (var f in _air) if (_motion) f.Fly();
        foreach (var f in _air.Where(f => f != _hand && (f.Landed || !_motion && !f.Capture)).ToList())
        {
            var a = f.Actor;
            _air.Remove(f);
            a.Held = false;
            a.X = Math.Clamp(f.X - _screen.Bounds.Left, 0, _screen.Bounds.Width);
            _settings.Homes[a.P.Key] = a.X / _screen.Bounds.Width;
            if (!Film) try { _settings.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }     // still holds until the end
            a.Target = FreeSpot(a, a.X);            // only steps aside for another one that was put there
            MakeWay(a);
            a.Until = DateTime.Now.AddSeconds(_rng.Next(10, 30));
            FindOver(); Redraw();
            f.Dispose();
        }
        if (_air.Count == 0) _fall.Stop();
    }

    void Redraw()
    {
        var key = string.Join(';', _actors.Select(a => $"{a.P.Key},{a.P.Name},{a.P.Activity},{(int)a.X},{a.Pose},{Frame(a)},{a.Left},{a.Hover},{a.Held}")) + SettingsForm.IsOpen + _gaugeOver + string.Join(';', Gauges) + string.Join(';', Gauges.Select(q => q.Old));
        if (key == _drawn) return;     // nothing moved, nothing to paint
        _drawn = key;
        Paint();
    }

    void Step(Actor a)
    {
        if (a.Gear && SettingsForm.IsOpen && !a.Walking) { a.Until = DateTime.Now.AddSeconds(5); return; }
        if (a.Hover && !a.Asleep) { if (!a.Walking) a.Until = DateTime.Now.AddSeconds(3); return; }     // stands still to be read
        if (a.Walking)
        {
            if (!_motion) { a.X = a.Target; return; }
            a.Left = a.Target < a.X;
            var speed = (a.Busy ? 2 : 1) * S;
            a.X = Math.Abs(a.Target - a.X) <= speed ? a.Target : a.X + (a.Left ? -speed : speed);
            if (!a.Walking) a.Until = DateTime.Now.AddSeconds(_rng.Next(10, 30));
        }
        else if (_motion && (_settings.Stroll || a.Helper) && !a.Busy && !a.Asleep && !a.Cheering && a.P.Activity == Activity.Idle && DateTime.Now > a.Until)
        {
            if (Home(a) is { } home)
            {
                // With no room close by it stays where it is, unless that brings it nearer.
                var spot = FreeSpot(a, home + (_rng.NextDouble() * 2 - 1) * Reach);
                if (Math.Abs(spot - home) <= Math.Max(Reach, Math.Abs(a.X - home))) a.Target = spot;
                a.Until = DateTime.Now.AddSeconds(_rng.Next(30, 90));
                return;
            }
            a.Target = FreeSpot(a, a.X + (a.Helper ? _rng.Next(80, 320) * (_rng.Next(2) * 2 - 1) : _rng.Next(-120, 121)) * S);
            a.Until = DateTime.Now.AddSeconds(_rng.Next(10, 30));
        }
    }

    int Frame(Actor a) => a.Gear ? (int)Math.Floor(a.X / S / 2) & 3 : !_motion || a.Hover && a.Walking ? 0 : (int)(a.Pose switch
    { Pose.Walk => _tick / 2, Pose.Work => _tick / 4, Pose.Sleep => _tick / 12, Pose.Ask => _tick / 4, Pose.Cheer => _tick / 4, _ => 0 } % Sprites.Frames(a.Pose));

    new void Paint()
    {
        if (_surface == null) return;
        var g = _surface.Graphics;
        g.Clear(Color.Transparent);
        int w = Sprites.W * S, h = Sprites.H * S, top = Height - h;
        GaugeNote(g);
        foreach (var a in _actors.Where(a => !a.Held).OrderBy(a => a.Hover).ThenBy(a => a.Walking))
        {
            // Work is drawn wider than the character, so it is centred on the whole desk.
            var x = (int)Math.Round(a.X - (a.Pose == Pose.Work ? Sprites.W / 2 : a.Left ? Sprites.W - Sprites.CenterX : Sprites.CenterX) * S);
            g.DrawImage(Sprites.Get(a.P.Tool, a.Pose, Frame(a), a.Left, a.Hover), new Rectangle(x, top, w, h), 0, 0, Sprites.W, Sprites.H, GraphicsUnit.Pixel);
        }
        foreach (var a in _actors.Where(a => !a.Held).OrderBy(a => a.Hover))
            if (a.Gear && SettingsForm.IsOpen) continue;
            else if (a.Hover) Label(g, a, a.Helper ? a.P.Name : $"{a.P.Name}  ·  {Says(a)}", 420);
            else if (a.Mouse && _updating) Label(g, a, a.P.Name, 240);
            else if (a.Busy && !a.Walking) Label(g, a, ShortName(a.P.Name), 140);
        _surface.Show(Handle, Location);
    }

    /// <summary>"[Group] Name" becomes "Name": the shared prefix would push out the part that differs.</summary>
    static string ShortName(string n) =>
        n.StartsWith('[') && n.IndexOf(']') is > 0 and var i && n[(i + 1)..].Trim() is { Length: > 0 } rest ? rest : n;

    static string Says(Actor a) => a.P.Activity switch
    {
        Activity.Working => "작업 중", Activity.Waiting => "질문이 있어요", Activity.Unknown => "상태를 읽지 못함",
        _ => !a.P.AppRunning ? "앱 꺼짐" : "쉬는 중"
    };

    static readonly Brush Pill = new SolidBrush(Color.FromArgb(225, 26, 26, 36));
    static readonly StringFormat OneLine = new(StringFormat.GenericTypographic)
    { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.LineLimit, LineAlignment = StringAlignment.Center };

    static readonly StringFormat Centred = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };

    void Label(Graphics g, Actor a, string text, double max)
    {
        var above = a.Mouse ? 32 : a.Gear ? 23 : a.Pose switch { Pose.Work => 23, Pose.Ask => 23, Pose.Cheer => 30, Pose.Sleep => 24, Pose.Sit => 19, _ => 22 };
        Pillow(g, text, a.X, Height - above * S - 21 * _dpi, max);
    }

    /// <summary>One line of text on a dark pill.</summary>
    void Pillow(Graphics g, string text, double mid, double top, double max)
    {
        float pad = (float)(7 * _dpi), th = (float)(19 * _dpi);
        var size = g.MeasureString(text, _font, new SizeF((float)(max * _dpi) - 2 * pad, th), OneLine);
        var tw = (float)Math.Ceiling(size.Width) + 1 + 2 * pad;
        var x = (float)Math.Round(Math.Clamp(mid - tw / 2, 2, Math.Max(2, Width - tw - 2)));
        var y = (float)Math.Max(0, Math.Round(top));
        using var pill = Rounded(x, y, tw, th, (float)(4 * _dpi));
        g.FillPath(Pill, pill);
        g.DrawString(text, _font, Brushes.White, new RectangleF(x + pad, y, tw - 2 * pad + 1, th), OneLine);
    }
}

/// <summary>A premultiplied bitmap that Windows can show directly as a layered window.</summary>
sealed class Surface : IDisposable
{
    readonly nint _dc, _dib, _old;
    readonly Bitmap _bmp;
    public Bitmap Picture => _bmp;
    readonly Size _size;
    public readonly Graphics Graphics;

    public Surface(int w, int h)
    {
        _size = new Size(w, h);
        _dc = Native.CreateCompatibleDC(0);
        var info = new Native.BitmapInfo { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
        _dib = Native.CreateDIBSection(_dc, ref info, 0, out var bits, 0, 0);
        _old = Native.SelectObject(_dc, _dib);
        _bmp = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
        Graphics = Graphics.FromImage(_bmp);
        Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
        Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
    }

    public void Show(nint window, Point at, byte alpha = 255)
    {
        Graphics.Flush(FlushIntention.Sync);
        if (Overlay.Film) return;
        var from = Point.Empty; var size = _size;
        var blend = new Native.Blend { Alpha = alpha, Format = 1 };
        Native.UpdateLayeredWindow(window, 0, ref at, ref size, _dc, ref from, 0, ref blend, 2);
    }

    public void Dispose()
    {
        Graphics.Dispose(); _bmp.Dispose();
        Native.SelectObject(_dc, _old); Native.DeleteObject(_dib); Native.DeleteDC(_dc);
    }
}

static class Native
{
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(nint h, int i, nint v);
    public static void SetExStyle(nint h, int flag, bool on)
    {
        var old = GetWindowLongPtr(h, -20);
        SetWindowLongPtr(h, -20, on ? old | flag : old & ~(nint)flag);
    }
    public struct Pt { public int X, Y; }
    public struct Rc { public int L, T, R, B; }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Pt p);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(nint h, nint dst, ref Point at, ref Size size, nint src, ref Point from, int key, ref Blend b, int flags);
    [DllImport("gdi32.dll")] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] public static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] public static extern nint CreateDIBSection(nint dc, ref BitmapInfo i, uint usage, out nint bits, nint section, uint offset);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint p, out int value, uint flags);
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct Blend { public byte Op, Flags, Alpha, Format; }
    public struct BitmapInfo { public int Size, Width, Height; public short Planes, BitCount; public int Compression, ImageSize, XPpm, YPpm, Used, Important, Colors; }

    public static bool AnimationsOn() => !SystemParametersInfo(0x1042, 0, out var on, 0) || on != 0;
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Rc r);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, System.Text.StringBuilder s, int n);

    /// <summary>True while a game or video fills the screen; a maximised window does not count.</summary>
    public static bool FullscreenOn(Rectangle b)
    {
        var h = GetForegroundWindow();
        if (h == 0 || !GetWindowRect(h, out var r) || r.L > b.Left || r.T > b.Top || r.R < b.Right || r.B < b.Bottom) return false;
        if (IsZoomed(h) && (GetWindowLongPtr(h, -16) & 0xC00000) != 0) return false;
        var name = new System.Text.StringBuilder(64);
        GetClassName(h, name, 64);
        return name.ToString() is not ("Progman" or "WorkerW" or "XamlExplorerHostIslandWindow" or "Windows.UI.Core.CoreWindow");
    }
}
