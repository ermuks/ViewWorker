using System.Text;

namespace PixelWorkers;

/// <summary>Developer switch --film FILE: plays a throw and draws the frames on grey, without showing or capturing anything.</summary>
static class Film
{
    public static void Play(Stage stage, string file, Action done)
    {
        var sheet = new Bitmap(1920 * 2, 1040);
        var g = Graphics.FromImage(sheet);
        g.Clear(Color.DimGray);
        var log = new StringBuilder();
        var start = Environment.TickCount64;
        var timer = new System.Windows.Forms.Timer { Interval = 20 };
        Flight? f = null;
        var step = 0;
        long next = 3000;
        timer.Tick += (_, _) =>
        {
            var t = Environment.TickCount64 - start;
            if (t < next) return;
            if (step == 0) { stage.Shoot(g); g.TranslateTransform(1920, 0); f = stage.Lift("p1"); next = t; }
            else if (step <= 10) { f?.HandTo(new Point(500 + step * 25, 900 - step * 20)); next = t + 15; if (step == 10) f?.LetGo(); }
            else
            {
                log.AppendLine($"{t} x={f?.X:F0} landed={f?.Landed}");
                if (f is { Landed: false } && (step - 11) % 12 == 0) f.Shoot(g);
                if (f == null || f.Landed || step > 400) { timer.Stop(); stage.Shoot(g); sheet.Save(file); SettingsForm.Shoot(file + ".settings.png"); File.WriteAllText(file + ".txt", log + stage.Rove(20000, false) + "\n---- all put down\n" + stage.Rove(20000, true)); done(); return; }
                next = t + 15;
            }
            step++;
        };
        timer.Start();
    }
}
