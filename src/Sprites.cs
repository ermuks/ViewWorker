using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PixelWorkers;

public enum Pose { Walk, Sit, Sleep, Work, Ask, Cheer, Held }

/// <summary>Draws every character in code: a head per tool on shared bodies, then one automatic outline.</summary>
public static partial class Sprites
{
    public const int W = 50, H = 32;   // the feet stand on row H-2
    public const int CenterX = 24;

    // E eye, e its glint, F the face colour behind it; the other letters index the tool's palette
    record Look(string[] Head, Dictionary<char, uint> Pal, uint Body, uint Limb, uint Legs, uint Scarf, uint Badge, uint Badge2);

    static readonly Look[] Looks =
    [
        new([ // Codex: a robot with an orange scarf
            "......aa......",
            "......bs......",
            ".hhhhhhhhhhbb.",
            "hhbbbbbbbbbbbs",
            "hbvvvvvvvvvvbs",
            "gbFFEEFFEEFFsG",
            "gbFFEEFFEEFFsG",
            "bbFqqFFFFqqFss",
            "bbbbbbbbbbbbss",
            ".sssssssssstt."],
            new() { ['a'] = 0xFFFF5D5D, ['h'] = 0xFFFFFFFF, ['b'] = 0xFFD5E3F0, ['s'] = 0xFFA3B4D0, ['t'] = 0xFF7F8DB3, ['g'] = 0xFFFFC145,
                    ['G'] = 0xFFE0912B, ['v'] = 0xFF35608A, ['F'] = 0xFF1E3350, ['E'] = 0xFF6BFFE6, ['q'] = 0xFFE56B9A },
            0xFF35B9A8, 0xFF4D8FD6, 0xFF3A5A9E, 0xFFFF8A3D, 0xFFFFE066, 0xFFFF5D73),
        new([ // Claude: a coral bear in blue overalls
            ".hhb......hbs.",
            "hqqb......bqqs",
            "hhhhhhhhbbbbbs",
            "hFFFFFFFFFFFFs",
            "hFFeEFFFFeEFFs",
            "FFFEEFFFFEEFFs",
            "FqqFwwwwwwFqqs",
            "FqqFwwnnwwFqqs",
            "bFFFFxwwxFFFss",
            ".sssssssssstt."],
            new() { ['h'] = 0xFFFFB07C, ['b'] = 0xFFF0905F, ['F'] = 0xFFEE8558, ['s'] = 0xFFC9603F, ['t'] = 0xFFA04A3C, ['q'] = 0xFFFF9FA6,
                    ['w'] = 0xFFFFF1DC, ['x'] = 0xFFE9CBAF, ['n'] = 0xFF5A2B33, ['E'] = 0xFF3A2030, ['e'] = 0xFFFFFFFF },
            0xFF4F86D9, 0xFFEE8558, 0xFF3B62AD, 0xFFFFD04F, 0xFFFFE9A8, 0xFFFFE9A8),
        new([ // Antigravity: an astronaut with a reflecting visor
            "...hhhhhhhh...",
            ".hhwwwwwwwwws.",
            "hwwvvvvvvvvwws",
            "hwvccvvvvvvvws",
            "owFcEFFFFEFFsO",
            "owFFEFFFFEFFsO",
            "wwFqqFFFFqqFss",
            "wwwFFFFFFFFsst",
            ".wwwwwwwwwsst.",
            "...ssssssss..."],
            new() { ['h'] = 0xFFFFFFFF, ['w'] = 0xFFE9E6F7, ['s'] = 0xFFBDB6DE, ['t'] = 0xFF958CC4, ['o'] = 0xFFFF9A4D, ['O'] = 0xFFD9702E,
                    ['p'] = 0xFF8B6CF0, ['v'] = 0xFF5D6FD8, ['c'] = 0xFFA8ECFF, ['F'] = 0xFF3D3488, ['E'] = 0xFFFFF3A6, ['q'] = 0xFFE879C6 },
            0xFFE4E0F5, 0xFFC5BDE8, 0xFF7C60DC, 0xFF8B6CF0, 0xFFFF6B6B, 0xFF5CE0A0),
    ];

    static readonly Look Mouse = new([ // brings the update
            ".hbb......bbs.",
            "hbqqb....bqqbs",
            "hbqqbbbbbbqqbs",
            ".hbbbbbbbbbbs.",
            ".bFeEFFFFeEFs.",
            ".bFEEFFFFEEFs.",
            ".bqFFFnnFFFqs.",
            "..bFFwwwwFFs..",
            "...bFFwwFFs...",
            "....ssssss...."],
            new() { ['h'] = 0xFFD9DDEB, ['b'] = 0xFFAEB5CB, ['F'] = 0xFFBCC3D6, ['s'] = 0xFF8189A6, ['q'] = 0xFFFFA9B8, ['w'] = 0xFFF6F2F0,
                    ['n'] = 0xFFFF6F8C, ['E'] = 0xFF2C2438, ['e'] = 0xFFFFFFFF },
            0xFFFFC857, 0xFFAEB5CB, 0xFF8189A6, 0xFF3FBF7F, 0xFFFFFFFF, 0xFFFFFFFF);



    const uint Outline = 0xFF1A1A24, Glow = 0xFFFFEB3B, Wood = 0xFFCB9058, WoodDark = 0xFF8E5A3C, Metal = 0xFF6A7390,
               Black = 0xFF1B2036, Yellow = 0xFFFFD23F, White = 0xFFFFFFFF, Green = 0xFF4CD07D, Seat = 0xFFD9566B;
    static readonly uint[] Code = [0xFF6BE3FF, 0xFFFFB86B, 0xFF8BF59A, 0xFFFF8AC4, 0xFFFFE97A];

    static readonly Dictionary<(string, Pose, int, bool, bool), Bitmap> Cache = [];

    public static int Frames(Pose p) => p switch { Pose.Walk => 4, Pose.Sit => 1, Pose.Sleep => 4, Pose.Work => 8, Pose.Ask => 4, _ => 2 };

    public static Bitmap Get(Tool tool, Pose pose, int frame, bool left, bool glow = false) => Get(RoleOf(tool), pose, frame, left, glow);

    public static Bitmap Get(string who, Pose pose, int frame, bool left, bool glow = false)
    {
        if (who == "mouse" && pose != Pose.Held) pose = Pose.Walk;
        frame = who == "gear" ? frame & 3 : frame % Frames(pose);
        if (who == "gear") { pose = Pose.Walk; frame %= 4; }
        else if (pose is Pose.Work or Pose.Ask or Pose.Cheer) left = false;   // screen, megaphone and tick are not mirrored
        if (Cache.TryGetValue((who, pose, frame, left, glow), out var b)) return b;
        var px = new uint[W * H];
        var fx = new uint[W * H];          // signs around the character, which never light up with it
        if (who == "gear") DrawGear(px, frame, left);
        else if (who == "mouse") DrawMouse(px, frame, pose == Pose.Held);
        else Draw(px, fx, Of(who), pose, frame);
        AddOutline(px, Outline);
        if (glow)
        {
            AddOutline(px, Glow);
            // The feet touch the taskbar, so there the light takes the place of the dark edge.
            for (var x = 0; x < W; x++) if (px[(H - 1) * W + x] != 0) px[(H - 1) * W + x] = Glow;
        }
        AddOutline(fx, Outline);
        for (var i = 0; i < px.Length; i++) if (px[i] == 0) px[i] = fx[i];
        if (left && who != "gear") for (var y = 0; y < H; y++) Array.Reverse(px, y * W, W);
        return Cache[(who, pose, frame, left, glow)] = ToBitmap(px, W, H);
    }

    static void Draw(uint[] px, uint[] fx, Look k, Pose pose, int f)
    {
        const int c = CenterX;
        switch (pose)
        {
            case Pose.Walk:
            {
                var bob = f % 2;
                Leg(px, k, c - 4, 28, f == 1 ? 2 : 3);
                Leg(px, k, c + 1, 28, f == 3 ? 2 : 3);
                Torso(px, k, c - 5, 21 - bob, 7 + bob);
                Arm(px, k, c - 6 + (f == 1 ? 2 : 0), 22 - bob, 5);
                Arm(px, k, c + 4 - (f == 3 ? 2 : 0), 22 - bob, 5);
                Head(px, k, c - 6, 11 - bob, false);
                break;
            }
            case Pose.Sit:
                Torso(px, k, c - 5, 23, 8);
                Arm(px, k, c - 6, 25, 5);
                B(px, c + 1, 28, 8, 3, k.Legs);
                B(px, c + 8, 26, 3, 5, Shade(k.Legs, -.25));
                Head(px, k, c - 7, 14, false);
                break;
            case Pose.Sleep:
            {
                var up = f is 1 or 2 ? 1 : 0;
                R(px, c - 12, 29, 18, 1, White);                       // pillow
                R(px, c - 12, 30, 18, 1, 0xFFC7D2EE);
                B(px, c + 2, 25 - up, 13, 6 + up, k.Scarf);            // patchwork blanket
                B(px, c + 14, 27 - up, 3, 4 + up, k.Scarf);
                R(px, c + 4, 25 - up, 2, 6 + up, White);
                R(px, c + 9, 26 - up, 2, 5 + up, Shade(k.Scarf, .45));
                R(px, c + 13, 26 - up, 1, 5 + up, Shade(k.Scarf, -.3));
                Head(px, k, c - 10, 20, true);
                Z(fx, c + 5, 15 - up, 4);
                if (f is 1 or 2) Z(fx, c + 11, 8, 5);
                break;
            }
            case Pose.Work:
            {
                const int x = 5;
                B(px, x - 2, 16, 2, 11, Seat);                         // chair
                B(px, x - 2, 26, 12, 2, Seat);
                R(px, x + 3, 28, 2, 2, Metal);
                R(px, x, 30, 8, 1, Metal);
                Torso(px, k, x + 1, 19, 7);
                B(px, x + 9, 25, 6, 3, k.Legs);                        // thigh and shin
                B(px, x + 12, 28, 3, 3, Shade(k.Legs, -.25));
                R(px, 18, 23, 30, 1, Shade(Wood, .3));                 // desk with a drawer
                R(px, 18, 24, 30, 1, Wood);
                B(px, 20, 25, 2, 6, WoodDark);
                B(px, 37, 25, 9, 6, WoodDark);
                R(px, 38, 26, 7, 2, Wood); R(px, 38, 29, 7, 1, Wood);
                R(px, 41, 26, 1, 1, Yellow); R(px, 41, 29, 1, 1, Yellow);
                R(px, 37, 20, 3, 2, Shade(Metal, -.3));                // monitor
                R(px, 35, 22, 7, 1, Metal);
                B(px, 30, 8, 17, 12, Metal);
                R(px, 31, 9, 15, 10, Black);
                R(px, 31, 9, 15, 1, 0xFF37406B);
                R(px, 32, 9, 1, 1, 0xFFFF6B6B); R(px, 34, 9, 1, 1, Yellow); R(px, 36, 9, 1, 1, Green);
                int[] len = [8, 10, 5, 9, 11, 6, 10, 4];
                for (var i = 0; i < 4; i++)                            // code, scrolling up
                {
                    var n = (i + f / 2) % 8;
                    var w = len[n];
                    R(px, 32 + n % 2, 11 + i * 2, w / 3 + 1, 1, Code[n % 5]);
                    R(px, 34 + n % 2 + w / 3, 11 + i * 2, w - w / 3 - 1, 1, Code[(n + 2) % 5]);
                }
                B(px, 43, 20, 3, 3, 0xFFFF6B6B);                       // mug
                R(px, 46, 21, 1, 1, 0xFFFF6B6B);
                R(px, 21, 22, 8, 1, 0xFFE8ECF8);                       // keyboard
                Head(px, k, x, 9 + (f is 3 or 7 ? 1 : 0), false);
                B(px, x + 9, 21, 8, 2, k.Limb);                        // arms, striking in turn
                R(px, f % 2 == 0 ? 21 : 25, 20, 2, 2, Shade(k.Limb, .3));
                break;
            }
            case Pose.Ask:                                             // calling out through a megaphone
            {
                const int x = c - 6;
                Leg(px, k, x - 4, 28, 3);
                Leg(px, k, x + 1, 28, 3);
                Torso(px, k, x - 5, 21, 7);
                Arm(px, k, x - 6, 22, 5);
                Head(px, k, x - 7, 11 - (f == 1 ? 1 : 0), false);
                R(px, x + 7, 17, 2, 3, 0xFF3A4060);                    // mouthpiece, horn and bell
                for (var i = 0; i < 7; i++)
                {
                    var tall = 3 + i;
                    B(px, x + 9 + i, 18 - tall / 2, 1, tall, i is 2 or 3 ? White : 0xFFFF5D5D);
                }
                R(px, x + 16, 13, 2, 11, Yellow);
                R(px, x + 17, 13, 1, 11, Shade(Yellow, -.2));
                B(px, x + 4, 22, 5, 2, k.Limb);
                Arm(px, k, x + 9, 20, 4);
                for (var ring = 0; ring < Math.Min(f, 3); ring++)      // the sound travels outward
                    for (var y = 6; y < 31; y++)
                        for (var q = 0; q < 14; q++)
                        {
                            double dx = q + 5, dy = y - 18, d = Math.Sqrt(dx * dx + dy * dy);
                            if (Math.Abs(d - (8 + ring * 4)) < .6 && Math.Abs(dy) < dx * .75) P(fx, x + 14 + q, y, Yellow);
                        }
                break;
            }
            case Pose.Cheer:
                Leg(px, k, c - 4, 28 - f, 3);
                Leg(px, k, c + 1, 28 - f, 3);
                Torso(px, k, c - 5, 21 - f, 7);
                Arm(px, k, c - 9, 14 - f, 9);
                Arm(px, k, c + 7, 14 - f, 9);
                R(px, c - 8, 22 - f, 4, 2, k.Limb);
                R(px, c + 4, 22 - f, 4, 2, k.Limb);
                Head(px, k, c - 7, 11 - f, false);
                for (var i = 0; i < 3; i++) R(fx, c + 12 + i, 6 + i, 2, 2, Green);     // tick
                for (var i = 0; i < 5; i++) R(fx, c + 15 + i, 7 - i, 2, 2, Green);
                break;
            case Pose.Held:                                            // hanging from the pointer, legs kicking
                Leg(px, k, c - 4 - f, 27, 3 + f);
                Leg(px, k, c + 1 + f, 27, 4 - f);
                Torso(px, k, c - 5, 21, 7);
                Arm(px, k, c - 9, 13 + f, 10 - f);
                Arm(px, k, c + 7, 14 - f, 9 + f);
                R(px, c - 8, 22, 4, 2, k.Limb);
                R(px, c + 4, 22, 4, 2, k.Limb);
                Head(px, k, c - 7, 11, false);
                break;
        }
    }

    /// <summary>A mouse carrying a download sign over its head.</summary>
    static void DrawMouse(uint[] px, int f, bool held)
    {
        const int c = CenterX;
        var k = Mouse;
        const uint tail = 0xFFF08CA0;
        R(px, c - 8, 28, 4, 1, tail); R(px, c - 10, 26 - f % 2, 2, 3, tail); R(px, c - 12, 25 - f % 2, 2, 1, tail);
        if (held) { Leg(px, k, c - 4 - f % 2, 28, 2 + f % 2); Leg(px, k, c + 1 + f % 2, 28, 3 - f % 2); }
        else { Leg(px, k, c - 4, 28, f == 1 ? 2 : 3); Leg(px, k, c + 1, 28, f == 3 ? 2 : 3); }
        Torso(px, k, c - 5, 21, 7);
        Arm(px, k, c - 9, 9, 14); Arm(px, k, c + 7, 9, 14);
        R(px, c - 8, 22, 4, 2, k.Limb); R(px, c + 4, 22, 4, 2, k.Limb);
        Head(px, k, c - 7, 12, false);
        B(px, c - 8, 1, 16, 10, 0xFF2F8CF0);                           // the sign: an arrow into a tray
        R(px, c - 1, 2, 2, 3, White);
        R(px, c - 3, 5, 6, 1, White); R(px, c - 2, 6, 4, 1, White); R(px, c - 1, 7, 2, 1, White);
        R(px, c - 5, 9, 10, 1, White); R(px, c - 5, 7, 1, 2, White); R(px, c + 4, 7, 1, 2, White);
    }

    /// <summary>A gear whose rim turns while its face stays upright, so it can always be read.</summary>
    static void DrawGear(uint[] px, int step, bool left)
    {
        const double cx = CenterX, cy = 20.0;
        var turn = step * Math.PI / 16;                                // four steps from one tooth to the next
        for (var y = 0; y < H - 1; y++)
            for (var x = 0; x < W; x++)
            {
                double dx = x + .5 - cx, dy = y + .5 - cy, r = Math.Sqrt(dx * dx + dy * dy), a = Math.Atan2(dy, dx) - turn;
                var tooth = Math.Cos(a * 8) > -.05;
                if (r > (tooth ? 11 : 8.6)) continue;
                var light = (-dx - dy) / 16;
                P(px, x, y, r > 8.6 ? Shade(0xFF8FA3C4, light * .5) : r > 7.6 ? Shade(0xFF7388AF, light * .5)
                    : r > 6.4 ? (Math.Cos(a * 8) > .3 ? 0xFFFFC145 : 0xFFE8952F) : Shade(0xFFFFE9BF, light * .4));
            }
        var look = left ? -1 : 1;
        foreach (var ex in new[] { -3, 2 })
        {
            R(px, CenterX + ex + look, 18, 2, 3, 0xFF3A2A48);
            P(px, CenterX + ex + look, 18, White);
        }
        R(px, CenterX - 5 + look, 21, 2, 1, 0xFFFF9FA6);
        R(px, CenterX + 4 + look, 21, 2, 1, 0xFFFF9FA6);
        R(px, CenterX - 1 + look, 22, 2, 1, 0xFFB0506A);
    }

    public const int ChuteH = 34;       // the lowest rows overlap the hands of the character below
    static readonly Dictionary<(string, bool), Bitmap> Chutes = [];

    public static Bitmap Chute(Tool tool, bool open)
    {
        var who = RoleOf(tool);
        if (Chutes.TryGetValue((who, open), out var b)) return b;
        var px = new uint[W * ChuteH];
        void Dot(int x, int y, uint c) { if (x >= 0 && x < W && y >= 0 && y < ChuteH) px[y * W + x] = c; }
        var cloth = tool == Tool.Gear ? 0xFFFF6B6B : Of(who).Scarf;
        double rx = open ? 17 : 8, ry = open ? 13 : 10;
        var top = open ? 1 : 6;
        for (var x = 1; x < W - 1; x++)
        {
            var u = (x + .5 - CenterX) / rx;
            if (Math.Abs(u) >= 1) continue;
            var stripe = (int)Math.Floor((Math.Asin(u) / Math.PI + .5) * 7);     // seven panels, narrower toward the rim
            var c = stripe % 2 == 0 ? cloth : White;
            int y0 = (int)Math.Round(top + ry * (1 - Math.Sqrt(1 - u * u))), y1 = top + (int)ry + (stripe % 2 == 0 ? 1 : 0);
            for (var y = y0; y < y1; y++) Dot(x, y, Shade(c, u > .45 ? -.25 : u < -.2 && y < y0 + 4 ? .3 : 0));
        }
        var src = (uint[])px.Clone();
        for (var y = 1; y < ChuteH - 1; y++)
            for (var x = 1; x < W - 1; x++)
                if (src[y * W + x] == 0 && (src[y * W + x - 1] | src[y * W + x + 1] | src[(y - 1) * W + x] | src[(y + 1) * W + x]) != 0) Dot(x, y, Outline);
        int from = top + (int)ry + 2;
        foreach (var side in new[] { -1, 1 })
            foreach (var spread in new[] { .95, .35 })
                for (var y = from; y < ChuteH; y++)
                {
                    var t = (double)(y - from) / (ChuteH - 1 - from);
                    var start = rx * spread * side;
                    Dot((int)Math.Round(CenterX - .5 + start + (8 * side - start) * t), y, 0xFF9AA3BC);
                }
        return Chutes[(who, open)] = ToBitmap(px, W, ChuteH);
    }

    static Bitmap ToBitmap(uint[] px, int w, int h)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat);
        Marshal.Copy(MemoryMarshal.Cast<uint, int>(px).ToArray(), 0, d.Scan0, px.Length);
        b.UnlockBits(d);
        return b;
    }

    /// <summary>A shaded body with a scarf, two badges and a belt.</summary>
    static void Torso(uint[] px, Look k, int x, int y, int h)
    {
        B(px, x, y, 10, h, k.Body);
        R(px, x + 1, y, 8, 2, k.Scarf);
        R(px, x + 1, y + 1, 8, 1, Shade(k.Scarf, -.22));
        R(px, x + 3, y + 3, 2, 1, k.Badge);
        R(px, x + 6, y + 3, 1, 1, k.Badge2);
        R(px, x, y + h - 2, 10, 2, k.Legs);
    }

    static void Arm(uint[] px, Look k, int x, int y, int h)
    {
        B(px, x, y, 2, h, k.Limb);
        R(px, x, h > 6 ? y : y + h - 1, 2, 1, Shade(k.Limb, .4));      // the hand
    }

    static void Leg(uint[] px, Look k, int x, int y, int h)
    {
        R(px, x, y, 3, h, k.Legs);
        R(px, x, y + h - 1, 3, 1, Shade(k.Legs, -.4));                 // the shoe
    }

    /// <summary>A block lit from the top left.</summary>
    static void B(uint[] px, int x, int y, int w, int h, uint c)
    {
        R(px, x, y, w, h, c);
        R(px, x + w - 1, y, 1, h, Shade(c, -.22));
        R(px, x, y + h - 1, w, 1, Shade(c, -.22));
        R(px, x, y, w - 1, 1, Shade(c, .25));
    }

    /// <summary>Lights lean to warm cream and shadows to violet, so one colour gives more than one hue.</summary>
    static uint Shade(uint c, double by)
    {
        var to = by > 0 ? 0xFFFFF6D8u : 0xFF2C1F52u;
        var t = Math.Abs(by);
        uint Ch(int s) => (uint)(((c >> s) & 255) * (1 - t) + ((to >> s) & 255) * t) << s;
        return 0xFF000000 | Ch(16) | Ch(8) | Ch(0);
    }

    static void Head(uint[] px, Look k, int x, int y, bool closed)
    {
        var lid = Array.FindLastIndex(k.Head, r => r.Contains('E'));      // closed eyes keep only their lowest row
        for (var j = 0; j < k.Head.Length; j++)
            for (var i = 0; i < k.Head[j].Length; i++)
            {
                var ch = k.Head[j][i];
                if (ch == '.') continue;
                if (closed && j < lid && (ch is 'E' or 'e')) ch = 'F';
                P(px, x + i, y + j, k.Pal[ch]);
            }
    }

    static void Z(uint[] px, int x, int y, int n)
    {
        for (var i = 0; i < n; i++) { P(px, x + i, y, White); P(px, x + i, y + n - 1, White); P(px, x + n - 1 - i, y + i, White); }
    }

    static void R(uint[] px, int x, int y, int w, int h, uint c)
    { for (var j = y; j < y + h; j++) for (var i = x; i < x + w; i++) P(px, i, j, c); }

    static void P(uint[] px, int x, int y, uint c) { if (x >= 0 && x < W && y >= 0 && y < H) px[y * W + x] = c; }

    // A dark edge keeps the characters readable on light and dark windows alike.
    static void AddOutline(uint[] px, uint colour)
    {
        var src = (uint[])px.Clone();
        bool Solid(int x, int y) => x >= 0 && x < W && y >= 0 && y < H && src[y * W + x] != 0;
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                if (src[y * W + x] == 0 && (Solid(x - 1, y) || Solid(x + 1, y) || Solid(x, y - 1) || Solid(x, y + 1)))
                    px[y * W + x] = colour;
    }
}
