// SO-03 vehicle drop call-ins for Spec Ops (Nick 16 Dec 22:17 + 22:22 UTC, plan docs/so-03/SO-03_VEHICLE_DROPS_PLAN.md).
// Pure rules, no game types (tests/So03DropTests.cs): settings, slots, what can be dropped and how, canopy sizes, the
// spot search around the smoke, the descent profile and the co-op mailbox messages.
//
//   - Settings live in MatchSettings.Fields under the Spec Ops mode ("x:so03.*", like SO-01's "x:so01.*").
//     Player 1 = single player / the co-op host, Player 2 = the co-op guest. Up to MaxSlots vehicles each, every slot
//     used once per mission.
//   - Ground vehicles come down on parachutes (the game has none for vehicles: Reloaded's own descent, canopies built
//     from the game's soldier parachute). Helicopters are flown in by a friendly pilot bot who lands at the smoke
//     (native Squad.LandAtPosition, the exfil helicopter's recipe) and gets out. Planes, boats, turrets: not offered.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace RavenfieldController
{
    internal enum DropKind { Parachute, Helicopter, None }

    internal class So03Settings
    {
        public bool On;
        public List<string> P1 = So03DropModel.EmptySlots(), P2 = So03DropModel.EmptySlots();

        public static So03Settings From(IDictionary<string, string> f)
        {
            var s = new So03Settings();
            if (f == null) return s;
            string v;
            if (f.TryGetValue(So03DropModel.KOn, out v)) s.On = v == "1";
            if (f.TryGetValue(So03DropModel.KP1, out v)) s.P1 = So03DropModel.ParseSlots(v);
            if (f.TryGetValue(So03DropModel.KP2, out v)) s.P2 = So03DropModel.ParseSlots(v);
            return s;
        }

        public List<string> For(int player) { return player == 2 ? P2 : P1; }
        public int Count(int player) { return For(player).Count(k => k.Length > 0); }
        public override string ToString()
        {
            return (On ? "On" : "Off") + " (player 1: " + string.Join(", ", P1.Where(k => k.Length > 0).ToArray()) + "; player 2: " + string.Join(", ", P2.Where(k => k.Length > 0).ToArray()) + ")";
        }
    }

    internal static class So03DropModel
    {
        public const string KOn = "x:so03.on", KP1 = "x:so03.p1", KP2 = "x:so03.p2";
        public const int MaxSlots = 3;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ---------- timeline (Nick: "about 10 seconds later") ----------
        public const float DelaySeconds = 10f;       // smoke lands -> vehicle appears over it
        public const float DropHeight = 90f;         // above the landing spot (clear sky is checked this high)
        public const float FreeFallSpeed = 22f;      // the first seconds, before the canopies open
        public const float FreeFallSeconds = 1.2f;
        public const float CanopySpeed = 7f;         // steady descent under canopy
        public const float FlareHeight = 6f;         // slows to TouchSpeed over the last metres
        public const float TouchSpeed = 2.5f;
        public const float MaxDescentSeconds = 40f;  // safety: hand over to physics no matter what
        public const float SearchRadius = 15f;       // smoke in a bad spot: nearest good spot this far away
        public const float HeliSpawnDistance = 900f; // helicopter delivery starts this far out
        public const float HeliApproach = 300f, HeliLand = 40f;   // as the exfil helicopter
        public const float HeliTimeout = 150f;       // a pilot that never lands gives up and flies home
        public const float MaxThrowSeconds = 20f;    // smoke never seen landing: the drop is kept

        // Descent speed at a given height above the touchdown point and time since release.
        public static float Speed(float heightAbove, float sinceRelease)
        {
            if (sinceRelease < FreeFallSeconds) return FreeFallSpeed;
            if (heightAbove <= FlareHeight) return TouchSpeed + (CanopySpeed - TouchSpeed) * Math.Max(0f, heightAbove) / FlareHeight;
            return CanopySpeed;
        }

        // ---------- slots ----------
        public static List<string> EmptySlots() { return Enumerable.Repeat("", MaxSlots).ToList(); }

        public static List<string> ParseSlots(string v)
        {
            var l = EmptySlots();
            if (string.IsNullOrEmpty(v)) return l;
            var parts = v.Split('|');
            for (int i = 0; i < MaxSlots && i < parts.Length; i++) l[i] = parts[i].Trim();
            return l;
        }

        public static string EncodeSlots(IList<string> slots)
        {
            var l = EmptySlots();
            for (int i = 0; i < MaxSlots && slots != null && i < slots.Count; i++) l[i] = (slots[i] ?? "").Replace('|', '/').Trim();
            return l.All(x => x.Length == 0) ? "" : string.Join("|", l.ToArray());
        }

        // ---------- what can be dropped ----------
        // Mirrors VehicleSpawnModel's kinds (Ground, Helicopter, Plane, Boat, Turret) as names, to stay game-free.
        public static DropKind KindFor(string spawnKind, bool amphibious)
        {
            switch (spawnKind)
            {
                case "Ground": return DropKind.Parachute;
                case "Helicopter": return DropKind.Helicopter;
                case "Boat": return amphibious ? DropKind.Parachute : DropKind.None;
                default: return DropKind.None;
            }
        }

        public static string NotDroppable(string spawnKind)
        {
            switch (spawnKind)
            {
                case "Plane": return "Planes can't be dropped";
                case "Boat": return "Boats can't be dropped yet";
                case "Turret": return "Turrets can't be dropped";
                default: return null;
            }
        }

        public static string How(DropKind k) { return k == DropKind.Helicopter ? "flown in by a friendly pilot" : k == DropKind.Parachute ? "parachute drop" : "can't be dropped"; }

        // ---------- canopies: larger vehicle, larger parachute ----------
        // Footprint in metres (width, length) and mass in kg (0 = unknown). Real heavy drops use clusters; past one
        // canopy's size the drop gets 2, then 3.
        public const float MinCanopy = 7f, MaxCanopy = 22f;
        public static int Canopies(float width, float length, float mass)
        {
            float area = Math.Max(1f, width) * Math.Max(1f, length);
            int n = area >= 30f || mass >= 20000f ? 3 : area >= 18f || mass >= 8000f ? 2 : 1;
            return n;
        }
        public static float CanopyDiameter(float width, float length, int canopies)
        {
            float span = (float)Math.Sqrt(Math.Max(1f, width) * Math.Max(1f, length));
            float d = span * 2.4f / (float)Math.Sqrt(Math.Max(1, canopies));
            return Math.Max(MinCanopy, Math.Min(MaxCanopy, d));
        }
        // Canopy centres around the vehicle's top, in metres (x, z), for 1-3 canopies.
        public static List<float[]> CanopyOffsets(int canopies, float diameter)
        {
            var l = new List<float[]>();
            if (canopies <= 1) { l.Add(new[] { 0f, 0f }); return l; }
            float r = diameter * (canopies == 2 ? 0.48f : 0.56f);
            for (int i = 0; i < canopies; i++)
            {
                double a = 2 * Math.PI * i / canopies + (canopies == 2 ? Math.PI / 2 : 0);
                l.Add(new[] { (float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r) });
            }
            return l;
        }
        public static float RiserLength(float diameter, float vehicleHeight) { return Math.Max(8f, diameter * 1.15f + vehicleHeight * 0.5f); }

        // ---------- the spot ----------
        // Offsets (x, z) to try around the smoke, nearest first: the smoke itself, then rings out to SearchRadius.
        public static List<float[]> Spots(float footprintRadius)
        {
            var l = new List<float[]> { new[] { 0f, 0f } };
            float step = Math.Max(3f, Math.Min(6f, footprintRadius * 0.75f));
            for (float d = step; d <= SearchRadius + 0.01f; d += step)
            {
                int n = Math.Max(6, (int)Math.Round(2 * Math.PI * d / step));
                for (int i = 0; i < n; i++)
                {
                    double a = 2 * Math.PI * i / n;
                    l.Add(new[] { (float)(Math.Cos(a) * d), (float)(Math.Sin(a) * d) });
                }
            }
            return l;
        }

        // ---------- wheel text ----------
        public static string Label(string vehicleName) { return "Drop: " + (string.IsNullOrEmpty(vehicleName) ? "vehicle" : vehicleName); }
        public static string Detail(DropKind k) { return k == DropKind.Helicopter ? "Throw smoke: a pilot flies it in and lands there" : "Throw smoke: it comes down on a parachute ~10 s later"; }

        // Why the wheel entry is unavailable right now (null = available).
        public static string Unavailable(bool alive, bool seated, bool busy, bool coopGuestWaiting)
        {
            if (!alive) return "Deploy first";
            if (seated) return "Leave your vehicle first";
            if (busy) return "Another drop is under way";
            if (coopGuestWaiting) return "Waiting for the host";
            return null;
        }

        // ---------- co-op mailbox (RavenM CoopApi v13 key/value store) ----------
        public const string MsgConfig = "rl_so03_cfg", MsgRequest = "rl_so03_req", MsgAck = "rl_so03_ack", MsgFx = "rl_so03_fx";

        // Host -> guest at match start: on flag, the guest's slots, which of them are used.
        public static string EncodeConfig(bool on, IList<string> slots, IList<bool> used)
        {
            var u = new string[MaxSlots];
            for (int i = 0; i < MaxSlots; i++) u[i] = used != null && i < used.Count && used[i] ? "1" : "0";
            return (on ? "1" : "0") + ";" + EncodeSlots(slots) + ";" + string.Join(",", u);
        }
        public static bool TryDecodeConfig(string s, out bool on, out List<string> slots, out List<bool> used)
        {
            on = false; slots = EmptySlots(); used = Enumerable.Repeat(false, MaxSlots).ToList();
            if (string.IsNullOrEmpty(s)) return false;
            var p = s.Split(';');
            if (p.Length != 3) return false;
            on = p[0] == "1";
            slots = ParseSlots(p[1]);
            var u = p[2].Split(',');
            for (int i = 0; i < MaxSlots && i < u.Length; i++) used[i] = u[i] == "1";
            return true;
        }

        // Guest -> host: "smoke landed here, drop my slot N".
        public class Request
        {
            public int Seq, Slot; public float X, Y, Z;
            public string Encode() { return Seq.ToString(Inv) + ";" + Slot.ToString(Inv) + ";" + X.ToString("0.##", Inv) + ";" + Y.ToString("0.##", Inv) + ";" + Z.ToString("0.##", Inv); }
            public static bool TryDecode(string s, out Request r)
            {
                r = null;
                if (string.IsNullOrEmpty(s)) return false;
                var p = s.Split(';');
                if (p.Length != 5) return false;
                int seq, slot; float x, y, z;
                if (!int.TryParse(p[0], NumberStyles.Integer, Inv, out seq) || !int.TryParse(p[1], NumberStyles.Integer, Inv, out slot)) return false;
                if (!float.TryParse(p[2], NumberStyles.Float, Inv, out x) || !float.TryParse(p[3], NumberStyles.Float, Inv, out y) || !float.TryParse(p[4], NumberStyles.Float, Inv, out z)) return false;
                if (seq <= 0 || slot < 0 || slot >= MaxSlots) return false;
                r = new Request { Seq = seq, Slot = slot, X = x, Y = y, Z = z };
                return true;
            }
        }

        // Host -> guest: the answer to request Seq ("" reason = accepted).
        public static string EncodeAck(int seq, string reason) { return seq.ToString(Inv) + ";" + (reason ?? "").Replace(';', ','); }
        public static bool TryDecodeAck(string s, out int seq, out string reason)
        {
            seq = 0; reason = "";
            if (string.IsNullOrEmpty(s)) return false;
            int i = s.IndexOf(';');
            if (i <= 0 || !int.TryParse(s.Substring(0, i), NumberStyles.Integer, Inv, out seq)) return false;
            reason = s.Substring(i + 1);
            return true;
        }
        public static bool IsNew(int last, int seq) { return seq > last; }

        // Host -> guest: vehicles descending under canopies right now (RavenM vehicle id, canopies, diameter, riser
        // length, vehicle top height above its pivot), so the guest draws the same parachutes.
        public class Fx { public int Vehicle, Canopies; public float Diameter, Riser, Top; }
        public static string EncodeFx(IEnumerable<Fx> list)
        {
            return string.Join(",", list.Select(f => f.Vehicle.ToString(Inv) + ":" + f.Canopies.ToString(Inv) + ":" + f.Diameter.ToString("0.#", Inv) + ":" + f.Riser.ToString("0.#", Inv) + ":" + f.Top.ToString("0.#", Inv)).ToArray());
        }
        public static List<Fx> DecodeFx(string s)
        {
            var l = new List<Fx>();
            if (string.IsNullOrEmpty(s)) return l;
            foreach (var part in s.Split(','))
            {
                var p = part.Split(':');
                if (p.Length != 5) continue;
                int id, n; float d, r, t;
                if (!int.TryParse(p[0], NumberStyles.Integer, Inv, out id) || !int.TryParse(p[1], NumberStyles.Integer, Inv, out n)) continue;
                if (!float.TryParse(p[2], NumberStyles.Float, Inv, out d) || !float.TryParse(p[3], NumberStyles.Float, Inv, out r) || !float.TryParse(p[4], NumberStyles.Float, Inv, out t)) continue;
                l.Add(new Fx { Vehicle = id, Canopies = Math.Max(1, Math.Min(3, n)), Diameter = d, Riser = r, Top = t });
            }
            return l;
        }
    }

    // Signal smoke (Nick, 27 Dec): a call-in is marked by a tall, narrow column of colored smoke that rises like a
    // chimney and can be seen from far away, instead of the grey cloud of a smoke grenade. One color per kind of request,
    // the same colors as the enemy's support flares (SO-06): yellow = vehicle, green = paratroopers, purple = air support.
    // Smoke meant to hide the squad (fire support smoke) is not touched.
    public enum SignalKind { Vehicle, Paras, Air }

    public static class SignalSmokeModel
    {
        // In-world effect colors, not UI: the design tokens hold no smoke colors (SO-06 flare colors reused).
        public static float[] Color(SignalKind k)
        {
            return k == SignalKind.Paras ? new[] { 0.30f, 0.85f, 0.30f } : k == SignalKind.Air ? new[] { 0.62f, 0.32f, 0.92f } : new[] { 1.00f, 0.82f, 0.15f };
        }
        public static string ColorName(SignalKind k) { return k == SignalKind.Paras ? "green" : k == SignalKind.Air ? "purple" : "yellow"; }

        // Column shape. Each puff rises at RiseSpeed for Lifetime seconds (no gravity, no drag), so the column stands
        // about Height tall; it widens from StartSize to StartSize * Spread at the top and leans a little with the wind.
        public const float RiseMin = 4.2f, RiseMax = 5.0f;     // m/s
        public const float Lifetime = 13f;                     // s per puff
        public const float StartSize = 1.6f, Spread = 3.2f;    // m, and how much wider at the top
        public const float Rate = 16f;                         // puffs per second
        public const float ConeAngle = 3f, BaseRadius = 0.35f; // degrees, m: narrow like a chimney
        public const float Wind = 0.45f;                       // m/s sideways drift
        public static float Height { get { return (RiseMin + RiseMax) * 0.5f * Lifetime; } }
        public static float TopWidth { get { return StartSize * Spread + 2f * Height * (float)Math.Tan(ConeAngle * Math.PI / 180.0) + 2f * Wind * Lifetime * 0.25f; } }
        public static int MaxParticles { get { return (int)Math.Ceiling(Rate * Lifetime * 1.25f); } }

        // Alpha over each puff's life: fades in fast, thins out towards the top.
        public static readonly float[][] AlphaKeys = { new[] { 0f, 0f }, new[] { 0.05f, 0.95f }, new[] { 0.6f, 0.75f }, new[] { 1f, 0f } };
        public const float TopLighten = 0.35f;                 // the color pales this much towards white at the top

        // How long a column keeps smoking: until the help arrives plus a little, never forever.
        public const float AfterArrival = 20f, MinSeconds = 30f, MaxSeconds = 120f;
        public static float Seconds(float untilArrival) { return Math.Max(MinSeconds, Math.Min(MaxSeconds, untilArrival + AfterArrival)); }
        public const float ParasSeconds = 45f, AirSeconds = 60f, VehicleCap = MaxSeconds;
        public static float Fade { get { return Lifetime + 1f; } }  // after the last puff, before the object goes

        public static float[] Lighten(float[] c, float t) { return new[] { c[0] + (1f - c[0]) * t, c[1] + (1f - c[1]) * t, c[2] + (1f - c[2]) * t }; }
    }
}
