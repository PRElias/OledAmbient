using OledAmbient.Core;
using OledAmbient.Server;

var settings = Settings.Load();
if (args.Contains("--demo", StringComparer.OrdinalIgnoreCase)) settings = settings with { Demo = true };
await using var app = await AmbientHost.StartAsync(settings);
Console.WriteLine($"OledAmbient: {AmbientHost.Address(app)}");
await app.WaitForShutdownAsync();
