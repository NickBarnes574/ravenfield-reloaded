// Fire support for Spec Ops (FS-01b, approved by Nick 14 Dec; PDA and laser guidance 26 Dec). Rules: FireSupportModel (tested).
//   - Off-map support, simulated: the game's own rounds (Attack Boat mortar, bomber bomb, Thumper smoke) appear above the
//     target, so impact, damage, sound, alerting and kill credit are all native.
//   - Artillery and smoke come from the PDA (Pda.cs) or the binocular call-in wheel. The precision strike needs your
//     laser: binoculars on the target from the call until the bomb is released.
//   - A set number of calls per mission; a call that never fires is given back. The radio is needed (SquadRoles).
// Single player. A runtime exception stops fire support for the match (logged to BepInEx/pda/).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using M = RavenfieldController.FireSupportModel;

namespace RavenfieldController
{
    internal static class FireSupport
    {
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        // ================================================================ arming (as So05Drones.Arm)
        static GameModeParameters armedFor; static FireSettings armed;
        public static void Arm(GameModeParameters p, MatchSettings s)
        {
            try
            {
                bool specOps = p != null && p.gameMode != null && p.gameMode.name.Equals("spec ops", StringComparison.OrdinalIgnoreCase)
                    && p.gameMode.sourceMod != null && p.gameMode.sourceMod.isOfficialContent;
                bool fields = s != null && s.FieldsMode != null && specOps && string.Equals(s.FieldsMode, p.gameMode.name, StringComparison.OrdinalIgnoreCase);
                armedFor = specOps ? p : null;
                armed = specOps ? FireSettings.From(fields ? s.Fields : null) : null;
            }
            catch (Exception e) { armedFor = null; armed = null; Plugin.Log.LogWarning("[FS01] arm failed: " + e.Message); }
        }
        static FireSettings ForThisMatch()
        {
            try { return armedFor != null && ReferenceEquals(GameManager.GameParameters(), armedFor) ? armed : null; } catch { return null; }
        }
        static bool Coop { get { try { return CoopBridge.Present && CoopBridge.Active; } catch { return false; } } }

        // SquadRoles: this match has calls that need the radio.
        internal static bool Configured { get { var s = ForThisMatch(); return s != null && s.On && s.Total > 0 && !Coop; } }

        // ================================================================ match state
        class Call
        {
            public FireKind Kind; public Vector3 At, End; public float Next, Since; public int Done; public Vector3 From;   // From: the side the rounds come from
            public GameObject Plane; public Projectile Bomb; public float LaserSeen; public bool Released; public List<float> Spots;
        }
        static SpecOpsMode match;
        static bool broken, looked;
        static readonly int[] left = new int[3];
        static readonly List<Call> calls = new List<Call>();
        static GameObject shell, bomb, smoke;
        static readonly System.Random rng = new System.Random();
        static float askedAt = -999f; static FireKind askedKind;
        static string file;

        public static bool Any { get { return match != null && !broken && Configured && (left[0] + left[1] + left[2] > 0 || calls.Count > 0); } }

        internal static void Log(string s)
        {
            try
            {
                if (file == null)
                {
                    var dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "pda"); Directory.CreateDirectory(dir);
                    file = Path.Combine(dir, "pda-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".txt");
                    File.AppendAllText(file, "Ravenfield: Reloaded " + Plugin.Version + " PDA and fire support\n");
                }
                File.AppendAllText(file, "[" + DateTime.Now.ToString("HH:mm:ss", Inv) + "] " + s + "\n");
            }
            catch { }
        }

        static void Reset()
        {
            foreach (var c in calls) { try { if (c.Plane != null) UnityEngine.Object.Destroy(c.Plane); } catch { } }
            calls.Clear(); broken = looked = false; shell = bomb = smoke = null; file = null; askedAt = -999f;
        }

        // Every frame from Plugin.Update.
        public static void Tick()
        {
            SpecOpsMode now = null;
            try { if (GameManager.instance != null && GameManager.instance.ingame && !GameManager.IsInMainMenu()) now = GameModeBase.activeGameMode as SpecOpsMode; } catch { now = null; }
            if (!ReferenceEquals(now, match))                      // not ==: the old mode is a destroyed object by now
            {
                Reset(); match = now;
                var s = now != null ? ForThisMatch() : null;
                for (int i = 0; i < 3; i++) left[i] = s != null && s.On ? s.Calls[i] : 0;
                if (s != null) Log("fire support: " + s + (Coop ? " | co-op: none (single player only for now)" : ""));
            }
            if (match == null || broken || calls.Count == 0 || GameManager.gameOver) return;
            try { foreach (var c in calls.ToList()) if (Step(c)) calls.Remove(c); }
            catch (Exception e)
            {
                broken = true; Log("FIRE SUPPORT STOPPED for this match: " + e); Plugin.Log.LogWarning("[FS01] stopped: " + e);
                foreach (var c in calls) if (c.Plane != null) UnityEngine.Object.Destroy(c.Plane);
                calls.Clear();
            }
        }

        // ================================================================ rounds
        static void Look()
        {
            if (looked) return;
            looked = true;
            try
            {
                foreach (var v in ActorManager.instance.defaultVehiclePrefabs)
                {
                    if (v == null) continue;
                    foreach (var w in v.GetComponentsInChildren<Weapon>(true))
                    {
                        var p = RoundOf(w);
                        if (p == null) continue;
                        if (w is Mortar && (shell == null || p.name == "Mortar")) shell = p;
                        if (p.name == "Bomb") bomb = p;
                    }
                }
                // Only the game's own: a Workshop launcher could carry anything.
                foreach (var e in WeaponManager.instance.allWeapons)
                {
                    if (e == null || e.prefab == null || (e.sourceMod != null && !e.sourceMod.isOfficialContent)) continue;
                    foreach (var w in e.prefab.GetComponentsInChildren<Weapon>(true))
                    {
                        var p = RoundOf(w);
                        if (p != null && p.name == "Thumper Smoke Grenade") smoke = p;
                    }
                }
            }
            catch (Exception e) { Log("looking for rounds: " + e); }
            Log("rounds: artillery " + Name(shell) + ", strike " + Name(bomb) + ", smoke " + Name(smoke) + ", plane " + Name(So06Support.Plane()));
        }
        static string Name(GameObject g) { return g != null ? "'" + g.name + "'" : "NONE"; }
        static GameObject RoundOf(Weapon w)
        {
            var p = w != null && w.configuration != null ? w.configuration.projectilePrefab : null;
            return p != null && p.GetComponent<ExplodingProjectile>() != null ? p : null;
        }
        static GameObject Round(FireKind k) { Look(); return k == FireKind.Artillery ? shell : k == FireKind.Smoke ? smoke : bomb; }

        static Projectile Fire(GameObject prefab, Vector3 from, Vector3 dir)
        {
            var p = ProjectilePoolManager.InstantiateProjectile(prefab, from, Quaternion.LookRotation(dir));
            if (p == null) throw new Exception("round did not spawn");
            p.killCredit = LocalPlayer.actor; p.sourceWeapon = null;
            if (p.prefabInstanceId != 0) p.StartTravelling();
            return p;
        }

        // ================================================================ calling it in
        static string Why(FireKind k, bool hasAt, bool laser)
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return "Deploy first";
            return M.Problem(k, Any, left[(int)k], SquadRoles.Block(SquadJob.Radio), hasAt, Round(k) != null, calls.Any(c => c.Kind == k), laser);
        }

        // Null = on its way, otherwise the reason. Friendlies near it: it has to be asked for twice.
        public static string Request(FireKind k, Vector3 at, Vector3 end, bool laser)
        {
            string why = Why(k, true, laser);
            if (why != null) return why;
            float near = NearestFriendly(at), danger = M.Danger(k);
            if (near < danger && !(askedKind == k && Time.unscaledTime - askedAt < M.ConfirmSeconds))
            {
                askedKind = k; askedAt = Time.unscaledTime;
                return "Friendlies " + near.ToString("0", Inv) + " m from it. Call it again to confirm";
            }
            askedAt = -999f;
            var c = new Call { Kind = k, At = at, End = end, Since = Time.time, LaserSeen = Time.time };
            float turn = (float)(rng.NextDouble() * Math.PI * 2);
            c.From = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            if (k == FireKind.Artillery) c.Next = Time.time + M.ArtilleryDelay;
            else if (k == FireKind.Smoke)
            {
                var line = end - at; line.y = 0f;
                c.Spots = M.Canisters(line.magnitude); c.End = line.sqrMagnitude > 0.01f ? line.normalized : Vector3.forward;
                c.Next = Time.time + M.SmokeDelay;
            }
            else if (!Launch(c)) return "No plane in this game";
            calls.Add(c);
            left[(int)k]--;
            Log(M.Name(k) + " called at " + at.ToString("F0") + ", nearest friendly " + near.ToString("0", Inv) + " m" + (c.Spots != null ? ", " + c.Spots.Count + " canisters" : "") + "; " + left[(int)k] + " left");
            So05Drones.Say("p advisor", k == FireKind.Artillery ? "Fire mission received. Rounds out, keep your heads down." : k == FireKind.Smoke ? "Smoke on the way." : "Aircraft inbound. Keep your laser on the target.");
            return null;
        }

        static float NearestFriendly(Vector3 at)
        {
            float best = 9999f; var me = LocalPlayer.actor;
            foreach (var a in ActorManager.instance.actors)
                if (a != null && !a.dead && me != null && a.team == me.team) best = Mathf.Min(best, So01Director.Ground(a.Position(), at));
            return best;
        }

        // Wheel entries. at = where the PDA's crosshair or the binoculars look.
        public static void AddItems(List<WheelItem> items, bool hasAt, Vector3 at, bool laser)
        {
            var set = ForThisMatch();
            if (!Any || set == null || ImInsertion.Riding) return;
            foreach (FireKind x in new[] { FireKind.Artillery, FireKind.Smoke, FireKind.Strike })
            {
                var k = x;
                if (set.Calls[(int)k] == 0) continue;
                string why = Why(k, hasAt, laser);
                items.Add(new WheelItem(M.Word(k), () =>
                {
                    if (k == FireKind.Smoke && !laser) { Pda.StartSmoke(at); return; }          // the PDA asks for the other end
                    var a = at; var b = at;
                    if (k == FireKind.Smoke)
                    {
                        // From the binoculars: across your view, the marked spot in the middle.
                        var side = Vector3.Cross(Vector3.up, at - LocalPlayer.actor.Position()).normalized * (M.SmokeDefault / 2f);
                        a = at - side; b = at + side;
                    }
                    CallIn(k, a, b, laser);
                }, M.Detail(k)) { Sub = why ?? (k == FireKind.Artillery && NearestFriendly(at) < M.Danger(k) ? "friendlies close" : laser ? "where you look" : "at the crosshair"), Enabled = why == null, Icon = k == FireKind.Smoke ? IconId.Cloud : TacticalArt.Art(M.Icon(k)), Name = M.Name(k), Badge = left[(int)k].ToString() });
            }
        }
        internal static void CallIn(FireKind k, Vector3 a, Vector3 b, bool laser)
        {
            string why = Request(k, a, b, laser);
            Toast.Show(why ?? M.Name(k) + (k == FireKind.Strike ? ": keep your laser on the target" : " on the way"), 3f);
        }

        // ================================================================ per frame
        static bool Step(Call c)
        {
            if (c.Kind == FireKind.Strike) return Strike(c);
            if (Time.time < c.Next) return false;
            if (c.Kind == FireKind.Artillery)
            {
                var o = M.Scatter(rng.NextDouble(), rng.NextDouble());
                var to = Surface(c.At + new Vector3(o.X, 0f, o.Y));
                // A steep, slightly slanted path: down fast, sideways just enough to land on the spot.
                var conf = shell.GetComponent<Projectile>().configuration;
                float down = conf.speed * 0.98f, side = conf.speed * 0.17f;
                float t = M.FallTime(M.RoundHeight, -down, -Physics.gravity.y * conf.gravityMultiplier);
                Fire(shell, to + Vector3.up * M.RoundHeight + c.From * side * t, Vector3.down * down - c.From * side);
                c.Next = Time.time + M.RoundEvery * (0.7f + 0.6f * (float)rng.NextDouble());
                if (c.Done == 0) So02Rewards.WentLoud(c.At);
                return ++c.Done >= M.Rounds;
            }
            var p = Surface(c.At + c.End * c.Spots[c.Done]);
            Fire(smoke, p + Vector3.up * M.CanisterHeight, Vector3.down);
            c.Next = Time.time + M.CanisterEvery;
            return ++c.Done >= c.Spots.Count;
        }

        // What a round coming straight down would hit there: ground, roof or water.
        static Vector3 Surface(Vector3 p)
        {
            RaycastHit h;
            return Physics.Raycast(new Vector3(p.x, p.y + M.RoundHeight, p.z), Vector3.down, out h, M.RoundHeight * 2f, 1, QueryTriggerInteraction.Ignore) ? h.point : p;
        }

        // ---------- precision strike ----------
        static bool Launch(Call c)
        {
            var prefab = So06Support.Plane();
            if (prefab == null) return false;
            c.Plane = UnityEngine.Object.Instantiate(prefab, c.At, Quaternion.LookRotation(c.From));    // the Skirmish airdrop plane: flies over and removes itself
            return c.Plane.GetComponent<AirdropAnimation>() != null;
        }

        static bool Strike(Call c)
        {
            float t = Time.time - c.Since;
            var show = c.Plane != null ? c.Plane.GetComponent<AirdropAnimation>() : null;
            if (show != null && c.Done == 0 && t > 0.1f) { show.StopAllCoroutines(); c.Done = 1; }           // no paratrooper smoke
            Vector3 spot;
            if (Laser(out spot) && So01Director.Ground(spot, c.At) <= M.LaserJump) { c.At = spot; c.LaserSeen = Time.time; }
            if (!c.Released)
            {
                if (Time.time - c.LaserSeen > M.LaserPatience || LocalPlayer.actor == null || LocalPlayer.actor.dead)
                {
                    left[(int)FireKind.Strike]++;
                    Log("strike called off: laser lost " + t.ToString("0.0", Inv) + " s after the call; given back");
                    Toast.Show("Laser lost: strike called off, you keep it", 3.5f);
                    So05Drones.Say("p advisor", "We lost your laser. Aborting the run.");
                    return true;                                                                              // the plane flies on without dropping
                }
                if (t < M.ReleaseAt) return false;
                var from = show != null && show.flightParent != null ? show.flightParent.position : c.At + Vector3.up * AirdropAnimation.FLIGHT_HEIGHT;
                c.Bomb = Fire(bomb, from + Vector3.down * 4f, Vector3.down);
                c.Released = true;
                So02Rewards.WentLoud(c.At);
                Log("bomb away " + So01Director.Ground(from, c.At).ToString("0", Inv) + " m from the laser spot, " + (from.y - c.At.y).ToString("0", Inv) + " m up");
                return false;
            }
            // Guided to the last spot your laser was on.
            if (c.Bomb == null || !c.Bomb.enabled || !c.Bomb.gameObject.activeInHierarchy)
            {
                Log("bomb landed " + (Time.time - c.Since).ToString("0.0", Inv) + " s after the call");
                return true;
            }
            var b = c.Bomb.transform.position;
            float g = -Physics.gravity.y * c.Bomb.configuration.gravityMultiplier;
            var v = M.Steer(c.At.x - b.x, c.At.z - b.z, M.FallTime(b.y - c.At.y, c.Bomb.velocity.y, g));
            c.Bomb.velocity = new Vector3(v.X, c.Bomb.velocity.y, v.Y);
            return t > 30f;
        }

        // Where the raised binoculars look: level geometry, vehicles, soldiers.
        static bool Laser(out Vector3 spot)
        {
            spot = Vector3.zero;
            if (!ExtraSlots.BinocularsUp || Pda.Showing || So05Drones.Piloting) return false;
            var cam = GameManager.GetMainCamera(); var me = LocalPlayer.actor;
            if (cam == null || me == null) return false;
            float best = M.LaserRange; bool ok = false;
            foreach (var h in Physics.RaycastAll(cam.transform.position, cam.transform.forward, M.LaserRange, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.distance >= best || h.collider.transform.IsChildOf(me.transform) || h.collider.GetComponentInParent<Projectile>() != null) continue;
                best = h.distance; spot = h.point; ok = true;
            }
            return ok;
        }

        // ================================================================ on screen while a strike is coming in
        static GUIStyle line; static Texture2D white;
        public static void DrawGui()
        {
            Call c = null;
            foreach (var x in calls) if (x.Kind == FireKind.Strike) c = x;
            if (c == null) return;
            if (line == null)
            {
                line = new GUIStyle(GUI.skin.label) { fontSize = Tokens.TypeScale.Body, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            }
            bool on = Time.time - c.LaserSeen < 0.15f;
            float left = Mathf.Max(0f, M.PlaneOver - (Time.time - c.Since));
            string text = (on ? "LASER ON" : c.Released ? "LASER OFF" : "LASER LOST") + "  ·  " + (c.Released ? "BOMB " : "AIRCRAFT ") + left.ToString("0", Inv) + " S";
            float scale = Screen.height / Tokens.ReferenceHeight;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale, pw = line.CalcSize(new GUIContent(text)).x + 2f * Tokens.Space.M;
            var r = new Rect((w - pw) / 2f, h * 0.62f, pw, Tokens.Space.XL);      // under the crosshair, clear of the toast line
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, Theme.HudBacking, 0, r.height / 2f);
            line.normal.textColor = on || c.Released ? Theme.TextPrimary : Theme.Danger;
            GUI.Label(r, text, line);
            GUI.matrix = old;
        }
    }
}
