// The PDA beacon in the game: a small relay on a tripod that you set up and pick up again. Rules: BeaconModel (tested).
// Only in play when the PDA is on (Pda.Configured); with the PDA off, fire support by binoculars works as it did.
// Log: BepInEx/pda/.
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;
using M = RavenfieldController.BeaconModel;

namespace RavenfieldController
{
    internal static class Beacon
    {
        const int Level = 4194305;        // level geometry + terrain (as SquadTactics)

        static object match; static GameObject go; static Renderer lamp; static float upAt; static bool told; static float range;
        static bool yours;                // you picked it up, so you have it, whichever soldier you play from then on
        static readonly BeaconGrab grab = new BeaconGrab(); static bool atHand;
        static readonly FieldInfo hoverSeat = AccessTools.Field(typeof(FpsActorController), "useRayHoverSeat");

        internal static BeaconState State { get { return go == null ? BeaconState.Carried : Time.time - upAt < M.LinkSeconds ? BeaconState.Linking : BeaconState.Online; } }
        internal static bool Placed { get { return go != null; } }
        internal static Vector3 At { get { return go != null ? go.transform.position : Vector3.zero; } }
        internal static float Range { get { if (range <= 0f) range = M.Range(MapHalf()); return range; } }
        internal static float MapHalf()
        {
            var c = MinimapCamera.instance != null ? MinimapCamera.instance.camera : null;
            var b = new Bounds(); int n = 0;
            foreach (var s in ActorManager.instance.spawnPoints) if (s != null) { if (n++ == 0) b = new Bounds(s.transform.position, Vector3.zero); else b.Encapsulate(s.transform.position); }
            float flags = Mathf.Max(b.extents.x, b.extents.z);
            return c == null ? M.MapHalf(0f, 0f, 0f, flags) : M.MapHalf(c.orthographic ? c.orthographicSize : 0f, n > 0 ? c.transform.position.y - b.center.y : 0f, c.fieldOfView, flags);
        }
        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        static float Away(Vector3 p) { return go != null ? Flat(p, At) : 0f; }
        internal static float Distance { get { return LocalPlayer.actor != null ? Away(LocalPlayer.actor.Position()) : 0f; } }     // from you, 0 = not set up
        internal static bool InRange(Vector3 p) { return go != null && Away(p) <= Range; }

        internal static string Button { get { return UiInput.UsingPad ? "hold D-pad right" : "hold " + Pda.Key; } }

        // Why the PDA can't be used where you stand / why a call can't land there.
        internal static bool OutOfReach { get { return State == BeaconState.Online && Away(LocalPlayer.actor.Position()) > Range; } }
        internal static string Block() { return M.Block(State, Away(LocalPlayer.actor.Position()), Range, Button); }
        internal static string Reach(bool hasAt, Vector3 at) { return Pda.Offered ? M.Reach(State, hasAt, Away(at), Range) : null; }

        // Every frame (Pda.Tick).
        internal static void Tick()
        {
            var now = GameModeBase.activeGameMode as SpecOpsMode;
            if (!ReferenceEquals(now, match)) { match = now; range = 0f; yours = false; Remove(); }      // not ==: the old mode is a destroyed object by now
            if (now == null) { atHand = false; return; }          // in the menus the game's buttons may not exist yet (540 warnings in Nick's log, 27 Dec)
            atHand = AtHand();
            if (grab.Update(atHand, SteelInput.GetButton(KB.Use))) { Use(); atHand = false; }
            if (go == null) return;
            bool on = State == BeaconState.Online;
            if (lamp != null) lamp.material.color = Mathf.Repeat(Time.time, on ? 1.6f : 0.4f) < (on ? 0.8f : 0.2f) ? (on ? Theme.Success : Theme.Accent) : Theme.Background;
            if (on && !told) { told = true; Toast.Show("Beacon online: PDA and fire support reach " + Range.ToString("0") + " m from it", 3.5f); FireSupport.Log("beacon online"); }
        }

        // The control prompt's words (Hud), null = Use does something else here. Nick, 27 Dec: he went back to the beacon and held X,
        // which did nothing; only D-pad right picked it up.
        internal static string Prompt { get { return atHand ? "Pick up the beacon" : null; } }

        // A seat you look at, a soldier to revive and the game's own prompt come first.
        static bool AtHand()
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (go == null || !Pda.Offered || a == null || a.dead || c == null || a.IsSeated() || !c.inputEnabled || !Wheels.CanOpen() || Plugin.WheelOpen || Kit.AnyOpen || MenuNav.MenuMode || GameManager.IsPaused()) return false;
            if (Revive.Prompt != null || hoverSeat.GetValue(c) as Seat != null || KeyboardGlyphGenerator.instance != null && !KeyboardGlyphGenerator.IsHidden()) return false;
            var cam = c.fpCamera.transform; var feet = a.Position();
            return M.AtHand(Flat(At, feet), At.y - feet.y, Vector3.Angle(cam.forward, At + Vector3.up * 0.5f - cam.position)) && Why() == null;
        }

        static void Remove() { if (go != null) Object.Destroy(go); go = null; lamp = null; }

        static float Carrier(out string name)
        {
            var op = SquadRoles.Holder(SquadJob.Radio); name = op != null ? op.name : "";
            return yours || op == null || op == LocalPlayer.actor ? 0f : Vector3.Distance(op.Position(), LocalPlayer.actor.Position());
        }

        // Why holding the button would do nothing, null = it sets it up or picks it up.
        internal static string Why()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return "Deploy first";
            if (a.IsSeated()) return "Get out first";
            if (SquadSwitch.Awkward(a)) return "Not right now";
            string radio = go == null ? SquadRoles.Block(SquadJob.Radio) : null;
            if (radio != null) return radio;
            string name; float carrier = Carrier(out name), away = go != null ? Vector3.Distance(At, a.Position()) : 0f;
            switch (M.Act(State, carrier, away))
            {
                case BeaconAct.OperatorFar: return name + " has the beacon and is " + carrier.ToString("0") + " m away";
                case BeaconAct.TooFar: return "The beacon is " + away.ToString("0") + " m away. Go there to pick it up";
                default: return null;
            }
        }

        internal static void Use()
        {
            string why = Why();
            if (why != null) { Toast.Show(why, 3f); FireSupport.Log("beacon button: " + why); return; }
            if (go != null)
            {
                Remove(); yours = true; ControlHints.Used(Hint.BeaconBack); FireSupport.Log("beacon picked up by " + LocalPlayer.actor.name);
                Toast.Show("Beacon picked up"); Plugin.Rumble(0.15f, 0.05f, 40);
                return;
            }
            Vector3 p;
            if (!Spot(out p)) { Toast.Show("No room for the beacon here", 2.5f); return; }
            Build(p); upAt = Time.time; told = false; ControlHints.Used(Hint.Beacon);
            FireSupport.Log("beacon set up at " + p.ToString("F0") + ", range " + Range.ToString("0") + " m");
            Toast.Show("Beacon set up, linking"); Plugin.Rumble(0.25f, 0.1f, 60);
        }

        // On the ground an arm's length in front of you, closer when there is a wall.
        static bool Spot(out Vector3 p)
        {
            var a = LocalPlayer.actor; var f = LocalPlayer.controller.FacingDirection(); f.y = 0f; f = f.sqrMagnitude < 0.01f ? a.transform.forward : f.normalized;
            var chest = a.Position() + Vector3.up; RaycastHit h; float reach = 1.1f;
            if (Physics.Raycast(chest, f, out h, reach + 0.3f, Level, QueryTriggerInteraction.Ignore)) reach = Mathf.Max(0f, h.distance - 0.3f);
            bool ok = Physics.Raycast(chest + f * reach, Vector3.down, out h, 2.5f, Level, QueryTriggerInteraction.Ignore);
            p = ok ? h.point : Vector3.zero;
            return ok;
        }

        // About knee high, from Unity's own shapes in the dark tokens. Nothing bumps into it.
        static void Build(Vector3 at)
        {
            go = new GameObject("Reloaded PDA beacon"); go.transform.position = at;
            for (int i = 0; i < 3; i++)
            {
                var turn = Quaternion.Euler(0f, i * 120f, 0f);
                Part(PrimitiveType.Cylinder, turn * new Vector3(0f, 0.2f, 0.11f), new Vector3(0.025f, 0.22f, 0.025f), Theme.Interactive, turn * Quaternion.Euler(-28f, 0f, 0f));
            }
            Part(PrimitiveType.Cube, new Vector3(0f, 0.47f, 0f), new Vector3(0.24f, 0.16f, 0.16f), Theme.Surface, Quaternion.identity);
            Part(PrimitiveType.Cylinder, new Vector3(0.08f, 0.8f, 0f), new Vector3(0.012f, 0.26f, 0.012f), Theme.Background, Quaternion.identity);
            Part(PrimitiveType.Cylinder, new Vector3(-0.05f, 0.6f, 0f), new Vector3(0.13f, 0.045f, 0.13f), Theme.Interactive, Quaternion.identity);
            lamp = Part(PrimitiveType.Sphere, new Vector3(0.08f, 1.07f, 0f), Vector3.one * 0.04f, Theme.Accent, Quaternion.identity);
        }

        static Renderer Part(PrimitiveType t, Vector3 at, Vector3 size, Color c, Quaternion turn)
        {
            var g = GameObject.CreatePrimitive(t);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(go.transform, false); g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = turn;
            var r = g.GetComponent<Renderer>(); r.material.color = c;
            return r;
        }

        // Use is for the beacon: not for a ladder that happens to be near.
        internal static class Patches
        {
            [HarmonyPatch(typeof(FpsActorController), "UseButtonHeld")]
            [HarmonyPrefix]
            static bool Use() { return !atHand && !grab.Spent; }
        }
    }
}
