namespace OledAmbient.Screensaver;

internal static class IdleTiming
{
    internal static bool ShouldLaunch(uint now, uint lastInput, uint timeout, uint? launchedForInput) =>
        unchecked(now - lastInput) >= timeout && launchedForInput != lastInput;
    internal static bool ShouldClose(uint lastInput, uint? launchInput, long startupMs) =>
        startupMs >= 1400 && launchInput != lastInput;
    internal static bool ShouldYield(uint elapsed, bool enabled, uint saverSeconds, bool running, bool desktopReady, bool displayOn) =>
        running || !desktopReady || !displayOn || enabled && saverSeconds > 0 &&
        elapsed >= Math.Max(0L, (long)saverSeconds * 1000 - 3000);
    internal static bool SaverDue(uint elapsed, bool enabled, uint saverSeconds) =>
        enabled && saverSeconds > 0 && elapsed >= (long)saverSeconds * 1000;
}
