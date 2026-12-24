using System.Runtime.InteropServices;

namespace OledAmbient.Screensaver;

[StructLayout(LayoutKind.Sequential)]
internal struct GamepadState
{
    internal ushort Buttons;
    internal byte LeftTrigger, RightTrigger;
    internal short LeftX, LeftY, RightX, RightY;

    internal readonly bool Active => (Buttons & 0xF3FF) != 0 || LeftTrigger > 30 || RightTrigger > 30 ||
        Outside(LeftX, LeftY, 7849) || Outside(RightX, RightY, 8689);

    static bool Outside(short x, short y, int deadzone) =>
        (long)x * x + (long)y * y > (long)deadzone * deadzone;
}

internal sealed class GamepadActivity
{
    readonly bool[] _previous = new bool[4];
    uint? _lastInput;
    int _api = 1;
    internal int ConnectedCount { get; private set; }

    [StructLayout(LayoutKind.Sequential)]
    struct State { internal uint Packet; internal GamepadState Gamepad; }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    static extern uint GetState(uint index, out State state);
    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
    static extern uint GetLegacyState(uint index, out State state);

    internal bool Poll(uint now)
    {
        var activity = false;
        ConnectedCount = 0;
        for (uint index = 0; index < 4; index++)
        {
            State state = default;
            var connected = false;
            try
            {
                if (_api == 1) connected = GetState(index, out state) == 0;
                else if (_api == 2) connected = GetLegacyState(index, out state) == 0;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // Try the built-in legacy API on the next poll; unavailable APIs never break idle watching.
                _api = _api == 1 ? 2 : 0;
            }
            if (connected) ConnectedCount++;
            activity |= Observe((int)index, connected ? state.Gamepad : default, now);
        }
        return activity;
    }

    internal bool Observe(int index, GamepadState state, uint now)
    {
        var active = state.Active;
        // Held controls count continuously; release/disconnection starts a fresh idle period.
        var activity = active || _previous[index];
        _previous[index] = active;
        if (activity) _lastInput = now;
        return activity;
    }

    internal uint LatestInput(uint now, uint mouseKeyboardInput) =>
        _lastInput is uint gamepad && unchecked(now - gamepad) < unchecked(now - mouseKeyboardInput)
            ? gamepad : mouseKeyboardInput;
}
