using LibreHardwareMonitor.Hardware;

namespace OledAmbient.Core;

public sealed record HardwareFrame(
    double? CpuLoad, double? CpuTemp, double? GpuLoad, double? GpuTemp,
    double? RamLoad, string? CpuName, string? GpuName, string Status)
{
    public static HardwareFrame Empty(string status) => new(null,null,null,null,null,null,null,status);
}
public sealed record AudioFrame(float[] Bands, float Level, string Status);
public interface IHardwareReader : IDisposable
{
    HardwareFrame Read();
}
public sealed class HardwareReader : IHardwareReader
{
    readonly Computer _computer = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true };
    bool _opened;
    public HardwareFrame Read()
    {
        if (!_opened) { _computer.Open(); _opened = true; }
        foreach (var hardware in _computer.Hardware) Update(hardware);
        var all = _computer.Hardware.SelectMany(Flatten).ToArray();
        var cpu = all.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        var gpu = all.Where(h => h.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel)
            .OrderByDescending(h => Get(h, SensorType.Load, "GPU Core", "GPU Total") ?? -1).FirstOrDefault();
        var ram = all.FirstOrDefault(h => h.HardwareType == HardwareType.Memory);
        var cpuLoad = Get(cpu, SensorType.Load, "CPU Total");
        var cpuTemp = Get(cpu, SensorType.Temperature, "CPU Package", "Core (Tctl/Tdie)", "CPU Die (average)", "Core Average", "CPU Core");
        cpuTemp ??= Sensors(cpu, SensorType.Temperature).Where(s => s.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
            .Select(s => (double?)s.Value).Max();
        var gpuLoad = Get(gpu, SensorType.Load, "GPU Core", "GPU Total");
        var gpuTemp = Get(gpu, SensorType.Temperature, "GPU Core", "GPU Temperature", "GPU Hot Spot");
        var ramLoad = Get(ram, SensorType.Load, "Memory", "Physical Memory");
        return new(cpuLoad,cpuTemp,gpuLoad,gpuTemp,ramLoad,cpu?.Name,gpu?.Name,
            new[]{cpuLoad,cpuTemp,gpuLoad,gpuTemp,ramLoad}.Any(v => v.HasValue) ? "live" : "unavailable");
    }
    static void Update(IHardware h) { h.Update(); foreach(var sub in h.SubHardware) Update(sub); }
    static IEnumerable<IHardware> Flatten(IHardware h)
    {
        yield return h;
        foreach(var sub in h.SubHardware) foreach(var item in Flatten(sub)) yield return item;
    }
    static IEnumerable<ISensor> Sensors(IHardware? h, SensorType type) =>
        h is null ? [] : Flatten(h).SelectMany(x => x.Sensors).Where(s => s.SensorType == type && s.Value is float v && float.IsFinite(v));
    static double? Get(IHardware? h, SensorType type, params string[] names)
    {
        var sensors = Sensors(h,type).ToArray();
        foreach (var name in names)
            if (sensors.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } sensor)
                return sensor.Value;
        return null;
    }
    public void Dispose() { _computer.Close(); }
}
