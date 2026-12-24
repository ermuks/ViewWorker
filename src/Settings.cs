using System.Text.Json;

namespace PixelWorkers;

public class Settings
{
    public const int MinZoom = 1, MaxZoom = 5;
    int _zoom = 2;
    /// <summary>Screen pixels for one pixel of the art.</summary>
    public int Zoom { get => _zoom; set => _zoom = Math.Clamp(value, MinZoom, MaxZoom); }
    public bool Stroll { get; set; } = true;
    public bool Gauges { get; set; } = true;
    int _clear;
    /// <summary>How see-through the gauges are, in percent. Never fully, or they could not be found again.</summary>
    public int GaugeClear { get => _clear; set => _clear = Math.Clamp(value, 0, 90); }
    int _size = 100;
    /// <summary>The size of the gauges, in percent.</summary>
    public int GaugeSize { get => _size; set => _size = Math.Clamp(value, 10, 200); }
    public Dictionary<Tool, string> Roles { get; set; } = [];
    public HashSet<Tool> Hidden { get; set; } = [];
    /// <summary>Where the user put each character down, as a part of the screen's width.</summary>
    public Dictionary<string, double> Homes { get; set; } = [];

    static readonly string File = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PixelWorkers", "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(System.IO.File.ReadAllText(File)) ?? new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this));
    }
}
