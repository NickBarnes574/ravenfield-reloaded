// Fire support for Spec Ops (FS-01b, approved by Nick 14 Dec; PDA and laser guidance 26 Dec; more types 26 Dec). Rules:
// FireSupportModel (tested).
//   - Smoke and the precision strike use the game's own rounds and the Skirmish plane.
//   - Mortars, rockets, gas, the strafing run and both helicopters come from the Workshop mod "Call-in Fire Support"
//     (3609596145) as Nick has it installed: its prefabs are looked up in the running game and nothing of it is copied into
//     this project. Without the mod those types say so, and artillery uses the game's own shell.
//   - The barrages fire the mod's shells in our pattern and with our blast (its own reach 85 m, too much for a squad map).
//     The aircraft fly the mod's own routine; only the blast of the jet's rounds and the gunship's rockets is cut down, and
//     their gunners get a squad of their own (the mod puts them into yours).
//   - Missile strike and bunker buster are ours: one big round, and for the buster a blast on every floor below the roof.
//   - A set number of calls per type and per mission; a guided strike that never drops is given back. Needs the radio.
// Single player. A runtime exception stops fire support for the match (logged to BepInEx/pda/).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using ScriptedBehaviour = Lua.ScriptedBehaviour;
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
            public AudioSource Wind; public bool Loud;
            public GameObject Unit; public float Yaw; public bool Turned; public Squad Crew;       // an aircraft of the mod
            public List<Vector3> Floors;                                                           // bunker buster
            public float Left { get { return M.Spec(Kind).Delay - (Time.time - Since); } }
        }
        static SpecOpsMode match;
        static bool broken, looked;
        static readonly int[] left = new int[FireSettings.Kinds.Length];
        static int leftAll;
        static readonly List<Call> calls = new List<Call>();
        static GameObject shell, bomb, smoke;
        static readonly System.Random rng = new System.Random();
        static float askedAt = -999f; static FireKind askedKind;
        static string file;

        public static bool Any { get { return match != null && !broken && Configured && (leftAll > 0 && left.Any(x => x > 0) || calls.Count > 0); } }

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
            foreach (var c in calls) Remove(c);
            calls.Clear(); broken = looked = false; shell = bomb = smoke = null; callIns.Clear(); tamed.Clear();
            if (shelf != null) UnityEngine.Object.Destroy(shelf);
            shelf = null; file = null; askedAt = -999f;
        }

        static void Remove(Call c)
        {
            foreach (var g in new[] { c.Plane, c.Unit, c.Wind != null ? c.Wind.gameObject : null }) try { if (g != null) UnityEngine.Object.Destroy(g); } catch { }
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
                for (int i = 0; i < left.Length; i++) left[i] = s != null && s.On ? s.Calls[i] : 0;
                leftAll = s != null && s.On ? s.Total : 0;
                if (s != null) Log("fire support: " + s + (Coop ? " | co-op: none (single player only for now)" : ""));
            }
            if (match == null || broken || calls.Count == 0 || GameManager.gameOver) return;
            try { foreach (var c in calls.ToList()) if (Step(c)) calls.Remove(c); }
            catch (Exception e)
            {
                broken = true; Log("FIRE SUPPORT STOPPED for this match: " + e); Plugin.Log.LogWarning("[FS01] stopped: " + e);
                foreach (var c in calls) Remove(c);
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
            FindMod(callIns);
            Log("Call-in Fire Support mod: " + (callIns.Count == 0 ? "not found" : string.Join(", ", callIns.Select(x => x.Key + " = '" + x.Value.name + "'").ToArray())));
            Log("rounds: artillery " + Name(shell) + ", strike " + Name(bomb) + ", smoke " + Name(smoke) + ", plane " + Name(So06Support.Plane()));
        }
        static string Name(GameObject g) { return g != null ? "'" + g.name + "'" : "NONE"; }
        static GameObject RoundOf(Weapon w)
        {
            var p = w != null && w.configuration != null ? w.configuration.projectilePrefab : null;
            return p != null && p.GetComponent<ExplodingProjectile>() != null ? p : null;
        }

        // ---------- the Workshop mod Call-in Fire Support ----------
        // Its weapons are binoculars whose "round" is the whole call-in. Drones and smoke are left out: we have our own.
        static readonly Dictionary<string, FireKind> modNames = new Dictionary<string, FireKind>
        {
            { "155MMFireSupport", FireKind.Artillery }, { "MortarFireSupport 1", FireKind.Mortars }, { "RocketFireSupport 2", FireKind.Rockets }, { "GasMotar", FireKind.Gas },
            { "JH7A Air Stiker", FireKind.Strafe }, { "Blackhawk 3", FireKind.Gunship }, { "Blackhawk 1", FireKind.DoorGuns },
        };
        static readonly Dictionary<FireKind, GameObject> callIns = new Dictionary<FireKind, GameObject>();

        static void FindMod(Dictionary<FireKind, GameObject> found)
        {
            if (WeaponManager.instance == null || WeaponManager.instance.allWeapons == null) return;
            try
            {
                foreach (var e in WeaponManager.instance.allWeapons)
                {
                    if (e == null || e.prefab == null || e.sourceMod == null || e.sourceMod.isOfficialContent) continue;
                    var w = e.prefab.GetComponent<Weapon>();
                    var p = w != null && w.configuration != null ? w.configuration.projectilePrefab : null;
                    FireKind k;
                    if (p != null && modNames.TryGetValue(p.name, out k) && p.GetComponent<ScriptedBehaviour>() != null) found[k] = p;
                }
            }
            catch (Exception e) { Log("looking for the mod: " + e); }
        }

        // For the match settings: is the mod loaded? Asked while a menu is drawn, so looked up at most every few seconds.
        static float modAsked = -999f; static bool modThere;
        internal static bool ModThere
        {
            get
            {
                if (Time.unscaledTime - modAsked < 5f) return modThere;
                modAsked = Time.unscaledTime;
                var found = new Dictionary<FireKind, GameObject>(); FindMod(found);
                return modThere = found.Count > 0;
            }
        }

        static T Target<T>(GameObject callIn, string name) where T : UnityEngine.Object
        {
            var sb = callIn != null ? callIn.GetComponent<ScriptedBehaviour>() : null;
            if (sb == null || sb.targets == null) return null;
            foreach (var t in sb.targets) if (t.name == name) return t.value as T;
            return null;
        }
        static GameObject CallInOf(FireKind k) { Look(); GameObject g; return callIns.TryGetValue(k, out g) ? g : null; }

        // The mod's shells for a barrage; the game's own mortar shell where that will do.
        static List<GameObject> Shells(FireKind k)
        {
            var l = new List<GameObject>();
            var from = CallInOf(k);
            for (int i = 1; i <= 3; i++)
            {
                var g = Target<GameObject>(from, "projectile" + i);
                if (g != null && g.GetComponent<ExplodingProjectile>() != null) l.Add(g);
            }
            if (l.Count == 0 && k == FireKind.Artillery && shell != null) l.Add(shell);
            return l;
        }
        // The big ones: the mod's rocket, enlarged, or the bomber's bomb.
        static GameObject Big(FireKind k, out float scale)
        {
            Look();
            var rocket = Shells(FireKind.Rockets).FirstOrDefault();
            bool useRocket = rocket != null && (k == FireKind.Missile || bomb == null);
            scale = useRocket ? 6f : 3f;
            return useRocket ? rocket : bomb;
        }

        static bool Ready(FireKind k)
        {
            Look(); float x;
            switch (k)
            {
                case FireKind.Smoke: return smoke != null;
                case FireKind.Strike: return bomb != null;
                case FireKind.Missile: case FireKind.Buster: return Big(k, out x) != null;
                case FireKind.Strafe: case FireKind.Gunship: case FireKind.DoorGuns: return CallInOf(k) != null;
                default: return Shells(k).Count > 0;
            }
        }

        static ExplodingProjectile.ExplosionConfiguration Blast(FireSpec s)
        {
            var line = ActorManager.instance.linearFalloffCurve;
            return new ExplodingProjectile.ExplosionConfiguration
            {
                damage = s.Damage, damageRange = s.Blast, damageFalloff = line,
                balanceDamage = Mathf.Max(60f, s.Damage), balanceRange = s.Blast * 1.4f, balanceFalloff = line, force = Mathf.Clamp(s.Damage, 50f, 900f),
            };
        }

        // A round of our own making: a copy outside the game's pools, so changing its numbers touches nothing else.
        static Projectile Own(GameObject prefab, FireSpec s, Vector3 from, Vector3 dir, float speed, float scale)
        {
            var g = UnityEngine.Object.Instantiate(prefab, from, Quaternion.LookRotation(dir));
            g.transform.localScale = g.transform.localScale * scale;
            var p = g.GetComponent<ExplodingProjectile>();
            p.explosionConfiguration = Blast(s);
            p.configuration.speed = speed; p.configuration.gravityMultiplier = 0f; p.configuration.lifetime = 15f;
            if (scale > 1f) p.armorDamage = Vehicle.ArmorRating.AntiTank;
            p.killCredit = LocalPlayer.actor; p.sourceWeapon = null;      // no weapon: it starts by itself in Start
            return p;
        }

        // The mod's scripts copy their round from a prefab: give them one with a smaller blast. Kept under a switched-off
        // object, so it never flies itself.
        static GameObject shelf;
        static readonly Dictionary<GameObject, GameObject> tamed = new Dictionary<GameObject, GameObject>();
        static Transform Shelf()
        {
            if (shelf == null) { shelf = new GameObject("Reloaded fire support"); shelf.SetActive(false); tamed.Clear(); }
            return shelf.transform;
        }
        static GameObject Tamed(GameObject prefab, FireSpec s)
        {
            GameObject g;
            if (tamed.TryGetValue(prefab, out g) && g != null) return g;
            g = UnityEngine.Object.Instantiate(prefab, Shelf());
            g.name = prefab.name;
            g.GetComponent<ExplodingProjectile>().explosionConfiguration = Blast(s);
            return tamed[prefab] = g;
        }

        // The mod's radio voices and shell whistle, played from a copy of their speaker.
        static AudioSource Speaker(FireKind k, string name, Vector3 at, bool radio)
        {
            try
            {
                var g = Target<GameObject>(CallInOf(k), name);
                if (g == null) return null;
                var copy = UnityEngine.Object.Instantiate(g, at, Quaternion.identity);
                copy.SetActive(true);
                var a = copy.GetComponent<AudioSource>();
                if (a == null) { UnityEngine.Object.Destroy(copy); return null; }
                if (!radio) return a;
                a.spatialBlend = 0f; a.outputAudioMixerGroup = GameManager.instance.fpMixerGroup;
                var bank = copy.GetComponent<SoundBank>();
                if (bank != null && bank.clips != null && bank.clips.Length > 0) a.PlayOneShot(bank.clips[rng.Next(bank.clips.Length)], bank.clipVolume);
                UnityEngine.Object.Destroy(copy, 15f);
                return a;
            }
            catch (Exception e) { Log("sound " + name + ": " + e.Message); return null; }
        }

        static Projectile Fire(GameObject prefab, Vector3 from, Vector3 dir)
        {
            var p = ProjectilePoolManager.InstantiateProjectile(prefab, from, Quaternion.LookRotation(dir));
            if (p == null) throw new Exception("round did not spawn");
            p.killCredit = LocalPlayer.actor; p.sourceWeapon = null;
            if (p.prefabInstanceId != 0) p.StartTravelling();
            return p;
        }

        // ================================================================ calling it in
        static string Why(FireKind k, bool hasAt, Vector3 at, bool laser)
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return "Deploy first";
            return M.Problem(k, Any, left[(int)k], leftAll, SquadRoles.Block(SquadJob.Radio), hasAt, Ready(k), calls.Any(c => c.Kind == k), laser) ?? Beacon.Reach(hasAt, at);
        }

        // Earned with an optional objective (the radar): one more precision strike. False = fire support or strikes are off.
        internal static bool GiveStrike()
        {
            var s = match != null && !broken && Configured ? ForThisMatch() : null;
            if (s == null || s.Calls[(int)FireKind.Strike] <= 0 || !Ready(FireKind.Strike)) return false;
            left[(int)FireKind.Strike]++; leftAll++;
            Log("earned one more strike; " + left[(int)FireKind.Strike] + " left, " + leftAll + " of any type");
            return true;
        }

        // Null = on its way, otherwise the reason. Friendlies near it: it has to be asked for twice.
        public static string Request(FireKind k, Vector3 at, Vector3 end, bool laser)
        {
            string why = Why(k, true, at, laser);
            if (why != null) return why;
            double heading;
            float near = Nearest(k, at, out heading), danger = M.Danger(k);
            if (near < danger && !(askedKind == k && Time.unscaledTime - askedAt < M.ConfirmSeconds))
            {
                askedKind = k; askedAt = Time.unscaledTime;
                return "Friendlies " + near.ToString("0", Inv) + " m from it. Call it again to confirm";
            }
            askedAt = -999f;
            var c = new Call { Kind = k, At = at, End = end, Since = Time.time, LaserSeen = Time.time };
            float turn = (float)(rng.NextDouble() * Math.PI * 2);
            c.From = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            var spec = M.Spec(k);
            if (k == FireKind.Strike) { if (!Launch(c)) return "No plane in this game"; }
            else if (k == FireKind.Smoke)
            {
                var line = end - at; line.y = 0f;
                c.Spots = M.Canisters(line.magnitude); c.End = line.sqrMagnitude > 0.01f ? line.normalized : Vector3.forward;
                c.Next = Time.time + M.SmokeDelay;
            }
            else if (k == FireKind.Strafe || k == FireKind.Gunship || k == FireKind.DoorGuns) SendUnit(c, spec, heading);
            else if (k == FireKind.Missile || k == FireKind.Buster)
            {
                if (k == FireKind.Buster && laser)
                {
                    // You see the wall; the round has to come down behind it.
                    var into = at - LocalPlayer.actor.Position(); into.y = 0f;
                    c.At += into.normalized * 3f;
                }
                c.At = Surface(c.At);
                c.Next = c.Since + spec.Delay - M.MissileRange / M.MissileSpeed;
            }
            else
            {
                c.Next = c.Since + spec.Delay;
                c.Wind = Speaker(k, "bombWindAudio", at, false);
                Speaker(k, "requestSupportBank", at, true);
            }
            calls.Add(c);
            left[(int)k]--; leftAll--;
            Log(M.Name(k) + " called at " + at.ToString("F0") + ", nearest friendly " + near.ToString("0", Inv) + " m" + (c.Spots != null ? ", " + c.Spots.Count + " canisters" : "") + "; " + left[(int)k] + " left, " + leftAll + " of any type");
            So05Drones.Say("p advisor", Answer(k));
            return null;
        }

        static string Answer(FireKind k)
        {
            switch (k)
            {
                case FireKind.Smoke: return "Smoke on the way.";
                case FireKind.Strike: return "Aircraft inbound. Keep your laser on the target.";
                case FireKind.Strafe: return "Jet inbound for a gun run. Stay clear of the line.";
                case FireKind.Gunship: return "Gunship on the way. It will open with rockets.";
                case FireKind.DoorGuns: return "Door gunners on the way to cover you.";
                case FireKind.Missile: return "Strategic launch confirmed. Get away from there, now.";
                case FireKind.Buster: return "Bunker buster released. Stay out of that building.";
                case FireKind.Gas: return "Gas rounds out. Do not go near it.";
                default: return "Fire mission received. Rounds out, keep your heads down.";
            }
        }

        // How close your side is to it. A strafing run picks the direction that keeps it furthest away.
        static float Nearest(FireKind k, Vector3 at, out double heading)
        {
            heading = rng.NextDouble() * Math.PI * 2;
            if (k != FireKind.Strafe) return NearestFriendly(at);
            var l = new List<V2>(); var me = LocalPlayer.actor;
            foreach (var a in ActorManager.instance.actors)
                if (Friendly(a, me)) { var p = a.Position() - at; l.Add(new V2(p.x, p.z)); }
            float near; heading = M.StrafeHeading(l, out near);
            return near;
        }

        // Not the gunners of a helicopter we called: they circle above the target.
        static bool Friendly(Actor a, Actor me)
        {
            return a != null && !a.dead && me != null && a.team == me.team && !calls.Any(c => c.Crew != null && c.Crew.members.Contains(a.controller));
        }

        static float NearestFriendly(Vector3 at)
        {
            float best = 9999f; var me = LocalPlayer.actor;
            foreach (var a in ActorManager.instance.actors)
                if (Friendly(a, me)) best = Mathf.Min(best, So01Director.Ground(a.Position(), at));
            return best;
        }

        // Wheel entries. at = where the PDA's crosshair or the binoculars look.
        public static void AddItems(List<WheelItem> items, bool hasAt, Vector3 at, bool laser)
        {
            var set = ForThisMatch();
            if (!Any || set == null || ImInsertion.Riding) return;
            foreach (FireGroup g in Enum.GetValues(typeof(FireGroup)))
            {
                var inside = FireSettings.Kinds.Where(k => M.Spec(k).Group == g && set.Calls[(int)k] > 0).Select(k => Item(k, hasAt, at, laser)).ToList();
                if (inside.Count > 0) items.Add(WheelItem.Group(M.GroupName(g), M.GroupIcon(g), string.Join(", ", inside.Select(i => i.Name).ToArray()) + "  ·  " + leftAll + (leftAll == 1 ? " call left" : " calls left"), inside));
            }
        }
        static WheelItem Item(FireKind k, bool hasAt, Vector3 at, bool laser)
        {
            string why = Why(k, hasAt, at, laser); double heading;
            bool close = why == null && hasAt && Nearest(k, at, out heading) < M.Danger(k);
            return new WheelItem(M.Word(k), () =>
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
            }, M.Detail(k) + (close ? "  ·  friendlies close" : "")) { Sub = why ?? "", Enabled = why == null, Icon = M.Icon(k), Name = M.Name(k), Badge = Math.Min(left[(int)k], leftAll).ToString(Inv) };
        }
        internal static void CallIn(FireKind k, Vector3 a, Vector3 b, bool laser)
        {
            string why = Request(k, a, b, laser);
            Toast.Show(why ?? M.Name(k) + (k == FireKind.Strike ? ": keep your laser on the target" : " on the way"), 3f);
        }

        // ================================================================ per frame
        static bool Step(Call c)
        {
            switch (c.Kind)
            {
                case FireKind.Strike: return Strike(c);
                case FireKind.Strafe: case FireKind.Gunship: case FireKind.DoorGuns: return Unit(c);
                case FireKind.Missile: case FireKind.Buster: return Missile(c);
            }
            if (Time.time < c.Next) return false;
            if (c.Kind != FireKind.Smoke) return Barrage(c);
            var p = Surface(c.At + c.End * c.Spots[c.Done]);
            Fire(smoke, p + Vector3.up * M.CanisterHeight, Vector3.down);
            c.Next = Time.time + M.CanisterEvery;
            return ++c.Done >= c.Spots.Count;
        }

        static bool Barrage(Call c)
        {
            var s = M.Spec(c.Kind); var all = Shells(c.Kind);
            var o = M.Scatter(rng.NextDouble(), rng.NextDouble(), s.Spread);
            var to = Surface(c.At + new Vector3(o.X, 0f, o.Y));
            // A steep, slightly slanted path.
            var prefab = all[rng.Next(all.Count)]; var dir = (Vector3.down - c.From * 0.17f).normalized;
            Own(prefab, s, to - dir * M.RoundHeight, dir, Mathf.Max(150f, prefab.GetComponent<Projectile>().configuration.speed), 1f);
            if (c.Wind != null) c.Wind.Play();
            if (c.Done == 0) So02Rewards.WentLoud(c.At);
            c.Next = Time.time + s.Every * (0.7f + 0.6f * (float)rng.NextDouble());
            if (++c.Done < s.Rounds) return false;
            Speaker(c.Kind, "supportEndBank", c.At, true);
            if (c.Wind != null) UnityEngine.Object.Destroy(c.Wind.gameObject, 8f);
            c.Wind = null;
            return true;
        }

        // ---------- the mod's aircraft ----------
        // Its routine starts where its "round" lands and does everything from there: radio, flight, guns, leaving.
        static void SendUnit(Call c, FireSpec s, double heading)
        {
            var at = Surface(c.At);
            var g = UnityEngine.Object.Instantiate(CallInOf(c.Kind), at + Vector3.up * 4f, Quaternion.LookRotation(Vector3.down), Shelf());
            string round = c.Kind == FireKind.Strafe ? "projectile" : c.Kind == FireKind.Gunship ? "rocketProjectile" : null;
            if (round != null)
                foreach (var t in g.GetComponent<ScriptedBehaviour>().targets)
                    if (t.name == round && t.value is GameObject) t.value = Tamed((GameObject)t.value, s);
            c.Bomb = g.GetComponent<Projectile>();
            c.Bomb.killCredit = LocalPlayer.actor; c.Bomb.sourceWeapon = null;
            // The jet flies along its own x axis, the helicopters come in along z: those from behind you.
            var view = c.At - LocalPlayer.actor.Position();
            c.Yaw = c.Kind == FireKind.Strafe ? -(float)(heading * 180.0 / Math.PI) : Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg;
            c.Unit = g;
            g.transform.SetParent(null, true);          // off the shelf: it wakes up here
        }

        static bool Unit(Call c)
        {
            if (c.Unit == null) { Log(M.Name(c.Kind) + " is gone, " + (Time.time - c.Since).ToString("0", Inv) + " s after the call"); return true; }
            if (!c.Turned && (c.Bomb == null || !c.Bomb.enabled))
            {
                c.Unit.transform.rotation = Quaternion.Euler(0f, c.Yaw, 0f); c.Turned = true;
                Log(M.Name(c.Kind) + " set up at " + c.Unit.transform.position.ToString("F0") + ", heading " + c.Yaw.ToString("0", Inv));
            }
            if (!c.Loud && c.Left <= 0f) { c.Loud = true; So02Rewards.WentLoud(c.At); }
            // In case one of the gunners got into your squad another way.
            var mine = LocalPlayer.squad;
            if (mine != null) foreach (var m in mine.aiMembers.ToList()) if (m != null && m.actor != null && m.actor.IsSeated() && m.actor.seat.vehicle != null && m.actor.seat.vehicle.gameObject == c.Unit) Enlist(c, m.actor);
            return false;
        }

        static void Enlist(Call c, Actor a)
        {
            var ai = a.controller as AiActorController;
            if (ai != null) ai.modifier.canJoinPlayerSquad = false;
            if (c.Crew == null || c.Crew.disbanded)
            {
                var old = a.controller.GetSquad();
                if (old != null) old.DropMember(a.controller);
                c.Crew = new Squad(new List<Actor> { a }, null, null, null, 0f) { allowRequestNewOrders = false, autoAssignNewOrders = false, allowAutoLeaveVehicle = false };
            }
            else a.controller.ChangeToSquad(c.Crew);
            Log(M.Name(c.Kind) + ": gunner " + c.Crew.members.Count + " in a squad of his own");
        }

        static Call Speaking()
        {
            var by = ScriptedBehaviour.currentInvokingBuiltInMethodSource;
            if (by == null) return null;
            foreach (var c in calls) if (c.Unit != null && c.Unit == by.gameObject) return c;
            return null;
        }

        // The mod adds its helicopter gunners to the player's squad and orders that squad again. In Spec Ops they would then
        // count as squadmates: roles, the PDA, taking over when you die, and everybody having to reach the exfil.
        [HarmonyPatch]
        internal static class CrewPatches
        {
            [HarmonyPatch(typeof(Lua.Wrapper.WSquad), "AddMember")]
            [HarmonyPrefix]
            static bool Add(Actor newMember)
            {
                try
                {
                    var c = newMember != null ? Speaking() : null;
                    if (c == null) return true;
                    Enlist(c, newMember);
                    return false;
                }
                catch (Exception e) { Log("gunner: " + e); return true; }
            }
            [HarmonyPatch(typeof(Lua.Wrapper.WSquad), "AssignOrder")]
            [HarmonyPrefix]
            static bool Order() { try { return Speaking() == null; } catch { return true; } }
        }

        // ---------- missile strike and bunker buster ----------
        static bool Missile(Call c)
        {
            var s = M.Spec(c.Kind);
            if (c.Floors != null)
            {
                if (Time.time < c.Next) return false;
                if (c.Done >= c.Floors.Count) return true;
                InRoom(c, c.Floors[c.Done], c.Done == 0 ? c.End.y : c.Floors[c.Done - 1].y);
                c.Next = Time.time + M.FloorEvery; c.Done++;
                return false;
            }
            if (c.Bomb == null && c.Done == 0)
            {
                if (Time.time < c.Next) return false;
                float scale; var prefab = Big(c.Kind, out scale);
                var dir = WayIn(c, c.Kind == FireKind.Missile ? M.MissileSteep : M.BusterSteep);
                c.Bomb = Own(prefab, s, c.At - dir * M.MissileRange, dir, M.MissileSpeed, scale);
                c.Done = 1;
                Log(M.Name(c.Kind) + ": round '" + prefab.name + "' away, coming in along " + dir.ToString("F2"));
                return false;
            }
            if (c.Bomb == null) { left[(int)c.Kind]++; leftAll++; Log(M.Name(c.Kind) + " hit nothing; given back"); Toast.Show(M.Name(c.Kind) + " missed, you keep it", 3f); return true; }
            if (c.Bomb.enabled) return false;
            var hit = c.Bomb.transform.position;
            So02Rewards.WentLoud(hit);
            Log(M.Name(c.Kind) + " hit " + hit.ToString("F0") + ", " + So01Director.Ground(hit, c.At).ToString("0.0", Inv) + " m off, " + (Time.time - c.Since).ToString("0.0", Inv) + " s after the call");
            Shake(hit, 1f);
            Wreck(hit, M.Wreck(c.Kind));
            if (c.Kind == FireKind.Missile)
            {
                ActorManager.CreateExplosionEffect(hit, Vector3.up, 4f);
                for (int i = 0; i < 5; i++) ActorManager.CreateExplosionEffect(hit + Quaternion.Euler(0f, 72f * i, 0f) * Vector3.forward * 14f, Vector3.up, 2f);
                return true;
            }
            // Also without floors below: on a vehicle or open ground this is the whole explosion.
            ActorManager.CreateExplosionEffect(hit, Vector3.up, 3.5f);
            for (int i = 0; i < 4; i++) ActorManager.CreateExplosionEffect(hit + Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 7f, Vector3.up, 1.5f);
            c.End = hit; c.Done = 0; c.Next = Time.time + M.FloorEvery;
            c.Floors = Below(hit);
            Log("  floors below: " + (c.Floors.Count == 0 ? "none" : string.Join(", ", c.Floors.Select(f => (hit.y - f.y).ToString("0.0", Inv) + " m").ToArray())));
            return false;
        }

        // The first free way in, from the side the call picked or the next one round; straight down if there is none.
        static Vector3 WayIn(Call c, float steep)
        {
            for (int i = 0; i < 12; i++)
            {
                var flat = Quaternion.Euler(0f, 30f * i, 0f) * -c.From;
                var dir = flat * Mathf.Cos(steep * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(steep * Mathf.Deg2Rad);
                RaycastHit h;
                if (!Physics.Raycast(c.At - dir * M.MissileRange, dir, out h, M.MissileRange - 6f, 1, QueryTriggerInteraction.Ignore)) return dir;
            }
            return (Vector3.down - c.From * 0.01f).normalized;
        }

        // The floors under the point of impact with room to stand on them.
        static List<Vector3> Below(Vector3 hit)
        {
            var at = new List<Vector3>(); RaycastHit h;
            var from = hit + Vector3.up * 0.5f;
            for (int i = 0; i < 16; i++)
            {
                if (!Physics.Raycast(from, Vector3.down, out h, M.BusterDepth + 2f, 1, QueryTriggerInteraction.Ignore)) break;
                at.Add(h.point); from = h.point + Vector3.down * 0.05f;
            }
            return M.Rooms(at.Select(p => p.y).ToList()).Select(i => at[i]).ToList();
        }

        static void InRoom(Call c, Vector3 floor, float ceiling)
        {
            var mid = floor + Vector3.up * 1f;
            ActorManager.CreateExplosionEffect(mid, Vector3.up, 1.5f);
            int n = 0;
            foreach (var a in ActorManager.instance.actors.ToList())
            {
                if (a == null || a.dead) continue;
                var p = a.Position();
                if (p.y < floor.y - 1.5f || p.y > ceiling + 0.5f) continue;
                float hurt = M.RoomHit(So01Director.Ground(p, floor));
                if (hurt <= 0f) continue;
                var info = new DamageInfo(DamageInfo.DamageSourceType.Explosion, LocalPlayer.actor, null);
                info.healthDamage = hurt; info.balanceDamage = 200f; info.isSplashDamage = true; info.point = a.CenterPosition();
                info.direction = (a.CenterPosition() - mid).normalized; info.impactForce = info.direction * 300f;
                a.Damage(info); n++;
            }
            Wreck(mid, M.RoomWreck);
            Shake(mid, 0.5f);
            Log("  floor " + (c.Done + 1) + ": " + n + " hit");
        }

        // Destroys the vehicles and crates whose hull is within reach of a direct hit.
        static void Wreck(Vector3 at, float reach)
        {
            var vehicles = new HashSet<Vehicle>(); var crates = new HashSet<Destructible>();
            foreach (var col in Physics.OverlapSphere(at, reach, ~0, QueryTriggerInteraction.Collide))
            {
                var v = col.GetComponentInParent<Vehicle>();
                if (v != null) { if (!v.dead) vehicles.Add(v); continue; }
                var d = col.GetComponentInParent<Destructible>();
                if (d != null && !d.isDead) crates.Add(d);
            }
            foreach (var v in vehicles)
            {
                try
                {
                    float before = v.health;
                    if (!v.isInvulnerable) v.burnTime = 0f;          // blows up now instead of burning out first
                    v.Damage(WreckInfo(at, v.transform.position));
                    Log("  vehicle " + v.name + ": health " + before.ToString("0", Inv) + " of " + v.maxHealth.ToString("0", Inv) + ", " + (v.dead ? "destroyed" : v.isInvulnerable ? "can't be damaged" : "burning"));
                }
                catch (Exception e) { Log("  vehicle: " + e); }
            }
            foreach (var d in crates)
            {
                try { d.Damage(WreckInfo(at, d.transform.position)); Log("  object " + d.name + ": " + (d.isDead ? "destroyed" : "still there")); }
                catch (Exception e) { Log("  object: " + e); }
            }
        }

        static DamageInfo WreckInfo(Vector3 from, Vector3 to)
        {
            var info = new DamageInfo(DamageInfo.DamageSourceType.Explosion, LocalPlayer.actor, null);
            info.healthDamage = M.WreckDamage; info.isSplashDamage = true; info.point = to;
            info.direction = (to - from).normalized; info.impactForce = info.direction * 300f;
            return info;
        }

        static void Shake(Vector3 at, float share)
        {
            var me = LocalPlayer.actor;
            if (me == null || me.dead || PlayerFpParent.instance == null) return;
            float m = M.Shake(Vector3.Distance(me.Position(), at)) * share;
            if (m > 0.5f) PlayerFpParent.instance.ApplyScreenshake(m, 6);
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
            OwnPlanes.Dress(c.Plane, PlaneSpec.A10);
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
                    left[(int)FireKind.Strike]++; leftAll++;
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
            if (!ExtraSlots.BinocularsUp || SkyView.Up || So05Drones.Piloting) return false;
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

        // ================================================================ on screen until it arrives
        static GUIStyle line; static Texture2D white;
        public static void DrawGui()
        {
            // The guided strike needs you, so it goes first; otherwise the next one to arrive.
            Call c = null;
            foreach (var x in calls) if (x.Kind == FireKind.Strike || x.Left > 0f && (c == null || c.Kind != FireKind.Strike && x.Left < c.Left)) c = x;
            if (c == null) return;
            if (line == null)
            {
                line = new GUIStyle(ImguiKit.Label) { fontSize = Tokens.TypeScale.Body, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                white = new Texture2D(1, 1); white.SetPixel(0, 0, Color.white); white.Apply();
            }
            bool strike = c.Kind == FireKind.Strike, on = strike && Time.time - c.LaserSeen < 0.15f;
            string left = Mathf.Max(0f, c.Left).ToString("0", Inv) + " S";
            string text = strike ? (on ? "LASER ON" : c.Released ? "LASER OFF" : "LASER LOST") + "  ·  " + (c.Released ? "BOMB " : "AIRCRAFT ") + left : M.Name(c.Kind).ToUpperInvariant() + "  ·  " + left;
            float scale = Screen.height / Tokens.ReferenceHeight;
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale, pw = line.CalcSize(new GUIContent(text)).x + 2f * Tokens.Space.M;
            var r = new Rect((w - pw) / 2f, h * 0.62f, pw, Tokens.Space.XL);      // under the crosshair, clear of the toast line
            GUI.DrawTexture(r, white, ScaleMode.StretchToFill, true, 0, Theme.HudBacking, 0, r.height / 2f);
            line.normal.textColor = !strike || on || c.Released ? Theme.TextPrimary : Theme.Danger;
            GUI.Label(r, text, line);
            GUI.matrix = old;
        }
    }
}
