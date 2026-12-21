using System.Text.Json;

namespace OledAmbient.Core;

public sealed record Settings
{
    public string VideoPath { get; init; } = "";
    public int MonitorNumber { get; init; } = 1;
    public double Brightness { get; init; } = 0.55;
    public double VideoOpacity { get; init; } = 0.4;
    public int Fps { get; init; } = 30;
    public int ShiftSeconds { get; init; } = 60;
    public int ShiftPixels { get; init; } = 80;
    public int BlackoutMinutes { get; init; } = 15;
    public bool ShowClock { get; init; } = true;
    public bool ShowHardware { get; init; } = true;
    public bool ShowAudio { get; init; } = true;
    public bool Demo { get; init; } = false;

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OledAmbient");
    public static string FilePath => Path.Combine(Folder, "settings.json");
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static Settings Load()
    {
        Directory.CreateDirectory(Folder);
        if (!File.Exists(FilePath))
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Settings(), Json));
        var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json)
            ?? throw new InvalidDataException("settings.json inválido.");
        return s with {
            Brightness = Math.Clamp(s.Brightness, 0.05, 1),
            VideoOpacity = Math.Clamp(s.VideoOpacity, 0, 1),
            Fps = Math.Clamp(s.Fps, 10, 60),
            ShiftSeconds = Math.Clamp(s.ShiftSeconds, 10, 3600),
            ShiftPixels = Math.Clamp(s.ShiftPixels, 0, 200),
            BlackoutMinutes = Math.Clamp(s.BlackoutMinutes, 1, 120)
        };
    }
}
