using System.Text.Json;

namespace OledAmbient.Core;

public sealed class VideoPlaylist
{
    public string[] Files { get; }
    public string Status { get; }
    public int InitialIndex { get; }
    readonly string _folder;
    readonly string _statePath;
    readonly Action<Exception>? _report;
    static bool Supported(string file) => Path.GetExtension(file).ToLowerInvariant() is ".mp4" or ".webm";
    sealed record Position(string Folder, string LastFile);

    public VideoPlaylist(string defaultFolder, string stateFolder, string? customPath = null, Action<Exception>? report = null)
    {
        _report = report;
        _statePath = Path.Combine(stateFolder, "video-playlist-state.json");
        _folder = defaultFolder;
        Status = "playlist";
        try
        {
            var custom = Environment.ExpandEnvironmentVariables(customPath ?? "");
            if (custom.Length > 0 && File.Exists(custom) && Supported(custom))
            {
                Files = [Path.GetFullPath(custom)];
                _folder = Path.GetDirectoryName(Files[0])!;
                Status = "custom";
            }
            else
            {
                if (Directory.Exists(custom)) { _folder = Path.GetFullPath(custom); Status = "custom"; }
                else if (custom.Length > 0) Status = "fallback";
                var manifest = Path.Combine(_folder, "playlist.json");
                if (File.Exists(manifest))
                {
                    var names = JsonSerializer.Deserialize<string[]>(File.ReadAllText(manifest)) ?? [];
                    Files = names.Where(n => !string.IsNullOrWhiteSpace(n) && Path.GetFileName(n) == n && Supported(n))
                        .Select(n => Path.Combine(_folder, n)).Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToArray();
                }
                else Files = Directory.Exists(_folder) ? Directory.GetFiles(_folder).Where(Supported)
                    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToArray() : [];
            }
        }
        catch (Exception ex) { Report(ex); Files = []; }
        if (Files.Length == 0) Status = "unavailable";
        InitialIndex = SelectNextForActivation();
    }

    int SelectNextForActivation()
    {
        if (Files.Length == 0) return -1;
        var next = 0;
        try
        {
            using var mutex = new Mutex(false, @"Local\OledAmbient.VideoPlaylist");
            bool acquired;
            try { acquired = mutex.WaitOne(TimeSpan.FromMilliseconds(300)); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired) return 0;
            try
            {
                Position? previous = null;
                try
                {
                    if (File.Exists(_statePath) && new FileInfo(_statePath).Length <= 65536)
                        previous = JsonSerializer.Deserialize<Position>(File.ReadAllText(_statePath));
                }
                catch (Exception ex) { Report(ex); }
                if (previous is not null && string.Equals(previous.Folder, Path.GetFullPath(_folder), StringComparison.OrdinalIgnoreCase))
                {
                    var last = Array.FindIndex(Files, file => Path.GetFileName(file).Equals(previous.LastFile, StringComparison.OrdinalIgnoreCase));
                    next = last >= 0 ? (last + 1) % Files.Length : Array.FindIndex(Files,
                        file => StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(file), previous.LastFile) > 0);
                    if (next < 0) next = 0;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(_statePath)!);
                var temporary = _statePath + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(new Position(Path.GetFullPath(_folder), Path.GetFileName(Files[next]))));
                File.Move(temporary, _statePath, true);
            }
            finally { mutex.ReleaseMutex(); }
        }
        catch (Exception ex) { Report(ex); }
        return next;
    }

    void Report(Exception ex) { try { _report?.Invoke(ex); } catch { } }
}
