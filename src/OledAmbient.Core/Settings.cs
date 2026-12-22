using System.Text.Json;
using System.Text.Json.Nodes;

namespace OledAmbient.Core;

public sealed record Settings
{
    public string VideoPath { get; init; } = "";
    public int MonitorNumber { get; init; } = 1;
    public string MonitorDeviceId { get; init; } = "";
    public int MonitorWidth { get; init; }
    public int MonitorHeight { get; init; }
    public double Brightness { get; init; } = 0.55;
    public double VideoOpacity { get; init; } = 0.4;
    public int Fps { get; init; } = 30;
    public int ShiftSeconds { get; init; } = 60;
    public int ShiftPixels { get; init; } = 80;
    public int BlackoutMinutes { get; init; } = 0;
    public bool ShowClock { get; init; } = true;
    public bool ShowHardware { get; init; } = true;
    public bool ShowAudio { get; init; } = true;
    public bool ShowNews { get; init; } = true;
    public int NewsSeconds { get; init; } = 15;
    public int NewsRefreshMinutes { get; init; } = 15;
    public bool Demo { get; init; } = false;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool UseSharedHardware { get; init; }

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OledAmbient");
    public static string FilePath => Path.Combine(Folder, "settings.json");
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static Settings Load()
    {
        Directory.CreateDirectory(Folder);
        if (!File.Exists(FilePath))
            File.WriteAllText(FilePath, JsonSerializer.Serialize(new Settings(), Json));
        return Parse(File.ReadAllText(FilePath));
    }

    public static Settings Parse(string text)
    {
        var document = JsonNode.Parse(text) as JsonObject ?? throw new InvalidDataException("settings.json inválido.");
        // Optional news settings must not prevent loading the screen settings.
        foreach (var property in document.ToArray())
        {
            var isInteger = property.Key.Equals("newsSeconds", StringComparison.OrdinalIgnoreCase) ||
                property.Key.Equals("newsRefreshMinutes", StringComparison.OrdinalIgnoreCase);
            var isBoolean = property.Key.Equals("showNews", StringComparison.OrdinalIgnoreCase);
            if ((isInteger && (property.Value is not JsonValue integer || !integer.TryGetValue<int>(out _))) ||
                (isBoolean && (property.Value is not JsonValue boolean || !boolean.TryGetValue<bool>(out _))))
                document.Remove(property.Key);
        }
        var s = JsonSerializer.Deserialize<Settings>(document.ToJsonString(), Json)
            ?? throw new InvalidDataException("settings.json inválido.");
        return s with {
            Brightness = Math.Clamp(s.Brightness, 0.05, 1),
            VideoOpacity = Math.Clamp(s.VideoOpacity, 0, 1),
            Fps = Math.Clamp(s.Fps, 10, 60),
            ShiftSeconds = Math.Clamp(s.ShiftSeconds, 10, 3600),
            ShiftPixels = Math.Clamp(s.ShiftPixels, 0, 200),
            BlackoutMinutes = Math.Clamp(s.BlackoutMinutes, 0, 120),
            NewsSeconds = Math.Clamp(s.NewsSeconds, 5, 120),
            NewsRefreshMinutes = Math.Clamp(s.NewsRefreshMinutes, 5, 120)
        };
    }
}
