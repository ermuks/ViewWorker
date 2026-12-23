using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Microsoft.Win32;

namespace PixelWorkers;

/// <summary>Every change applies at once, on the characters behind this window; there is nothing to confirm.</summary>
sealed class SettingsForm : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static SettingsForm? _open;
    static ToolStripDropDown? _drop;

    public static void Open(Settings s, Action changed)
    {
        void Apply() { changed(); try { s.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        if (_open == null) { _open = new SettingsForm(s, Apply); _open.FormClosed += (_, _) => _open = null; _open.Show(); }
        _open.Activate();
    }

    SettingsForm(Settings s, Action Apply)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Pixel Workers 설정"; Font = new Font("Malgun Gothic", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; TopMost = true;
        StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(340, 376);

        Label Head(string t, int y) => new() { Text = t, Left = 20, Top = y, AutoSize = true, ForeColor = SystemColors.GrayText };
        Controls.Add(Head("보일 캐릭터", 16));
        var x = 20;
        foreach (var tool in new[] { Tool.Codex, Tool.Claude, Tool.Antigravity })
        {
            var box = new Face { Left = x, Top = 40, Width = 96, Height = 88, Text = tool.ToString(), Opens = true };
            void Dress() { box.Who = Sprites.RoleOf(tool); box.On = !s.Hidden.Contains(tool); box.Invalidate(); }
            Dress();
            box.Click += (_, _) => Pick(box, box.On ? box.Who : null, who =>
            {
                if (who == null) s.Hidden.Add(tool);
                else { s.Hidden.Remove(tool); s.Roles[tool] = who; Sprites.SetRoles(s.Roles); }
                Dress(); Apply();
            });
            Controls.Add(box);
            x += 102;
        }

        Controls.Add(Head("크기", 146));
        var value = new Label { Text = s.Zoom.ToString(), Left = 296, Top = 146, AutoSize = true };
        var size = new TrackBar
        {
            Minimum = Settings.MinZoom, Maximum = Settings.MaxZoom, Value = s.Zoom, SmallChange = 1, LargeChange = 1, TickFrequency = 1,
            AutoSize = false, Left = 64, Top = 140, Width = 226, Height = 36,
        };
        size.ValueChanged += (_, _) => { s.Zoom = size.Value; value.Text = s.Zoom.ToString(); Apply(); };
        Controls.AddRange([size, value]);

        var stroll = new CheckBox { Text = "쉴 때 돌아다니기", Left = 20, Top = 180, Width = 300, Height = 28, Checked = s.Stroll };
        stroll.CheckedChanged += (_, _) => { s.Stroll = stroll.Checked; Apply(); };
        var gauges = new CheckBox { Text = "남은 사용량 보기", Left = 20, Top = 212, Width = 300, Height = 28, Checked = s.Gauges };
        gauges.CheckedChanged += (_, _) => { s.Gauges = gauges.Checked; Apply(); };
        var clearName = Head("투명도", 252);
        clearName.Left = 40;
        var clearValue = new Label { Text = $"{s.GaugeClear}%", Left = 290, Top = 252, AutoSize = true };
        var clear = new TrackBar
        {
            Minimum = 0, Maximum = 9, Value = s.GaugeClear / 10, SmallChange = 1, LargeChange = 1, TickFrequency = 1,
            AutoSize = false, Left = 92, Top = 246, Width = 194, Height = 36, Enabled = s.Gauges,
        };
        clear.ValueChanged += (_, _) => { s.GaugeClear = clear.Value * 10; clearValue.Text = $"{s.GaugeClear}%"; Apply(); };
        gauges.CheckedChanged += (_, _) => clear.Enabled = gauges.Checked;
        var auto = new CheckBox { Text = "Windows 시작 시 실행", Left = 20, Top = 284, Width = 300, Height = 28 };
        using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) auto.Checked = k?.GetValue("PixelWorkers") != null;
        auto.CheckedChanged += (_, _) =>
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (auto.Checked) k.SetValue("PixelWorkers", $"\"{Environment.ProcessPath}\""); else k.DeleteValue("PixelWorkers", false);
        };
        var quit = new Button { Text = "앱 종료", Left = 230, Top = 328, Width = 90, Height = 32 };
        quit.Click += (_, _) => Application.Exit();
        Controls.Add(Head("v" + Updater.Current, 336));
        Controls.AddRange([stroll, gauges, clearName, clear, clearValue, auto, quit]);
        ResumeLayout(false);
        PerformAutoScale();
    }

    /// <summary>Opens everyone below a card. One click takes a character; the last cell takes none.</summary>
    static ToolStripDropDown Pick(Control below, string? now, Action<string?> chosen)
    {
        const int across = 7;
        var u = below.Height / 88f;
        int cell = (int)(56 * u), gap = (int)(6 * u);
        List<(string? Id, string Name)> all = [.. Sprites.Characters.Select(c => ((string?)c.Id, c.Name)), (null, "안 보이기")];
        var grid = new Panel { Size = new Size(across * cell + 2 * gap, (all.Count + across - 1) / across * cell + 2 * gap), BackColor = below.Parent!.BackColor };
        var names = new ToolTip { InitialDelay = 200, ReshowDelay = 50 };
        var drop = _drop = new ToolStripDropDown { Padding = Padding.Empty, BackColor = grid.BackColor };
        for (var i = 0; i < all.Count; i++)
        {
            var (id, name) = all[i];
            var face = new Face
            {
                Bounds = new Rectangle(gap + i % across * cell, gap + i / across * cell, cell - 2, cell - 2),
                Who = id, On = true, Chosen = id == now, AccessibleName = name,
            };
            names.SetToolTip(face, name);
            face.Click += (_, _) => { drop.Close(); chosen(id); };
            grid.Controls.Add(face);
        }
        drop.Items.Add(new ToolStripControlHost(grid) { Margin = Padding.Empty, Padding = Padding.Empty, AutoSize = false, Size = grid.Size });
        drop.Closed += (_, _) => below.BeginInvoke(() => { names.Dispose(); drop.Dispose(); });
        drop.Show(below, new Point(0, below.Height + 2));
        grid.Controls.OfType<Face>().First(f => f.Chosen).Focus();
        return drop;
    }

    /// <summary>For tests: draws the window into a file.</summary>
    public static void Shoot(string file)
    {
        var s = new Settings { Hidden = [Tool.Antigravity] };
        using var f = new SettingsForm(s, () => { }) { StartPosition = FormStartPosition.Manual, Location = new Point(-5000, 0) };
        f.Show(); Application.DoEvents();
        using var b = new Bitmap(f.Width, f.Height);
        f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
        b.Save(file);

        var drop = Pick(f.Controls.OfType<Face>().First(), "fox", _ => { });
        Application.DoEvents();
        var grid = ((ToolStripControlHost)drop.Items[0]).Control;
        using var p = new Bitmap(grid.Width, grid.Height);
        grid.DrawToBitmap(p, new Rectangle(Point.Empty, grid.Size));
        p.Save(file + ".pick.png");
        drop.Close(); Application.DoEvents();

        // The same clicks a person makes: another character for Claude, one for the hidden Antigravity, none for Codex.
        var cards = f.Controls.OfType<Face>().ToList();
        foreach (var (card, cell) in new[] { (1, 6), (2, 9), (0, 27) })
        {
            cards[card].PerformClick(); Application.DoEvents();
            ((ToolStripControlHost)_drop!.Items[0]).Control.Controls.OfType<Face>().ElementAt(cell).PerformClick(); Application.DoEvents();
        }
        var again = System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(s))!;
        File.WriteAllText(file + ".txt", $"roles {string.Join(", ", again.Roles)}; hidden {string.Join(", ", again.Hidden)}; now {Sprites.RoleOf(Tool.Claude)}, {Sprites.RoleOf(Tool.Antigravity)}");
        Sprites.SetRoles([]);
    }

    /// <summary>A button that is a character: faded when it is not shown, with a mark when it opens the others.</summary>
    sealed class Face : Button
    {
        public string? Who;
        public bool On, Chosen, Opens;
        bool _over;

        public Face()
        {
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _over = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var u = Height / (Opens ? 88f : 54f);
            g.Clear(Parent!.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var back = new SolidBrush(Color.FromArgb(_over || Chosen ? 100 : Opens && On ? 60 : 24, 128, 134, 160));
            using var edge = new Pen(Chosen || Focused && ShowFocusCues ? Color.FromArgb(255, 214, 40) : Color.FromArgb(Opens && On ? 200 : 70, 128, 134, 160), (Chosen ? 2.5f : 1.5f) * u);
            using var box = Stage.Rounded(2, 2, Width - 5, Height - 5, 6 * u);
            g.FillPath(back, box); g.DrawPath(edge, box);

            using var ink = new Pen(Color.FromArgb(170, 176, 196), 2.5f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            if (Who == null)                                            // nobody: a struck-out circle
            {
                float r = 11 * u, cx = Width / 2f, cy = Height / 2f, d = r * .7071f;
                g.DrawEllipse(ink, cx - r, cy - r, 2 * r, 2 * r); g.DrawLine(ink, cx - d, cy - d, cx + d, cy + d);
                return;
            }
            using var look = new ImageAttributes();
            look.SetColorMatrix(new ColorMatrix { Matrix33 = On ? 1 : .3f });
            var side = 20 * Math.Max(1, (int)Math.Round((Opens ? 2.6 : 2) * u));
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(Sprites.Get(Who, Pose.Walk, 0, false), new Rectangle((Width - side) / 2, Opens ? (int)(3 * u) : (Height - side) / 2, side, side),
                Sprites.CenterX - 10, 11, 20, 20, GraphicsUnit.Pixel, look);
            if (!Opens) return;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, (int)(62 * u), Width, (int)(24 * u)), On ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            g.DrawLines(ink, [new PointF(Width - 19 * u, 12 * u), new PointF(Width - 14.5f * u, 16.5f * u), new PointF(Width - 10 * u, 12 * u)]);
        }
    }
}
