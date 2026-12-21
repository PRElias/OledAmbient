namespace OledAmbient.Screensaver;

internal static class IdleTiming
{
    internal static bool ShouldLaunch(uint now, uint lastInput, uint timeout, uint? launchedForInput) =>
        unchecked(now - lastInput) >= timeout && launchedForInput != lastInput;
    internal static bool ShouldClose(uint lastInput, uint? launchInput, long startupMs) =>
        startupMs >= 1400 && launchInput != lastInput;
}
