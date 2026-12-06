// SDL2 GameController interop, loaded at runtime so one build works on Linux, Windows and macOS.
// Linux: the libSDL2 from Steam's runtime (or the system), falling back to one next to this DLL.
// Windows: SDL2.dll next to this DLL. macOS: libSDL2.dylib (universal) next to this DLL.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace RavenfieldController
{
    internal static class SDL
    {
        public const uint INIT_JOYSTICK = 0x200, INIT_GAMECONTROLLER = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        public struct SDLVersion { public byte major, minor, patch; }

        // ---- delegates ----
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_SetHint([MarshalAs(UnmanagedType.LPStr)] string name, [MarshalAs(UnmanagedType.LPStr)] string value);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_U_I(uint flags);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr D_P();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void D_Version(out SDLVersion v);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_I();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_I_I(int i);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr D_I_P(int i);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void D_P_V(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr D_P_P(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_P_I(IntPtr p);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void D_V();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate short D_Axis(IntPtr gc, int axis);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate byte D_Button(IntPtr gc, int button);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int D_Rumble(IntPtr gc, ushort lo, ushort hi, uint ms);

        static D_SetHint setHint; static D_U_I initSub; static D_P getError; static D_Version getVersion;
        static D_I numJoysticks; static D_I_I isGameController; static D_I_P joyName; static D_I_P gcOpen;
        static D_P_V gcClose; static D_P_P gcName; static D_P_I gcAttached; static D_P_I gcType;
        static D_V gcUpdate; static D_Axis gcAxis; static D_Button gcButton; static D_Rumble gcRumble; static D_V pump;

        public static string LoadedFrom { get; private set; } = "";
        public static string LoadError { get; private set; } = "";

        // Loads SDL2 and binds the functions. Returns false (with LoadError set) if it can't.
        public static bool Load(string pluginDir)
        {
            if (gcUpdate != null) return true;
            IntPtr lib = IntPtr.Zero;
            var tried = new List<string>();
            foreach (var cand in Candidates(pluginDir))
            {
                tried.Add(cand);
                lib = Native.Open(cand);
                if (lib != IntPtr.Zero) { LoadedFrom = cand; break; }
            }
            if (lib == IntPtr.Zero) { LoadError = "SDL2 not found. Tried: " + string.Join(", ", tried.ToArray()); return false; }
            try
            {
                setHint = Bind<D_SetHint>(lib, "SDL_SetHint");
                initSub = Bind<D_U_I>(lib, "SDL_InitSubSystem");
                getError = Bind<D_P>(lib, "SDL_GetError");
                getVersion = Bind<D_Version>(lib, "SDL_GetVersion");
                numJoysticks = Bind<D_I>(lib, "SDL_NumJoysticks");
                isGameController = Bind<D_I_I>(lib, "SDL_IsGameController");
                joyName = Bind<D_I_P>(lib, "SDL_JoystickNameForIndex");
                gcOpen = Bind<D_I_P>(lib, "SDL_GameControllerOpen");
                gcClose = Bind<D_P_V>(lib, "SDL_GameControllerClose");
                gcName = Bind<D_P_P>(lib, "SDL_GameControllerName");
                gcAttached = Bind<D_P_I>(lib, "SDL_GameControllerGetAttached");
                gcType = Bind<D_P_I>(lib, "SDL_GameControllerGetType");
                gcAxis = Bind<D_Axis>(lib, "SDL_GameControllerGetAxis");
                gcButton = Bind<D_Button>(lib, "SDL_GameControllerGetButton");
                gcRumble = Bind<D_Rumble>(lib, "SDL_GameControllerRumble");
                pump = Bind<D_V>(lib, "SDL_PumpEvents");
                gcUpdate = Bind<D_V>(lib, "SDL_GameControllerUpdate");
                return true;
            }
            catch (Exception e) { LoadError = "SDL2 at " + LoadedFrom + " is missing functions: " + e.Message; gcUpdate = null; return false; }
        }

        static IEnumerable<string> Candidates(string dir)
        {
            switch (Native.Os)
            {
                case Native.Platform.Windows:
                    yield return Path.Combine(dir, "SDL2.dll");
                    yield return "SDL2.dll";
                    break;
                case Native.Platform.Mac:
                    yield return Path.Combine(dir, "libSDL2.dylib");
                    yield return "/opt/homebrew/lib/libSDL2-2.0.0.dylib";
                    yield return "/usr/local/lib/libSDL2-2.0.0.dylib";
                    yield return "/Library/Frameworks/SDL2.framework/SDL2";
                    break;
                default:
                    yield return "libSDL2-2.0.so.0";
                    yield return Path.Combine(dir, "libSDL2-2.0.so.0");
                    break;
            }
        }

        static T Bind<T>(IntPtr lib, string name) where T : class
        {
            IntPtr f = Native.Sym(lib, name);
            if (f == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return Marshal.GetDelegateForFunctionPointer(f, typeof(T)) as T;
        }

        // ---- public API (same names as before) ----
        public static int SDL_SetHint(string name, string value) => setHint(name, value);
        public static int SDL_InitSubSystem(uint flags) => initSub(flags);
        public static IntPtr SDL_GetError() => getError();
        public static void SDL_GetVersion(out SDLVersion v) => getVersion(out v);
        public static int SDL_NumJoysticks() => numJoysticks();
        public static int SDL_IsGameController(int index) => isGameController(index);
        public static IntPtr SDL_JoystickNameForIndex(int index) => joyName(index);
        public static IntPtr SDL_GameControllerOpen(int index) => gcOpen(index);
        public static void SDL_GameControllerClose(IntPtr gc) => gcClose(gc);
        public static IntPtr SDL_GameControllerName(IntPtr gc) => gcName(gc);
        public static int SDL_GameControllerGetAttached(IntPtr gc) => gcAttached(gc);
        public static int SDL_GameControllerGetType(IntPtr gc) => gcType(gc);
        public static void SDL_GameControllerUpdate() => gcUpdate();
        public static short SDL_GameControllerGetAxis(IntPtr gc, int axis) => gcAxis(gc, axis);
        public static byte SDL_GameControllerGetButton(IntPtr gc, int button) => gcButton(gc, button);
        public static int SDL_GameControllerRumble(IntPtr gc, ushort lo, ushort hi, uint ms) => gcRumble(gc, lo, hi, ms);
        public static void SDL_PumpEvents() => pump();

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

    // Minimal cross-platform dynamic library loader for Unity's Mono.
    internal static class Native
    {
        public enum Platform { Linux, Windows, Mac }
        public static readonly Platform Os = Detect();

        static Platform Detect()
        {
            switch (UnityEngine.Application.platform)
            {
                case UnityEngine.RuntimePlatform.WindowsPlayer:
                case UnityEngine.RuntimePlatform.WindowsEditor: return Platform.Windows;
                case UnityEngine.RuntimePlatform.OSXPlayer:
                case UnityEngine.RuntimePlatform.OSXEditor: return Platform.Mac;
                default: return Platform.Linux;
            }
        }

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryW(string path);
        [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr h, string name);
        [DllImport("libdl.so.2", EntryPoint = "dlopen")] static extern IntPtr dlopen_linux(string path, int flags);
        [DllImport("libdl.so.2", EntryPoint = "dlsym")] static extern IntPtr dlsym_linux(IntPtr h, string name);
        [DllImport("libdl", EntryPoint = "dlopen")] static extern IntPtr dlopen_linux_fallback(string path, int flags);
        [DllImport("libdl", EntryPoint = "dlsym")] static extern IntPtr dlsym_linux_fallback(IntPtr h, string name);
        [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "dlopen")] static extern IntPtr dlopen_mac(string path, int flags);
        [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "dlsym")] static extern IntPtr dlsym_mac(IntPtr h, string name);

        const int RTLD_NOW = 2;
        static bool linuxFallback;

        public static IntPtr Open(string path)
        {
            try
            {
                switch (Os)
                {
                    case Platform.Windows: return LoadLibraryW(path);
                    case Platform.Mac: return dlopen_mac(path, RTLD_NOW);
                    default:
                        if (!linuxFallback)
                        {
                            try { return dlopen_linux(path, RTLD_NOW); }
                            catch (DllNotFoundException) { linuxFallback = true; }
                        }
                        return dlopen_linux_fallback(path, RTLD_NOW);
                }
            }
            catch (Exception) { return IntPtr.Zero; }
        }

        public static IntPtr Sym(IntPtr lib, string name)
        {
            switch (Os)
            {
                case Platform.Windows: return GetProcAddress(lib, name);
                case Platform.Mac: return dlsym_mac(lib, name);
                default: return linuxFallback ? dlsym_linux_fallback(lib, name) : dlsym_linux(lib, name);
            }
        }
    }
}
