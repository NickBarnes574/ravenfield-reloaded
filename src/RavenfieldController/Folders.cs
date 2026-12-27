// Opens a folder in the player's own file manager: Explorer, Finder, or the Linux desktop's, also when the
// Windows build runs under Proton (Application.OpenURL would open Wine's own file browser there).
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Folders
    {
        // Only Wine's kernel32 has this one.
        [DllImport("kernel32", CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr wine_get_unix_file_name(string path);

        static string WinePath(string path)
        {
            try
            {
                var p = wine_get_unix_file_name(path);
                if (p == IntPtr.Zero) return null;
                int n = 0; while (Marshal.ReadByte(p, n) != 0) n++;
                var b = new byte[n]; Marshal.Copy(p, b, 0, n);
                return Encoding.UTF8.GetString(b);   // the few bytes Wine allocated are left: one per click
            }
            catch (EntryPointNotFoundException) { return null; }   // real Windows
        }

        public static void Open(string dir, string what)
        {
            try
            {
                Directory.CreateDirectory(dir);
                var host = FolderHost.Linux; string path = dir;
                if (Application.platform == RuntimePlatform.OSXPlayer) host = FolderHost.Mac;
                else if (Application.platform == RuntimePlatform.WindowsPlayer)
                {
                    string unix = WinePath(dir);
                    host = unix != null ? FolderHost.Wine : FolderHost.Windows;
                    if (unix != null) path = unix;
                }
                var cmd = FolderModel.Command(host, path);
                Plugin.Log.LogInfo("[Folder] " + host + ": " + path);
                using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(cmd[0], cmd[1]) { UseShellExecute = false, CreateNoWindow = true })) { }
                Toast.Show("Opening " + what + "  ·  it may open behind the game");
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Folder] " + dir + ": " + e.Message); Toast.Show("Could not open " + what + "  ·  " + dir); }
        }
    }
}
