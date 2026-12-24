using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace PixelWorkers;

/// <summary>The speech bubble behind the settings: a soft shadow, a round body and a tail to the one who speaks.</summary>
sealed class Bubble : Overlay
{
    public const int Radius = 18, Tail = 12;
    const int Room = 22;
    Surface? _surface;

    public void Draw(Rectangle body, int tipX, float u)
    {
        int room = (int)(Room * u), tail = (int)(Tail * u);
        var at = Rectangle.FromLTRB(body.Left - room, body.Top - room, body.Right + room, body.Bottom + room);
        _surface?.Dispose(); _surface = new Surface(at.Width, at.Height);
        Bounds = at;
        var g = _surface.Graphics;
        g.Clear(Color.Transparent);
        float r = Radius * u, half = 14 * u, x = Math.Clamp(tipX - at.Left, room + r + half, at.Width - room - r - half), y = room + body.Height;
        for (var i = 10; i > 0; i--)
            Ios.Pill(g, Color.FromArgb(7, 0, 0, 0), room - i * u, room - i * u + 4 * u, body.Width + 2 * i * u, body.Height + 2 * i * u, r + i * u);
        using var whole = Stage.Rounded(room, room, body.Width, body.Height, r);
        using var point = new GraphicsPath();
        point.AddBezier(x - half, y - 1, x - half * .45f, y - 1, x - 3 * u, y + tail, x, y + tail);
        point.AddBezier(x, y + tail, x + 3 * u, y + tail, x + half * .45f, y - 1, x + half, y - 1);
        using var edge = new Pen(Ios.Line, 2 * u);
        g.DrawPath(edge, whole); g.DrawPath(edge, point);
        using var fill = new SolidBrush(Ios.Back);
        g.FillPath(fill, point); g.FillPath(fill, whole);
        _surface.Show(Handle, at.Location);
    }

    public void Shoot(Graphics g) { if (_surface != null) g.DrawImage(_surface.Picture, Left, Top); }
    protected override void Dispose(bool all) { if (all) { _surface?.Dispose(); _surface = null; } base.Dispose(all); }
}

/// <summary>The look of iOS settings: grouped cards, switches and sliders, all drawn here instead of by Windows.</summary>
static class Ios
{
    /// <summary>For tests; otherwise the Windows setting decides.</summary>
    public static bool? ForceDark;
    public static bool Dark => ForceDark ?? Application.IsDarkModeEnabled;

    public static Color Back => Dark ? Rgb(0x1C1C1E) : Rgb(0xF2F2F7);
    public static Color Card => Dark ? Rgb(0x2C2C2E) : Color.White;
    public static Color Cell => Dark ? Rgb(0x3A3A3C) : Rgb(0xF2F2F7);
    public static Color Ink => Dark ? Color.White : Color.Black;
    public static Color Faint => Dark ? Rgb(0x98989F) : Rgb(0x6C6C72);
    public static Color Line => Dark ? Rgb(0x444448) : Rgb(0xD8D8DC);
    public static Color Track => Dark ? Rgb(0x545458) : Rgb(0xD9D9DE);
    public static Color Blue => Dark ? Rgb(0x0A84FF) : Rgb(0x007AFF);
    public static Color Green => Dark ? Rgb(0x30D158) : Rgb(0x34C759);
    public static Color Red => Dark ? Rgb(0xFF453A) : Rgb(0xFF3B30);
    static Color Rgb(int c) => Color.FromArgb(255, Color.FromArgb(c));

    public static Color Mix(Color a, Color b, double t) =>
        Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    public static void Pill(Graphics g, Color c, float x, float y, float w, float h, float r)
    {
        using var path = Stage.Rounded(x, y, w, h, r);
        using var fill = new SolidBrush(c);
        g.FillPath(fill, path);
    }

    public static void Ring(Graphics g, Color c, float width, float x, float y, float w, float h, float r)
    {
        using var path = Stage.Rounded(x, y, w, h, r);
        using var pen = new Pen(c, width);
        g.DrawPath(pen, path);
    }

    /// <summary>The white knob of switches and sliders, on a soft shadow.</summary>
    public static void Knob(Graphics g, float cx, float cy, float r, float u)
    {
        using var shade = new SolidBrush(Color.FromArgb(50, 0, 0, 0));
        g.FillEllipse(shade, cx - r - .5f * u, cy - r + .5f * u, 2 * r + u, 2 * r + 1.5f * u);
        g.FillEllipse(Brushes.White, cx - r, cy - r, 2 * r, 2 * r);
    }

    public static void Words(Graphics g, string s, Font f, Rectangle at, Color c, TextFormatFlags where = TextFormatFlags.Left) =>
        TextRenderer.DrawText(g, s, f, at, c, where | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

    public static void Prepare(Control c, Graphics g)
    {
        g.Clear(c.Parent!.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int what, ref int value, int size);
    /// <summary>Round corners and a shadow from Windows 11; Windows 10 keeps square ones.</summary>
    public static void Round(nint window) { var v = 2; _ = DwmSetWindowAttribute(window, 33, ref v, 4); }

    /// <summary>A white group of rows with thin lines between them.</summary>
    public sealed class Group : Panel
    {
        public const int Side = 16;
        public Group() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Card; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var u = DeviceDpi / 96f;
            Prepare(this, e.Graphics);
            Pill(e.Graphics, Card, 0, 0, Width - 1, Height - 1, 12 * u);
            using var line = new Pen(Line, Math.Max(1, (float)Math.Floor(u)));
            foreach (Control c in Controls)
                if (c.Top > 8 * u && c is not Tile) e.Graphics.DrawLine(line, Side * u, c.Top - 1, Width - 1, c.Top - 1);
        }
    }

    /// <summary>A row with a switch. The whole row can be clicked.</summary>
    public sealed class Switch : CheckBox
    {
        double _at = -1;
        readonly System.Windows.Forms.Timer _move = new() { Interval = 15 };

        public Switch()
        {
            AutoSize = false; Cursor = Cursors.Hand; BackColor = Card;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            _move.Tick += (_, _) =>
            {
                double goal = Checked ? 1 : 0;
                _at += (goal - _at) * .35;
                if (Math.Abs(goal - _at) < .02) { _at = goal; _move.Stop(); }
                Invalidate();
            };
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            if (IsHandleCreated && Visible && Native.AnimationsOn()) _move.Start(); else _at = Checked ? 1 : 0;
            Invalidate();
            base.OnCheckedChanged(e);
        }

        protected override void Dispose(bool all) { if (all) _move.Dispose(); base.Dispose(all); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_at < 0) _at = Checked ? 1 : 0;
            var g = e.Graphics;
            var u = DeviceDpi / 96f;
            Prepare(this, g);
            Words(g, Text, Font, new Rectangle(0, 0, Width - (int)(56 * u), Height), Ink);
            float w = 46 * u, h = 28 * u, x = Width - w - 2 * u, y = (Height - h) / 2, r = 12 * u;
            Pill(g, Mix(Track, Green, _at), x, y, w, h, h / 2);
            Knob(g, (float)(x + h / 2 + (w - h) * _at), y + h / 2, r, u);
            if (Focused && ShowFocusCues) Ring(g, Blue, 2 * u, x - u, y - u, w + 2 * u, h + 2 * u, h / 2);
        }
    }

    /// <summary>A row with a slider that rests on whole steps.</summary>
    public sealed class Slider : Control
    {
        public int Min, Max = 1, Step = 1;
        public string Unit = "";
        public event Action<int>? Moved;
        int _value;
        public int Value
        {
            get => _value;
            set
            {
                value = Math.Clamp(value, Min, Max);
                if (value == _value) return;
                _value = value; Invalidate(); Moved?.Invoke(value);
            }
        }

        public Slider()
        {
            Cursor = Cursors.Hand; BackColor = Card; TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable, true);
        }

        float U => DeviceDpi / 96f;
        float From => 72 * U;
        float To => Width - 60 * U;

        public void Reach(int x) => Value = Min + (int)Math.Round((x - From) / (To - From) * (Max - Min) / Step) * Step;

        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left && e.X > From - 16 * U && e.X < To + 16 * U) { Capture = true; _drag = true; Reach(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) Reach(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _drag = false; base.OnMouseUp(e); }
        protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) _drag = false; base.OnMouseCaptureChanged(e); }
        bool _drag;
        public bool Dragging => _drag;
        protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Left or Keys.Down) Value -= Step;
            if (e.KeyCode is Keys.Right or Keys.Up) Value += Step;
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Prepare(this, g);
            Words(g, Text, Font, new Rectangle(0, 0, (int)From, Height), Enabled ? Ink : Faint);
            Words(g, Value + Unit, Font, new Rectangle(0, 0, Width - (int)(2 * U), Height), Faint, TextFormatFlags.Right);
            float cy = Height / 2f, t = (float)(Value - Min) / (Max - Min), x = From + (To - From) * t, h = 4 * U;
            Pill(g, Track, From, cy - h / 2, To - From, h, h / 2);
            if (x - From > h) Pill(g, Enabled ? Blue : Faint, From, cy - h / 2, x - From, h, h / 2);
            Knob(g, x, cy, 11 * U, U);
            if (!Enabled) { using var veil = new SolidBrush(Color.FromArgb(110, Card)); g.FillRectangle(veil, From - 14 * U, 0, To - From + 28 * U, Height); }
            if (Focused && ShowFocusCues) Ring(g, Blue, 2 * U, x - 12 * U, cy - 12 * U, 24 * U, 24 * U, 12 * U);
        }
    }

    /// <summary>Words that act: a link in the bar on top, or a row of its own.</summary>
    public sealed class Link : Button
    {
        public Color Colour = Blue;
        public TextFormatFlags Where = TextFormatFlags.HorizontalCenter;
        bool _over;
        public Link() { Cursor = Cursors.Hand; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        protected override void OnMouseEnter(EventArgs e) { _over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Prepare(this, e.Graphics);
            Words(e.Graphics, Text, Font, ClientRectangle, _over ? Mix(Colour, Parent!.BackColor, .35) : Colour, Where);
            if (Focused && ShowFocusCues) Ring(e.Graphics, Blue, 2, 1, 1, Width - 3, Height - 3, 8);
        }
    }

    /// <summary>A character at its desk, one screen pixel to each pixel of the art, with room around it.</summary>
    public sealed class Tile : Button
    {
        public string Who = "";
        public bool On = true, Chosen;
        public Image? Logo;
        public Hook Hook;                                  // connected: a character; else the way to connect
        public int Beat;                                    // where in the movement this one starts
        bool _over;

        public Tile() { Cursor = Cursors.Hand; SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
        protected override void OnMouseEnter(EventArgs e) { _over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _over = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var u = DeviceDpi / 96f;
            Prepare(this, g);
            Pill(g, _over ? Mix(Cell, Ink, .08) : Cell, 1, 1, Width - 3, Height - 3, 10 * u);
            if (Chosen || Focused && ShowFocusCues) Ring(g, Blue, 2 * u, 1.5f * u, 1.5f * u, Width - 1 - 3 * u, Height - 1 - 3 * u, 9 * u);
            if (Hook != Hook.Ready)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Logo!, Width / 2f - 12 * u, 10 * u, 24 * u, 24 * u);
                var open = Hook == Hook.Open;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Pill(g, open ? Blue : Track, 10 * u, 41 * u, Width - 21 * u, 26 * u, 13 * u);
                Words(g, open ? "연결하기" : "연결 중…", Font, new Rectangle(0, (int)(41 * u), Width, (int)(26 * u)), open ? Color.White : Ink, TextFormatFlags.HorizontalCenter);
                Words(g, Text, Font, new Rectangle(0, Height - (int)(32 * u), Width, (int)(24 * u)), Ink, TextFormatFlags.HorizontalCenter);
                return;
            }
            using var look = new System.Drawing.Imaging.ImageAttributes();
            look.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = On ? 1 : .3f });
            var s = Math.Max(1, (int)Math.Round(u));
            var words = Text == "" ? 0 : (int)(24 * u);
            int w = Sprites.W * s, h = Sprites.H * s;
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(Sprites.Get(Who, Pose.Work, Beat % Sprites.Frames(Pose.Work), false), new Rectangle((Width - w) / 2, (Height - words - h) / 2, w, h), 0, 0, Sprites.W, Sprites.H, GraphicsUnit.Pixel, look);
            if (words > 0) Words(g, Text, Font, new Rectangle(0, Height - words - (int)(8 * u), Width, words), On ? Ink : Faint, TextFormatFlags.HorizontalCenter);
        }
    }

    /// <summary>The menu of the tray icon in the same look.</summary>
    public sealed class Menu : ContextMenuStrip
    {
        public Menu()
        {
            Renderer = new Look(); ShowImageMargin = false; ShowCheckMargin = false;
            Font = new Font("Malgun Gothic", 10f); BackColor = Card; Padding = new Padding(6);
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Round(Handle); }
        protected override void OnItemAdded(ToolStripItemEventArgs e)
        {
            e.Item!.AutoSize = false;
            e.Item.Size = e.Item is ToolStripSeparator ? new Size(168, 7) : new Size(168, 34);
            base.OnItemAdded(e);
        }

        sealed class Look : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Card);
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
            {
                using var line = new Pen(Line);
                e.Graphics.DrawLine(line, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
            }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                if (e.Item.Selected) Pill(e.Graphics, Cell, 0, 0, e.Item.Width - 1, e.Item.Height - 1, 8);
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                var box = new Rectangle(12, 0, e.Item.Width - 24, e.Item.Height);
                Words(e.Graphics, e.Item.Text!, e.Item.Font, box, e.Item.Tag is Color c ? c : Ink);
                if (e.Item is ToolStripMenuItem { Checked: true }) Words(e.Graphics, "✓", e.Item.Font, box, Blue, TextFormatFlags.Right);
            }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
        }
    }
}
