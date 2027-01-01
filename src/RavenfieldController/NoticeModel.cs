// What a notification says and how long it stays, without Unity (tests/NoticeTests.cs). Drawing: Notifications.cs.
// Every short event message goes through here: Toast.Show texts, controller connected / disconnected, and the game's
// own overlay text ("EAGLE CAPTURED MILL").
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace RavenfieldController
{
    internal enum NoticeTone { Neutral, Good, Warning, Bad }

    // One message. Key: a newer message with the same key replaces this one in place instead of stacking under it.
    internal class Notice
    {
        public string Title = "", Detail = "", Icon = IconId.Info, Key = "";
        public NoticeTone Tone;
    }

    internal static class NoticeModel
    {
        public const int MaxShown = 3;
        const int MaxTitle = 40;               // a longer first part is a sentence, not a title
        public const string GameKey = "game", ControllerKey = "controller";

        // "Squad: Follow me" -> Squad / Follow me. "Route is full" -> one line.
        public static Notice Parse(string text)
        {
            string t = Clean(text);
            string title = t, detail = "";
            foreach (var sep in new[] { "  ·  ", "\n", ": ", ". " })
            {
                int i = t.IndexOf(sep, StringComparison.Ordinal);
                if (i <= 0 || i > MaxTitle || i + sep.Length >= t.Length) continue;
                title = t.Substring(0, i); detail = Capital(t.Substring(i + sep.Length).Trim().Replace("\n", " "));
                break;
            }
            title = Capital(title.Trim().Replace("\n", " "));
            var n = new Notice { Title = title, Detail = detail, Tone = ToneOf(t) };
            string topic = TopicIcon(t);
            n.Icon = topic ?? IconOf(n.Tone);
            // Counters ("Waypoint 2") and switches (favorite on/off, fire mode) replace their last message.
            n.Key = topic == IconId.Star || topic == IconId.Crosshair ? topic : Regex.Replace(title, "[0-9]+", "#");
            return n;
        }

        // The game's overlay text: all capitals, one at a time.
        public static Notice FromGame(string text)
        {
            var n = Parse(SentenceCase(Clean(text)));
            n.Key = GameKey;
            // Good or bad depends on whose side it is, which the text doesn't say: neutral.
            n.Tone = NoticeTone.Neutral;
            n.Icon = Regex.IsMatch(n.Title, "captured|battalion|dominating", RegexOptions.IgnoreCase) ? IconId.Flag : TopicIcon(n.Title) ?? IconId.Info;
            return n;
        }

        // profile: null = nothing to say about settings, else whether this controller has its own.
        public static Notice Controller(bool connected, string name, bool? ownSettings)
        {
            return new Notice
            {
                Title = connected ? "Controller connected" : "Controller disconnected",
                Detail = connected ? Pretty(name) + (ownSettings == null ? "" : ownSettings.Value ? ", its own settings" : ", shared settings") : "Keyboard and mouse are active",
                Icon = IconId.Gamepad2, Key = ControllerKey, Tone = connected ? NoticeTone.Good : NoticeTone.Warning,
            };
        }

        public static string Pretty(string pad) => string.IsNullOrEmpty(pad) ? "Controller" : pad.Replace('_', ' ').Trim();

        // Long enough to read, never shorter than what the caller asked for.
        public static float Seconds(Notice n, float asked) => Math.Max(asked, Math.Min(7f, 1.6f + 0.035f * (n.Title.Length + n.Detail.Length)));

        static string Clean(string t) => Regex.Replace(t ?? "", "</?(color|size|b|i|material)(=[^>]*)?>", "").Replace("\r", "").Trim();
        static string Capital(string s) => s.Length > 0 && char.IsLower(s[0]) ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;

        // The words the game shouts. Any other all-capitals word is a name (a team, a flag, a weapon): capital first letter.
        static readonly HashSet<string> Common = new HashSet<string>(("A AN AND ANOMALIES ANOMALY ARE ARRIVED BATTALION CAPTURED COMPLETED DOMINATING ENEMY FIND FOR FOUND HAS HAVE IN INCOMING INVESTIGATE IS "
            + "LOST MAP MORE OF POINTS PREPARE REINFORCEMENTS SCORE TAKES COMMAND TAPE THAN THE TO USE WAS WAVE WIN YOU YOUR").Split(' '));

        public static string SentenceCase(string t)
        {
            bool first = true;
            return Regex.Replace(t, @"[\p{L}']+", m =>
            {
                string w = m.Value; bool start = first; first = false;
                if (w != w.ToUpperInvariant()) return w;                          // already mixed: a map's own name
                if (Common.Contains(w)) return start ? w.Substring(0, 1) + w.Substring(1).ToLowerInvariant() : w.ToLowerInvariant();
                return w.Length < 4 ? w : w.Substring(0, 1) + w.Substring(1).ToLowerInvariant();   // short ones are codes (HQ, RED, UAV)
            });
        }

        static bool Has(string t, string words) => Regex.IsMatch(t, @"\b(" + words + ")", RegexOptions.IgnoreCase);

        static NoticeTone ToneOf(string t)
        {
            if (Has(t, "failed|failure|killed|lost|couldn't|partly saved")) return NoticeTone.Bad;
            if (Has(t, "can't|cannot|not |no |nobody|nothing|isn't|gone|unavailable|full\\b|only$|first$|already|down\\b|off:|discarded|need")) return NoticeTone.Warning;
            if (Has(t, "saved|ready|added|applied|restored|online|connected|completed|updated|replaced|recovered|repaired|finished")) return NoticeTone.Good;
            return NoticeTone.Neutral;
        }

        static string IconOf(NoticeTone t) => t == NoticeTone.Good ? IconId.CheckCircle : t == NoticeTone.Neutral ? IconId.Info : IconId.AlertTriangle;

        // What the message is about, by its words (first match wins); null = nothing in particular.
        static readonly string[][] Topics =
        {
            new[] { "favorites", IconId.Star },
            new[] { "semi-auto|full auto|round burst", IconId.Crosshair },
            new[] { "squad\\b|squad:|you are |you have |you carry", IconId.Users },
            new[] { "controller", IconId.Gamepad2 },
            new[] { "grenade|mortar|bomb|shells|launcher", IconId.Bomb },
            new[] { "drone", IconId.Drone },
            new[] { "strike|missile|reward", IconId.Rocket },
            new[] { "waypoint|route|landing zone|beacon", IconId.MapPin },
            new[] { "vehicle|seat|jeep|spawned", IconId.Car },
        };

        static string TopicIcon(string t)
        {
            foreach (var x in Topics) if (Has(t, x[0])) return x[1];
            return null;
        }
    }

    // The messages on screen, oldest first. Times are unscaled seconds.
    internal class NoticeQueue
    {
        internal class Item
        {
            public Notice Notice;
            public float Born, Until;
            public bool Held;             // came while the screen was covered: its time starts when it can be seen
            public float Offset = -1f;    // drawing: how far above the bottom slot (Notifications.cs)
        }

        public const float InSeconds = Tokens.Motion.TransitionMs * 1.5f / 1000f, OutSeconds = Tokens.Motion.TransitionMs * 1.5f / 1000f;
        public readonly List<Item> Items = new List<Item>();

        public void Add(Notice n, float asked, float now, bool covered)
        {
            float until = now + NoticeModel.Seconds(n, asked);
            foreach (var i in Items)
                if (i.Notice.Key == n.Key && now < i.Until - OutSeconds)
                {
                    i.Notice = n; i.Until = until; i.Held |= covered;      // in place, without sliding in again
                    return;
                }
            Items.Add(new Item { Notice = n, Born = now, Until = until, Held = covered });
            // Too many: the oldest leave now.
            int live = 0;
            for (int k = Items.Count - 1; k >= 0; k--)
                if (now < Items[k].Until - OutSeconds && ++live > NoticeModel.MaxShown) Items[k].Until = now + OutSeconds;
        }

        float last = -1f;
        public void Step(float now, bool covered)
        {
            float dt = last < 0f ? 0f : Math.Max(0f, now - last);
            last = now;
            foreach (var i in Items)
                if (i.Held)
                {
                    if (covered) { float d = Math.Min(dt, now - i.Born); i.Born += d; i.Until += d; }
                    else i.Held = false;
                }
            Items.RemoveAll(i => now >= i.Until);
        }

        // 0..1, eased: how much of the message is there.
        public static float Presence(Item i, float now)
        {
            float a = Clamp((now - i.Born) / InSeconds), b = Clamp((i.Until - now) / OutSeconds);
            float e = 1f - (1f - a) * (1f - a) * (1f - a);
            return Math.Min(e, b);
        }

        static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
