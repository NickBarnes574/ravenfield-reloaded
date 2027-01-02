// The controller's Share button (Xbox Series pads and others that have one). SDL reports it where it can. Under Proton
// it can't: Wine passes on only the classic Xbox buttons, and the Share button is a key (KEY_RECORD) to Linux. So on
// Linux, natively or under Proton, the pad's own event file (/dev/input/eventN) is read as well, for that key only.
// Everything is non-blocking on the main thread: a thread stuck in a read could keep the game from closing.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RavenfieldController
{
    internal static class ShareButton
    {
        const float ScanSeconds = 3f, SameSeconds = 0.3f;   // SDL and Linux may both report one press
        const int BufferSize = ShareModel.EventSize * 32;

        interface IFile { bool Read(byte[] into, out int got); void Close(); }   // false = the file is gone; got 0 = nothing new

        static readonly Dictionary<string, KeyValuePair<IFile, int>> open = new Dictionary<string, KeyValuePair<IFile, int>>();
        static readonly byte[] buffer = new byte[BufferSize];
        static bool off, sdlWas, said;
        static float nextScan, last = -10f;
        static string failed = "";

        // Once a frame, after Gamepad.Poll. True on the frame Share went down.
        public static bool Tick(bool sdlShare)
        {
            bool sdl = sdlShare && !sdlWas, linux = false;
            sdlWas = sdlShare;
            if (!off) try { linux = Linux(); } catch (Exception e) { off = true; Plugin.Log.LogWarning("[Share] Linux event files off: " + e.Message); }
            if (!sdl && !linux) return false;
            if (!said) { said = true; Plugin.Log.LogInfo("[Share] first press, seen by " + (sdl && linux ? "SDL and Linux" : sdl ? "SDL" : "Linux")); }
            if (Time.unscaledTime - last < SameSeconds) return false;
            last = Time.unscaledTime;
            return Application.isFocused || !Plugin.Pad.IgnoreUnfocused;
        }

        static bool Linux()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + ScanSeconds;
                Scan();
                if (off) return false;
            }
            bool pressed = false;
            List<string> gone = null;
            foreach (var f in open)
            {
                int got;
                if (!f.Value.Key.Read(buffer, out got)) { (gone = gone ?? new List<string>()).Add(f.Key); continue; }
                if (got > 0 && ShareModel.Pressed(buffer, got, f.Value.Value)) pressed = true;
            }
            if (gone != null) foreach (var g in gone) { open[g].Key.Close(); open.Remove(g); Plugin.Log.LogInfo("[Share] " + g + " closed (controller gone)"); }
            return pressed;
        }

        static void Scan()
        {
            string list;
            if (Native.Os == Native.Platform.Linux) list = System.IO.File.ReadAllText("/proc/bus/input/devices");
            else if (Native.Os == Native.Platform.Windows && Wine.Present) list = Wine.ReadText("/proc/bus/input/devices");
            else { off = true; return; }   // real Windows and macOS: SDL only
            foreach (var d in ShareModel.Devices(list))
            {
                if (open.ContainsKey(d.Key)) continue;
                string error;
                IFile f = Native.Os == Native.Platform.Linux ? (IFile)Posix.Open("/dev/input/" + d.Key, out error) : Wine.Open("/dev/input/" + d.Key, out error);
                if (f != null) { open[d.Key] = new KeyValuePair<IFile, int>(f, d.Value); Plugin.Log.LogInfo("[Share] listening on " + d.Key + " for key " + d.Value); }
                else if (failed != d.Key + error) { failed = d.Key + error; Plugin.Log.LogWarning("[Share] can't open " + d.Key + ": " + error); }
            }
        }

        sealed class Posix : IFile
        {
            [DllImport("libc", EntryPoint = "open", SetLastError = true)] static extern int c_open(string path, int flags);
            [DllImport("libc", EntryPoint = "read", SetLastError = true)] static extern IntPtr c_read(int fd, byte[] into, IntPtr count);
            [DllImport("libc", EntryPoint = "close")] static extern int c_close(int fd);
            const int NonBlock = 0x800, CloseOnExec = 0x80000, Again = 11, Interrupted = 4;
            int fd;

            public static Posix Open(string path, out string error)
            {
                int fd = c_open(path, NonBlock | CloseOnExec);
                error = fd < 0 ? "errno " + Marshal.GetLastWin32Error() : null;
                return fd < 0 ? null : new Posix { fd = fd };
            }
            public bool Read(byte[] into, out int got)
            {
                got = (int)c_read(fd, into, (IntPtr)into.Length);
                if (got > 0) return true;
                int e = got < 0 ? Marshal.GetLastWin32Error() : 0;
                got = 0;
                return e == Again || e == Interrupted;
            }
            public void Close() { c_close(fd); }
        }

        // Wine opens Linux files through \\?\unix\. One overlapped read is always waiting; each frame asks if it is done.
        sealed class Wine : IFile
        {
            [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string name);
            [DllImport("kernel32", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr h, string name);
            [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFileW(string path, uint access, uint share, IntPtr sec, uint create, uint flags, IntPtr template);
            [DllImport("kernel32", SetLastError = true)] static extern bool ReadFile(IntPtr h, IntPtr into, int count, out int got, IntPtr overlapped);
            [DllImport("kernel32", SetLastError = true)] static extern bool GetOverlappedResult(IntPtr h, IntPtr overlapped, out int got, bool wait);
            [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr CreateEventW(IntPtr sec, bool manual, bool set, string name);
            [DllImport("kernel32")] static extern bool CancelIo(IntPtr h);
            [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
            const uint GenericRead = 0x80000000, ShareAll = 7, OpenExisting = 3, Overlapped = 0x40000000;
            const int Pending = 997, Incomplete = 996, OverlappedSize = 32;
            static readonly IntPtr Invalid = new IntPtr(-1);

            public static bool Present => GetProcAddress(GetModuleHandleW("ntdll.dll"), "wine_get_version") != IntPtr.Zero;
            static string Dos(string unix) => @"\\?\unix" + unix.Replace('/', '\\');

            public static string ReadText(string path)
            {
                IntPtr h = CreateFileW(Dos(path), GenericRead, ShareAll, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
                if (h == Invalid) throw new System.IO.IOException(path + ": error " + Marshal.GetLastWin32Error());
                var text = new System.Text.StringBuilder();
                IntPtr mem = Marshal.AllocHGlobal(8192);
                try
                {
                    int got; var part = new byte[8192];
                    while (text.Length < 1 << 20 && ReadFile(h, mem, part.Length, out got, IntPtr.Zero) && got > 0)
                    {
                        Marshal.Copy(mem, part, 0, got);
                        for (int i = 0; i < got; i++) text.Append((char)part[i]);
                    }
                }
                finally { Marshal.FreeHGlobal(mem); CloseHandle(h); }
                return text.ToString();
            }

            IntPtr file, done, over, mem;
            bool waiting;

            public static Wine Open(string path, out string error)
            {
                IntPtr h = CreateFileW(Dos(path), GenericRead, ShareAll, IntPtr.Zero, OpenExisting, Overlapped, IntPtr.Zero);
                error = h == Invalid ? "error " + Marshal.GetLastWin32Error() : null;
                if (h == Invalid) return null;
                return new Wine { file = h, done = CreateEventW(IntPtr.Zero, true, false, null), over = Marshal.AllocHGlobal(OverlappedSize), mem = Marshal.AllocHGlobal(BufferSize) };
            }

            public bool Read(byte[] into, out int got)
            {
                if (!waiting)
                {
                    for (int i = 0; i < OverlappedSize; i += 8) Marshal.WriteInt64(over, i, 0L);
                    Marshal.WriteIntPtr(over, 24, done);   // OVERLAPPED.hEvent, 64-bit layout (the game is 64-bit)
                    if (!ReadFile(file, mem, BufferSize, out got, over) && Marshal.GetLastWin32Error() != Pending) { got = 0; return false; }
                    waiting = true;
                }
                if (!GetOverlappedResult(file, over, out got, false)) { got = 0; int e = Marshal.GetLastWin32Error(); if (e != Incomplete) waiting = false; return e == Incomplete; }
                waiting = false;
                if (got > 0) Marshal.Copy(mem, into, 0, got);
                return got > 0;   // 0 bytes: end of file, the pad is gone
            }

            // A read may still be waiting: Wine could write into the memory after this, so it is only freed when none is.
            public void Close()
            {
                if (waiting) CancelIo(file);
                CloseHandle(file); CloseHandle(done);
                if (!waiting) { Marshal.FreeHGlobal(over); Marshal.FreeHGlobal(mem); }
            }
        }
    }
}
