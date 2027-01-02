// The controller's Share button and the folder its pictures go to, without Unity (tests/ShareTests.cs).
// Reading the button: ShareButton.cs. Taking the picture: RefPictures.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace RavenfieldController
{
    internal static class ShareModel
    {
        public const int EventSize = 24;              // struct input_event on 64-bit Linux: 16 bytes time, type, code, value
        const int EvKey = 1, KeyF12 = 88, KeyRecord = 167, BtnGamepad = 304;

        // /proc/bus/input/devices -> the eventN names that can report a controller's Share button, and the key code it uses.
        // The Linux drivers xpad, xone and hid-generic report Share as KEY_RECORD on the pad itself; xpadneo as F12 on a
        // small keyboard with the pad's name. Real keyboards are left out: they have neither pad buttons nor that name.
        public static List<KeyValuePair<string, int>> Devices(string text)
        {
            var found = new List<KeyValuePair<string, int>>();
            foreach (var block in Regex.Split((text ?? "").Replace("\r", ""), "\n\n+"))
            {
                string node = Regex.Match(block, @"^H: Handlers=.*?\b(event[0-9]+)\b", RegexOptions.Multiline).Groups[1].Value;
                string bits = Regex.Match(block, @"^B: KEY=(.*)$", RegexOptions.Multiline).Groups[1].Value;
                if (node == "" || bits == "") continue;
                string name = Regex.Match(block, "^N: Name=\"(.*)\"", RegexOptions.Multiline).Groups[1].Value;
                bool pad = HasKey(bits, BtnGamepad);
                if (pad && HasKey(bits, KeyRecord)) found.Add(new KeyValuePair<string, int>(node, KeyRecord));
                else if (!pad && name.IndexOf("xbox", StringComparison.OrdinalIgnoreCase) >= 0 && HasKey(bits, KeyF12)) found.Add(new KeyValuePair<string, int>(node, KeyF12));
            }
            return found;
        }

        // The kernel prints the key bits as 64-bit hex words, highest first, without leading zeros.
        public static bool HasKey(string bits, int code)
        {
            var words = bits.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int i = words.Length - 1 - code / 64;
            ulong w;
            return i >= 0 && ulong.TryParse(words[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out w) && (w >> (code % 64) & 1) != 0;
        }

        // Follows the key through these events (1 = pressed, 0 = released, 2 = repeat). down: its state after them.
        // True if it was down at any time, so a press shorter than a frame still counts.
        public static bool Follow(byte[] data, int length, int code, ref bool down)
        {
            bool any = down;
            for (int o = 0; o + EventSize <= length; o += EventSize)
                if (BitConverter.ToUInt16(data, o + 16) == EvKey && BitConverter.ToUInt16(data, o + 18) == code) { down = BitConverter.ToInt32(data, o + 20) != 0; any |= down; }
            return any;
        }

        // The folders of other builds. Only names that are version numbers, so nothing else in there is ever touched.
        public static List<string> OldBuilds(IEnumerable<string> folders, string version) =>
            folders.Where(f => f != version && Regex.IsMatch(f, @"^[0-9]+(\.[0-9]+)+$")).ToList();

        // "0102-113005-003-mountain_base-Apache.png": sorts by time and says what it shows.
        public static string FileName(DateTime now, int number, string ending, params string[] what)
        {
            var parts = what.Select(w => Regex.Replace(w ?? "", "[^A-Za-z0-9]+", "_").Trim('_')).Where(w => w != "").Select(w => w.Length > 40 ? w.Substring(0, 40) : w);
            return string.Join("-", new[] { now.ToString("MMdd-HHmmss", CultureInfo.InvariantCulture), number.ToString("000") }.Concat(parts).ToArray()) + ending;
        }
    }
}
