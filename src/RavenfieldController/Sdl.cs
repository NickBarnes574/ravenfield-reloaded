// SDL2 GameController interop. Uses the libSDL2 shipped in Steam's Linux runtime.
using System;
using System.Runtime.InteropServices;

namespace RavenfieldController
{
    internal static class SDL
    {
        const string Lib = "libSDL2-2.0.so.0";
        public const uint INIT_JOYSTICK = 0x200, INIT_GAMECONTROLLER = 0x2000;

        [DllImport(Lib)] public static extern int SDL_SetHint(string name, string value);
        [DllImport(Lib)] public static extern int SDL_InitSubSystem(uint flags);
        [DllImport(Lib)] public static extern IntPtr SDL_GetError();
        [DllImport(Lib)] public static extern void SDL_GetVersion(out SDLVersion v);
        [DllImport(Lib)] public static extern int SDL_NumJoysticks();
        [DllImport(Lib)] public static extern int SDL_IsGameController(int index);
        [DllImport(Lib)] public static extern IntPtr SDL_JoystickNameForIndex(int index);
        [DllImport(Lib)] public static extern IntPtr SDL_GameControllerOpen(int index);
        [DllImport(Lib)] public static extern void SDL_GameControllerClose(IntPtr gc);
        [DllImport(Lib)] public static extern IntPtr SDL_GameControllerName(IntPtr gc);
        [DllImport(Lib)] public static extern int SDL_GameControllerGetAttached(IntPtr gc);
        [DllImport(Lib)] public static extern int SDL_GameControllerGetType(IntPtr gc);
        [DllImport(Lib)] public static extern void SDL_GameControllerUpdate();
        [DllImport(Lib)] public static extern short SDL_GameControllerGetAxis(IntPtr gc, int axis);
        [DllImport(Lib)] public static extern byte SDL_GameControllerGetButton(IntPtr gc, int button);
        [DllImport(Lib)] public static extern int SDL_GameControllerRumble(IntPtr gc, ushort lo, ushort hi, uint ms);
        [DllImport(Lib)] public static extern void SDL_PumpEvents();

        [StructLayout(LayoutKind.Sequential)]
        public struct SDLVersion { public byte major, minor, patch; }

        public static string Str(IntPtr p) => p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p);

        public static readonly string[] Buttons = {
            "A/Cross", "B/Circle", "X/Square", "Y/Triangle", "Back/Share", "Guide/PS", "Start/Options",
            "LStick", "RStick", "LB/L1", "RB/R1", "DUp", "DDown", "DLeft", "DRight",
            "Misc", "Paddle1", "Paddle2", "Paddle3", "Paddle4", "Touchpad" };
        public static readonly string[] Axes = { "LX", "LY", "RX", "RY", "LT", "RT" };
        public static readonly string[] Types = {
            "Unknown", "Xbox 360", "Xbox One/Series", "PS3", "PS4", "PS5", "Switch Pro",
            "Virtual", "Switch JoyCon L", "Switch JoyCon R", "Switch JoyCon Pair" };
    }
}
