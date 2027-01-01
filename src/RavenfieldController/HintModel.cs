// First-time control hints (Nick, 27 Dec: "a short prompt the first time you can use something"): what they say, and when
// one may show. Unity-free (tests/HintTests.cs); ControlHints reads the game and draws the card.
//   - One hint at a time, each once ever. Using the control yourself first counts too: that hint never shows.
//   - A hint starts only after a quiet moment, never in a fight and never over a menu, a wheel or another prompt.
//   - A fight or a menu takes it away at once. Seen for less than CountsAfter, it comes back another time.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    // In order of urgency: the first one that can be used right now goes first. The names are what the file stores.
    internal enum Hint { Revive, BeaconBack, SquadWheel, Vehicles, Beacon, Pda, Support, Drones, Mortar, Switch, Launcher, GunWheel, Silencers, ScopeZoom, TopDirect, SetOff }

    internal sealed class HintText
    {
        public string Title, Pad, Keys;          // the line under it, per device ({0} = the beacon's range)
        public string Line(bool keyboard) { return keyboard ? Keys ?? Pad : Pad; }
    }

    internal static class HintModel
    {
        public const float Quiet = 8f;           // this long without a fight, a menu or another prompt (past the vehicle button hints)
        public const float Gap = 45f;            // from one hint to the next
        public const float Shows = 9f, CountsAfter = 3f, Fade = 0.25f;
        public const float FarFromBeacon = 0.6f; // part of its range

        public static readonly Hint[] All = (Hint[])Enum.GetValues(typeof(Hint));

        public static HintText Text(Hint h)
        {
            switch (h)
            {
                case Hint.Revive: return new HintText { Title = "Revive a wounded soldier", Pad = "Stand next to them and hold until it's done. Each soldier can be revived once" };
                case Hint.BeaconBack: return new HintText { Title = "Pick up the beacon", Pad = "Go back to it before you move on. The PDA and fire support only reach {0} m around it" };
                case Hint.SquadWheel: return new HintText { Title = "Squad wheel", Pad = "Point with the right stick and let go to choose. Let go in the middle to cancel", Keys = "Point with the mouse and let go to choose. Let go in the middle to cancel" };
                case Hint.Vehicles: return new HintText { Title = "Squad and vehicles", Pad = "Choose Vehicles on the squad wheel to say who gets in or out" };
                case Hint.Beacon: return new HintText { Title = "Set up the beacon", Pad = "The PDA and fire support only work within {0} m of it" };
                case Hint.Pda: return new HintText { Title = "Open the PDA", Pad = "See the area from above, plan orders and call in support" };
                case Hint.Support: return new HintText { Title = "Call in support", Pad = "Raise the binoculars and aim at the spot, then open the squad wheel" };
                case Hint.Drones: return new HintText { Title = "Launch a drone", Pad = "Choose Drones on the squad wheel" };
                case Hint.Mortar: return new HintText { Title = "Set up the mortar", Pad = "On the squad wheel under Support. Then stand next to it and press Use to aim" };
                case Hint.Switch: return new HintText { Title = "Switch soldier", Pad = "Pick a squadmate and play on as them" };
                case Hint.Launcher: return new HintText { Title = "Use the second weapon", Pad = "Tap twice quickly for the launcher, once to go back to the rifle", Keys = "Press again to go back to the rifle" };
                case Hint.GunWheel: return new HintText { Title = "Light and laser", Pad = "Tap for the light, hold for the wheel with light, laser, fire mode and silencers" };
                case Hint.ScopeZoom: return new HintText { Title = "Zoom in and out", Pad = "One step per press, hold to keep going", Keys = "Turn the mouse wheel while you look through the scope" };      // shows while you aim
                case Hint.TopDirect: return new HintText { Title = "Top or direct attack", Pad = "Top drops on the roof, direct flies straight. Hold the sight on a vehicle until it locks" };      // while you look through the Javelin's sight
                case Hint.SetOff: return new HintText { Title = "Set off your charges", Pad = "Hold aim to raise the firing device, then press fire. All of this kind go off at once" };      // while you hold it and one is out there
                default: return new HintText { Title = "Silencers", Pad = "On the squad wheel, under More. For you and your whole squad", Keys = "For you and your whole squad. Press again to take them off" };
            }
        }

        // Prompt spec (PromptModel): "pad|key". The keys are the player's own bindings; "None" = no key, so no hint on a keyboard.
        // legacyHoldMap: hold D-pad up opens deployment there, so the pad has no soldier wheel.
        public static string Spec(Hint h, bool legacyHoldMap, string use, string wheel, string pda, string binoculars, string soldiers, string silencers, string fireMode = "None", string gun = "None", string aim = "None")
        {
            switch (h)
            {
                case Hint.Revive: return "hold:X|hold:" + use;
                case Hint.BeaconBack: case Hint.Beacon: return "hold:DRight|hold:" + pda;
                case Hint.Pda: return "DRight|" + pda;
                case Hint.Support: return "DDown|" + binoculars;
                case Hint.Switch: return (legacyHoldMap ? "" : "hold:DUp") + "|hold:" + soldiers;
                case Hint.Launcher: return "DUp|" + fireMode;
                case Hint.GunWheel: return "DLeft|" + gun;
                case Hint.ScopeZoom: return "DUp DDown|Wheel";
                case Hint.TopDirect: return "DLeft|" + gun;
                case Hint.SetOff: return "LT+RT|" + aim;
                case Hint.Silencers: return "hold:LB|" + silencers;
                default: return "hold:LB|hold:" + wheel;
            }
        }
    }

    // Which hint is up. Step once a frame.
    internal sealed class HintPlan
    {
        readonly HashSet<string> seen;           // by name, so a file from another version keeps its lines
        float quietSince = -1f, nextAt, upAt; bool rest;

        public HintPlan(IEnumerable<string> done) { seen = new HashSet<string>((done ?? new string[0]).Select(s => s.Trim()).Where(s => s.Length > 0)); }

        public Hint? Up { get; private set; }
        public bool Changed;                     // seen changed: write it down, then clear this
        public IEnumerable<string> Lines { get { return seen.OrderBy(s => s, StringComparer.Ordinal); } }
        public int Count { get { return HintModel.All.Count(Seen); } }
        public bool Seen(Hint h) { return seen.Contains(h.ToString()); }

        void Mark(Hint h) { if (seen.Add(h.ToString())) Changed = true; }

        // The player did it.
        public void Used(Hint h) { Mark(h); if (Up == h) { Up = null; rest = true; } }

        public void Forget() { if (seen.Count > 0) Changed = true; seen.Clear(); Up = null; quietSince = -1f; nextAt = 0f; }

        // calm: nothing going on, a hint may start. hide: it has to go now (a fight, a menu, a wheel, a hold prompt in its place).
        // can: this control works right now. It is only asked when the answer matters.
        public void Step(float now, bool calm, bool hide, Func<Hint, bool> can)
        {
            if (!calm || hide) quietSince = -1f; else if (quietSince < 0f) quietSince = now;
            if (rest) { rest = false; nextAt = now + HintModel.Gap; }
            if (Up != null)
            {
                float t = now - upAt;
                if (t < HintModel.Shows && !hide && can(Up.Value)) return;
                if (t >= HintModel.CountsAfter) Mark(Up.Value);
                Up = null; nextAt = now + HintModel.Gap;
                return;
            }
            if (quietSince < 0f || now - quietSince < HintModel.Quiet || now < nextAt) return;
            foreach (var h in HintModel.All)
                if (!Seen(h) && can(h)) { Up = h; upAt = now; return; }
        }

        public float Alpha(float now)
        {
            if (Up == null) return 0f;
            float t = now - upAt, a = Math.Min(t, HintModel.Shows - t) / HintModel.Fade;
            return a < 0f ? 0f : a > 1f ? 1f : a;
        }
    }
}
