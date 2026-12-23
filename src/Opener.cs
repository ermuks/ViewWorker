using System.Diagnostics;

namespace PixelWorkers;

/// <summary>Brings up the app on the character's project.</summary>
public static class Opener
{
    public static void Open(Project p)
    {
        try { Process.Start(new ProcessStartInfo(Target(p)) { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or System.IO.FileNotFoundException)
        { MessageBox.Show($"{p.Tool} 앱을 열지 못했습니다.\n{e.Message}", "Pixel Workers"); }
    }

    // Codex and Claude take a link to one conversation. Antigravity has none for projects;
    // starting it again brings its open window to the front.
    public static string Target(Project p) => p switch
    {
        { Link: not "" } => p.Link,
        { Tool: Tool.Codex } => "codex://launch",
        { Tool: Tool.Claude } => "claude://code/main-window",
        _ => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Antigravity", "Antigravity.exe"),
    };
}
