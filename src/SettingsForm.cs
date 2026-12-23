using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Microsoft.Win32;

namespace PixelWorkers;

/// <summary>Every change applies at once, on the characters behind this window; there is nothing to confirm.</summary>
sealed class SettingsForm : Form
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static SettingsForm? _open;

    public static void Open(Settings s, Action changed)
    {
        if (_open == null) { _open = new SettingsForm(s, changed); _open.FormClosed += (_, _) => _open = null; _open.Show(); }
        _open.Activate();
    }

    SettingsForm(Settings s, Action changed)
    {
        void Apply() { changed(); try { s.Save(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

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
            var box = new Face(tool) { Left = x, Top = 40, Width = 96, Height = 88, Text = tool.ToString(), Checked = !s.Hidden.Contains(tool) };
            box.CheckedChanged += (_, _) => { if (box.Checked) s.Hidden.Remove(tool); else s.Hidden.Add(tool); Apply(); };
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

    /// <summary>For tests: draws the window into a file.</summary>
    public static void Shoot(string file)
    {
        using var f = new SettingsForm(new Settings { Hidden = [Tool.Antigravity] }, () => { }) { StartPosition = FormStartPosition.Manual, Location = new Point(-5000, 0) };
        f.Show(); Application.DoEvents();
        using var b = new Bitmap(f.Width, f.Height);
        f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
        b.Save(file);
    }

    /// <summary>A check box that is a character: bright with a tick when shown, faded when not.</summary>
    sealed class Face : CheckBox
    {
        readonly Tool _tool;
        public Face(Tool tool)
        {
            _tool = tool; AutoSize = false; Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var u = Height / 88f;
            g.Clear(Parent!.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var back = new SolidBrush(Color.FromArgb(Checked ? 60 : 24, 128, 134, 160));
            using var edge = new Pen(Focused && ShowFocusCues ? SystemColors.Highlight : Color.FromArgb(Checked ? 200 : 90, 128, 134, 160), 1.5f * u);
            using var box = Stage.Rounded(1, 1, Width - 3, Height - 3, 6 * u);
            g.FillPath(back, box); g.DrawPath(edge, box);

            using var look = new ImageAttributes();
            look.SetColorMatrix(new ColorMatrix { Matrix33 = Checked ? 1 : .3f });
            var side = (int)(20 * Math.Max(1, Math.Round(2.6 * u)));
            g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(Sprites.Get(_tool, Pose.Walk, 0, false), new Rectangle((Width - side) / 2, (int)(3 * u), side, side),
                Sprites.CenterX - 10, 11, 20, 20, GraphicsUnit.Pixel, look);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, (int)(62 * u), Width, (int)(24 * u)), Checked ? ForeColor : SystemColors.GrayText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (!Checked) return;
            using var tick = new Pen(Color.FromArgb(76, 208, 125), 3 * u) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLines(tick, [new PointF(Width - 20 * u, 14 * u), new PointF(Width - 15 * u, 19 * u), new PointF(Width - 8 * u, 9 * u)]);
        }
    }
}
