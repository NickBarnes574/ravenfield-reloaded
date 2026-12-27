// The squad's mortar for Spec Ops (Nick, 27 Dec 05:46 UTC: "deploy and use the mortar... a top down view... like a bomb sight on
// an old WW2 bomber"; 05:55 UTC: the soldier launching it, the camera following the round to the impact and back).
// Rules and numbers: MortarModel (tested). Single player.
//   - The mortarman (SquadJob.Mortar, SquadRoles) carries it. Set it up from the squad wheel, under Support; Use aims it.
//   - The sight is a camera straight down (SkyView). Everybody in the open is visible, known enemies also have their icon.
//   - The round is the game's own mortar projectile on its own flight path, fired in your name, with a stronger blast of ours.
//   - Your soldier stands at the tube all the while: a hit brings you back into him at once. Any press skips the camera ride.
//   - It is as loud as a gun: enemies near the tube notice you.
// A runtime exception closes it and turns it off for the match (logged). Log: "[Mortar]" in BepInEx/LogOutput.log.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using KB = SteelInput.KeyBinds;
using M = RavenfieldController.MortarModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class SquadMortar
    {
        const int Level = 4194305;        // level geometry + terrain (as SquadTactics)

        static object match; static bool broken; static int left = M.Shells;
        static GameObject go; static float upAt; static bool told;
        static readonly BeaconGrab grab = new BeaconGrab(); static bool atHand;
        static readonly System.Reflection.FieldInfo hoverSeat = AccessTools.Field(typeof(FpsActorController), "useRayHoverSeat");

        static bool Coop { get { try { return CoopBridge.Present && CoopBridge.Active; } catch { return false; } } }
        // The match has a mortarman (SquadRoles, squad size).
        internal static bool Configured { get { return So01Director.MortarOn && !Coop && !GameManager.IsSpectating(); } }
        internal static bool Offered { get { return Configured && !broken && SquadRoles.Active && GameModeBase.activeGameMode is SpecOpsMode; } }
        internal static bool Placed { get { return go != null; } }
        internal static Vector3 At { get { return go != null ? go.transform.position : Vector3.zero; } }
        internal static float Distance { get { return go != null && LocalPlayer.actor != null ? Flat(At, LocalPlayer.actor.Position()) : 0f; } }
        internal static bool Showing { get; private set; }
        static bool Ready { get { return Time.time - upAt >= M.SetUpSeconds; } }

        static void Log(string s) { Plugin.Log.LogInfo("[Mortar] " + s); So01Director.Write("[" + So01Director.Now() + "] mortar: " + s); }
        static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
        static Vector3 V(V3 p) { return new Vector3(p.X, p.Y, p.Z); }

        static void Fail(Exception e)
        {
            broken = true;
            Plugin.Log.LogWarning("[Mortar] off for this match: " + e);
            try { Close("The mortar stopped working"); } catch (Exception x) { Showing = false; Plugin.Log.LogWarning("[Mortar] close: " + x); }
        }

        // ================================================================ set up, pack up
        // Why it can't be set up here, null = go ahead.
        internal static string Why()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return "Deploy first";
            if (a.IsSeated()) return "Get out first";
            if (SquadSwitch.Awkward(a)) return "Not right now";
            var man = SquadRoles.Holder(SquadJob.Mortar);
            float far = man == null || man == a ? 0f : Vector3.Distance(man.Position(), a.Position());
            return M.SetUp(SquadRoles.Block(SquadJob.Mortar), far, man != null ? man.name : "", left);
        }

        static void SetUp()
        {
            string why = Why(); Vector3 p = Vector3.zero;
            if (why == null) why = Spot(out p);
            if (why == null && !LoadRound()) why = "This game has no mortar round";
            if (why != null) { Toast.Show(why, 3f); Log("not set up: " + why); return; }
            var f = LocalPlayer.controller.FacingDirection(); f.y = 0f;
            f = f.sqrMagnitude < 0.01f ? LocalPlayer.actor.transform.forward : f.normalized;
            go = RoleGear.Prop(RoleGearModel.BuildMortar(), "Reloaded mortar", p, Quaternion.LookRotation(f));
            sound = go.AddComponent<AudioSource>(); sound.playOnAwake = false; sound.spatialBlend = 1f; sound.minDistance = 8f; sound.maxDistance = 400f;
            aim = new V2(f.x, f.z) * 120f; upAt = Time.time; told = false;
            ControlHints.Used(Hint.Mortar);
            Toast.Show("Setting up the mortar"); Plugin.Rumble(0.25f, 0.1f, 60);
            Log("set up at " + p.ToString("F0") + ", " + left + " shells, round " + round.name + ", its own blast " + own + ", ours " + M.Damage + " damage over " + M.Blast + " m");
        }

        // An arm's length in front of you: firm, nearly flat ground with open sky.
        static string Spot(out Vector3 p)
        {
            var a = LocalPlayer.actor; var f = LocalPlayer.controller.FacingDirection(); f.y = 0f; f = f.sqrMagnitude < 0.01f ? a.transform.forward : f.normalized;
            var chest = a.Position() + Vector3.up; RaycastHit h; float reach = 1.4f; p = Vector3.zero;
            if (Physics.Raycast(chest, f, out h, reach + 0.6f, Level, QueryTriggerInteraction.Ignore)) return "No room for the mortar here";
            if (!Physics.Raycast(chest + f * reach, Vector3.down, out h, 2.5f, Level, QueryTriggerInteraction.Ignore)) return "No room for the mortar here";
            if (h.normal.y < M.SlopeUp) return "Too steep for the mortar";
            if (WaterLevel.IsInWater(h.point)) return "The mortar can't stand in water";
            p = h.point;
            return Physics.Raycast(p + Vector3.up, Vector3.up, M.Headroom, Level, QueryTriggerInteraction.Ignore) ? "The mortar needs open sky above it" : null;
        }

        static void PackUp()
        {
            if (go == null) return;
            Remove();
            var who = SquadRoles.MortarTo(M.CarrierRange);
            Toast.Show(who == LocalPlayer.actor ? "You carry the mortar" : who.name + " carries the mortar"); Plugin.Rumble(0.15f, 0.05f, 40);
            Log("packed up, " + (who == LocalPlayer.actor ? "you carry" : who.name + " carries") + " it, " + left + " shells left");
        }
        static void Remove() { if (go != null) UnityEngine.Object.Destroy(go); go = null; sound = null; }

        // The control prompt's words (Hud), null = Use does something else here.
        internal static string Prompt { get { return atHand ? left > 0 ? "Use the mortar" : "Pack up the mortar" : null; } }

        // Revive, the beacon, a radar, a seat you look at and the game's own prompt come first.
        static bool Near()
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (go == null || !Ready || !Offered || Showing || a == null || a.dead || c == null || a.IsSeated() || !c.inputEnabled || !Wheels.CanOpen() || Plugin.WheelOpen || Kit.AnyOpen || MenuNav.MenuMode || GameManager.IsPaused()) return false;
            if (Revive.Prompt != null || Beacon.Prompt != null || RadarSabotage.Prompt != null || hoverSeat.GetValue(c) as Seat != null || KeyboardGlyphGenerator.instance != null && !KeyboardGlyphGenerator.IsHidden()) return false;
            var cam = c.fpCamera.transform; var feet = a.Position();
            return BeaconModel.AtHand(Flat(At, feet), At.y - feet.y, Vector3.Angle(cam.forward, At + Vector3.up * 0.8f - cam.position));
        }

        // Squad wheel, under Support.
        internal static void AddItems(List<WheelItem> items)
        {
            if (!Offered) return;
            string icon = TacticalArt.Art(SquadRolesModel.Icon(SquadJob.Mortar));
            if (go == null)
            {
                string why = Why();
                items.Add(new WheelItem("Mortar", SetUp, "Sets it up in front of you, " + left + " shells. Stand next to it and press Use to aim") { Name = "Set up the mortar", Sub = why ?? "", Enabled = why == null, Badge = left.ToString(), Icon = icon });
                return;
            }
            var a = LocalPlayer.actor;
            bool here = a != null && !a.dead && !a.IsSeated() && Flat(At, a.Position()) <= BeaconModel.PickUpRange;
            string far = here ? "" : "It is " + Distance.ToString("0") + " m away";
            bool usable = here && Ready && left > 0;
            items.Add(new WheelItem("Aim", () => TryOpen(), "Look through the sight") { Name = "Use the mortar", Sub = !here ? far : left <= 0 ? "No shells left" : "Still setting up", Enabled = usable, Badge = left.ToString(), Icon = icon });
            items.Add(new WheelItem("Pack", PackUp, "The mortarman carries it again, or you do when nobody is near") { Name = "Pack up the mortar", Sub = far, Enabled = here, Icon = IconId.Undo2 });
        }

        // ================================================================ the round: the game's own
        static GameObject round; static float gravity; static string own; static AudioClip bang; static float loud = 1f; static AudioSource sound;
        static bool LoadRound()
        {
            if (round != null) return true;
            foreach (var v in ActorManager.instance.defaultVehiclePrefabs)
            {
                if (v == null) continue;
                foreach (var w in v.GetComponentsInChildren<Mortar>(true))
                {
                    var p = w != null && w.configuration != null ? w.configuration.projectilePrefab : null;
                    var e = p != null ? p.GetComponent<ExplodingProjectile>() : null;
                    if (e == null || round != null && p.name.IndexOf("Mortar", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    round = p; own = e.explosionConfiguration.damage.ToString("0") + " over " + e.explosionConfiguration.damageRange.ToString("0.0") + " m";
                    gravity = Mathf.Max(1f, -Physics.gravity.y * e.configuration.gravityMultiplier);
                    var s = w.GetComponent<AudioSource>(); bang = s != null ? s.clip : null; loud = s != null ? s.volume : 1f;
                }
            }
            return round != null;
        }

        class Shot { public Projectile P; public float At, Flight; public Vector3 Target, Last; public bool Hit; }
        static readonly List<Shot> shots = new List<Shot>();
        static Shot ride;                                        // the one the camera follows

        static Vector3 Muzzle { get { return go.transform.TransformPoint(V(RoleGearModel.MortarMuzzle)); } }

        static Vector3 Launch(Vector3 from, Vector3 to, out float time)
        {
            float up, across; var d = to - from; float dy = d.y; d.y = 0f;
            M.Solve(d.magnitude, dy, gravity, out up, out across, out time);
            return d.normalized * across + Vector3.up * up;
        }

        // The way up has to be free. The way down ends on whatever the sight shows from above.
        static bool Blocked(Vector3 from, Vector3 v)
        {
            var p = from; float dt = v.y / gravity / 12f;
            for (int i = 0; i < 12; i++)
            {
                var q = p + v * dt + Vector3.down * (0.5f * gravity * dt * dt); v.y -= gravity * dt;
                if (Physics.Linecast(p, q, Level, QueryTriggerInteraction.Ignore)) return true;
                p = q;
            }
            return false;
        }

        static void Fire()
        {
            var me = LocalPlayer.actor; var from = Muzzle; float time;
            float spread = M.Spread(Flat(target, At)); var off = UnityEngine.Random.insideUnitCircle * spread;
            var to = target + new Vector3(off.x, 0f, off.y);
            var v = Launch(from, to, out time);
            var g = UnityEngine.Object.Instantiate(round, from, Quaternion.LookRotation(v));
            var p = g.GetComponent<ExplodingProjectile>();
            p.configuration.speed = v.magnitude; p.configuration.inheritVelocity = false; p.configuration.lifetime = time + 5f;
            p.explosionConfiguration = Blast(); p.armorDamage = Vehicle.ArmorRating.AntiTank;
            g.transform.localScale *= 1.5f;                      // a larger burst to go with it
            p.killCredit = me; p.sourceWeapon = null;            // no weapon: it starts by itself in Start
            if (g.GetComponentInChildren<TrailRenderer>(true) == null) Trail(g);
            left--; firedAt = Time.time; turnTo = turn = Vector2.zero; turnedAt = -99f;
            var s = new Shot { P = p, At = Time.time, Flight = time, Target = to, Last = from };
            shots.Add(s); ride = s;
            me.Highlight();                                      // as any loud shot
            if (bang != null) { GameManager.UpdateSoundOutputGroupCombat(sound, 1f, true); sound.pitch = UnityEngine.Random.Range(0.95f, 1.05f); sound.PlayOneShot(bang, loud); }
            Plugin.Rumble(0.7f, 0.5f, 160);
            Puff(from, v.normalized);
            Log("fired at " + target.ToString("F0") + ", " + Flat(target, At).ToString("0") + " m, " + time.ToString("0.0") + " s, " + left + " left");
        }

        // ---------- the blast ----------
        static ExplodingProjectile.ExplosionConfiguration Blast()
        {
            const float k = M.Full / M.Blast, down = -1f / (1f - k);
            var fall = new AnimationCurve(new Keyframe(0f, 1f, 0f, 0f), new Keyframe(k, 1f, 0f, down), new Keyframe(1f, 0f, down, 0f));      // MortarModel.Force
            return new ExplodingProjectile.ExplosionConfiguration
            {
                damage = M.Damage, damageRange = M.Blast, damageFalloff = fall,
                balanceDamage = M.Damage, balanceRange = M.Blast * 1.4f, balanceFalloff = fall, force = M.Damage,
            };
        }

        // Who was near before it went off, for the vehicles' share and for the log.
        class Before { public Shot S; public Vector3 At; public readonly Dictionary<Actor, float> Men = new Dictionary<Actor, float>(); public readonly Dictionary<Vehicle, float> Cars = new Dictionary<Vehicle, float>(); }
        static Before Look(Shot s, Vector3 at)
        {
            var b = new Before { S = s, At = at };
            foreach (var a in ActorManager.instance.actors) if (a != null && !a.dead && !a.fallenOver && Vector3.Distance(a.CenterPosition(), at) < M.Blast) b.Men[a] = a.health;
            foreach (var v in ActorManager.instance.vehicles) if (v != null && !v.dead && v.gameObject.activeInHierarchy && Vector3.Distance(v.transform.position, at) < M.Blast + 15f) b.Cars[v] = v.health;
            return b;
        }
        static void Landed(Before b)
        {
            string cars = "";
            foreach (var c in b.Cars)
            {
                var v = c.Key; if (v == null) continue;
                float gap = Gap(v, b.At); bool armored = v.armorDamagedBy == Vehicle.ArmorRating.AntiTank;
                float more = M.VehicleDamage(gap, v.maxHealth, armored) - (c.Value - v.health);       // the game's own blast has taken its part
                if (gap >= M.Blast) continue;
                if (!v.dead && more > 0f) v.Damage(new DamageInfo(DamageInfo.DamageSourceType.Explosion, LocalPlayer.actor, null) { healthDamage = more, isSplashDamage = true, point = v.transform.position });
                cars += ", " + v.name.Replace("(Clone)", "").Trim() + (armored ? " (armored)" : "") + " " + gap.ToString("0.0") + " m: " + c.Value.ToString("0") + " -> " + v.health.ToString("0") + " of " + v.maxHealth.ToString("0");
            }
            int dead = b.Men.Keys.Count(a => a == null || a.dead), hurt = b.Men.Count(a => a.Key != null && !a.Key.dead && a.Key.health < a.Value - 0.5f);
            Log("hit at " + b.At.ToString("F0") + ", " + Flat(b.At, b.S.Target).ToString("0.0") + " m off; soldiers in the blast " + b.Men.Count + ": " + dead + " killed, " + hurt + " hurt" + cars);
        }
        static float Gap(Vehicle v, Vector3 at)
        {
            float best = Vector3.Distance(v.transform.position, at);
            foreach (var c in Minefields.Hull(v))
            {
                if (c == null || !c.enabled) continue;
                var mesh = c as MeshCollider;                    // ClosestPoint doesn't work on a hollow mesh
                best = Mathf.Min(best, Vector3.Distance(mesh != null && !mesh.convex ? c.bounds.ClosestPoint(at) : c.ClosestPoint(at), at));
            }
            return best;
        }

        static void Trail(GameObject g)
        {
            var sh = Shader.Find("Sprites/Default"); if (sh == null) return;
            var t = g.AddComponent<TrailRenderer>();
            t.material = new Material(sh); t.time = 0.5f; t.startWidth = 0.22f; t.endWidth = 0f; t.minVertexDistance = 0.5f;
            t.startColor = Theme.White(0.55f); t.endColor = Theme.White(0f);
        }

        static void Shots()
        {
            foreach (var s in shots.ToList())
            {
                if (!s.Hit)
                {
                    if (s.P == null || !s.P.enabled) { s.Hit = true; if (s.P != null) s.Last = s.P.transform.position; continue; }
                    s.Last = s.P.transform.position;
                }
                else if (Time.time - s.At > s.Flight + 1.5f && s != ride) shots.Remove(s);
            }
        }

        // ---------- flash and smoke at the muzzle: soft round sprites that grow and thin out ----------
        class Cloud { public Transform T; public Material Mat; public Vector3 Way; public float Size; }
        static readonly List<Cloud> clouds = new List<Cloud>(); static float puffAt = -9f; static Light flash; static Texture2D soft;
        const float PuffSeconds = 1.4f;
        static void Puff(Vector3 at, Vector3 way)
        {
            ClearPuff(); puffAt = Time.time;
            flash = new GameObject("Reloaded mortar flash").AddComponent<Light>();
            flash.transform.position = at + way * 0.3f; flash.range = 14f; flash.intensity = 5f; flash.color = Theme.Warning;
            var sh = Shader.Find("Sprites/Default"); if (sh == null) return;
            if (soft == null)
            {
                soft = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) soft.SetPixel(x, y, Theme.White(Mathf.SmoothStep(1f, 0f, new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f)));
                soft.Apply();
            }
            for (int i = 0; i < 7; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "Reloaded mortar smoke"; q.transform.position = at;
                var r = q.GetComponent<Renderer>(); r.material = new Material(sh) { mainTexture = soft }; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                clouds.Add(new Cloud { T = q.transform, Mat = r.material, Way = way * UnityEngine.Random.Range(0.8f, 3f) + UnityEngine.Random.insideUnitSphere * 0.8f, Size = UnityEngine.Random.Range(0.5f, 1.1f) });
            }
        }
        static void ClearPuff()
        {
            foreach (var c in clouds) { if (c.T != null) UnityEngine.Object.Destroy(c.T.gameObject); if (c.Mat != null) UnityEngine.Object.Destroy(c.Mat); }
            clouds.Clear();
            if (flash != null) UnityEngine.Object.Destroy(flash.gameObject); flash = null;
        }
        static void Smoke()
        {
            if (clouds.Count == 0 && flash == null) return;
            float t = Time.time - puffAt, k = t / PuffSeconds;
            if (k >= 1f) { ClearPuff(); return; }
            if (flash != null) flash.intensity = 5f * Mathf.Clamp01(1f - t / 0.12f);
            var cam = LocalPlayer.controller != null ? LocalPlayer.controller.GetActiveCamera() : null;
            foreach (var c in clouds)
            {
                if (c.T == null) continue;
                c.T.position += c.Way * Time.deltaTime * (1f - k);
                c.T.localScale = Vector3.one * c.Size * (0.35f + 1.8f * Mathf.Sqrt(k));
                if (cam != null) c.T.rotation = cam.transform.rotation;
                c.Mat.color = Theme.White(0.5f * (1f - k) * (1f - k));
            }
        }

        // ================================================================ the views
        static Camera shot, map; static MortarPhase phase; static float t, enter;      // t = seconds into the phase
        static float hp; static bool stance;
        static V2 aim; static Vector3 target, north, east; static bool hasTarget, blocked; static float ground, half, firedAt = -99f, warnAt = -99f; static int close;
        static bool trigger; static string note; static float noteUntil;
        static Vector3 backFrom; static Quaternion backTurn; static Vector3 viewAt; static float recoil = -9f;

        static bool TryOpen()
        {
            if (Showing || !Offered || go == null || !Ready || left <= 0 || GameManager.gameOver || InputScope.Paused || MenuNav.MenuMode || Kit.AnyOpen || LoadoutUi.IsOpen()) return false;
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (a == null || a.dead || c == null || a.IsSeated() || !c.inputEnabled || c.inPhotoMode || SquadSwitch.Awkward(a) || ImInsertion.Riding || SquadTakeover.Running || SquadSwitch.Gliding || Pda.Showing || So05Drones.Piloting || So05Drones.FeedShowing) { Toast.Show("Not right now", 2f); return false; }
            try { Open(a, c); return true; }
            catch (Exception e) { Fail(e); return false; }
        }

        static void Open(Actor a, FpsActorController c)
        {
            if (!LoadRound()) throw new Exception("no mortar round");
            Showing = true; hp = a.health; trigger = true; note = null; warnAt = -99f; half = M.HalfWide;
            stance = c.allowChangeStance; c.allowChangeStance = false;
            shot = SkyView.Cam(shot, "Reloaded mortar shot"); map = SkyView.Cam(map, "Reloaded mortar sight");
            map.fieldOfView = PdaModel.Fov; map.useOcclusionCulling = false; map.nearClipPlane = 1f;
            shot.fieldOfView = 60f; shot.nearClipPlane = 0.05f; shot.farClipPlane = Mathf.Max(shot.farClipPlane, 1500f);
            // Up in the sight is where you were looking when you bent over it.
            north = c.FacingDirection(); north.y = 0f; north = north.sqrMagnitude < 0.01f ? go.transform.forward : north.normalized;
            east = Vector3.Cross(Vector3.up, north);
            ground = At.y;
            SkyView.On(map);
            Turn(); Stand();
            Go(MortarPhase.Enter); enter = M.EnterFirst;
            Use(shot, false); Shoulder(1f);
            Log("sight opened");
        }

        static void Use(Camera cam, bool earsAlong)
        {
            var c = LocalPlayer.controller;
            if (c.GetActiveCamera() != cam) c.SetOverrideCamera(cam, CameraRenderOptions.DefaultThirdPerson);
            if (cam == map) { map.clearFlags = CameraClearFlags.SolidColor; map.backgroundColor = Theme.Background; }
            else { shot.clearFlags = CameraClearFlags.Skybox; shot.backgroundColor = RenderSettings.fogColor; }     // set to Depth by the call above
            SkyView.Ears(earsAlong);
        }

        internal static void Close(string why)
        {
            if (!Showing) return;
            Showing = false; ride = null;
            SkyView.Off();
            var c = LocalPlayer.controller;
            if (c != null)
            {
                c.allowChangeStance = stance;
                if (shot != null) c.CancelOverrideCameraIfSetTo(shot);
                if (map != null) c.CancelOverrideCameraIfSetTo(map);
                SkyView.Ears(true);
            }
            Hands(false);
            SkyView.HoldInputs();
            if (why != null) Toast.Show(why, 2.5f);
            Log("sight closed" + (why != null ? ": " + why : ""));
        }

        static void Go(MortarPhase p)
        {
            phase = p; t = 0f;
            if (p == MortarPhase.Sight) { Hands(false); Use(map, false); Aim(1f); SkyView.Look(true); ride = null; }
        }

        // ---------- the soldier at the tube ----------
        // The tube turns to the target; it only does so while you look elsewhere.
        static void Turn()
        {
            var d = new Vector3(aim.X, 0f, aim.Y);
            if (d.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(d);
        }
        // He steps to the right of the tube, facing the muzzle, when there is room. Otherwise he stays where he is.
        static void Stand()
        {
            var a = LocalPlayer.actor; RaycastHit h;
            var p = go.transform.TransformPoint(new Vector3(0.55f, 0f, 0f));
            if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out h, 2f, Level, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.point.y - At.y) > 0.5f) return;
            if (Physics.CheckCapsule(h.point + Vector3.up * 0.6f, h.point + Vector3.up * 1.5f, 0.3f, Level, QueryTriggerInteraction.Ignore)) return;
            if (Physics.Linecast(a.CenterPosition(), h.point + Vector3.up * 0.9f, Level, QueryTriggerInteraction.Ignore)) return;
            var look = At + go.transform.forward * 1.1f - h.point; look.y = 0f;
            ImInsertion.Put(a, h.point, Quaternion.LookRotation(look));
        }

        static Transform hand; static GameObject shell;
        static bool InReach { get { return Flat(LocalPlayer.actor.Position(), At) < 0.9f; } }
        static void Hands(bool on)
        {
            if (!on)
            {
                Pda.Hand(LocalPlayer.actor, null);
                if (hand != null) UnityEngine.Object.Destroy(hand.gameObject);
                if (shell != null) UnityEngine.Object.Destroy(shell);
                hand = null; shell = null;
                return;
            }
            if (hand != null || !InReach) return;
            hand = new GameObject("Reloaded mortar hand").transform;
            shell = RoleGear.Prop(RoleGearModel.BuildShell(), "Reloaded mortar round", At, Quaternion.identity);
            Pda.Hand(LocalPlayer.actor, hand);
        }
        // k: -1 = he takes the round from the crate, 1 = over the muzzle, 0 = in the tube (MortarModel.Round).
        static void Hold(float k, bool dropped)
        {
            if (hand == null) return;
            var tilt = go.transform.TransformDirection(V(RoleGearModel.MortarTilt)); var right = go.transform.right;
            Vector3 over = Muzzle + tilt * 0.12f, crate = go.transform.TransformPoint(new Vector3(0.42f, 0.62f, 0.5f));
            Vector3 foot; Vector3 nose = tilt;
            if (dropped) foot = Muzzle - tilt * 0.42f * (1f - k) + tilt * 0.12f * k;
            else { float s = (k + 1f) / 2f; foot = Vector3.Lerp(crate, over, s) + Vector3.up * 0.18f * Mathf.Sin(Mathf.PI * s); nose = Vector3.Slerp(Vector3.up, tilt, s); }
            shell.transform.position = foot; shell.transform.rotation = Quaternion.FromToRotation(Vector3.up, nose);
            shell.SetActive(!dropped || k > 0.01f);
            // The hand lets go at the muzzle and pulls away.
            var grip = foot + nose * 0.2f + right * 0.05f;
            if (dropped && k < 0.6f) grip = Vector3.Lerp(grip, Muzzle + right * 0.32f - Vector3.up * 0.25f, 1f - k / 0.6f);
            hand.position = grip;
            hand.rotation = Quaternion.LookRotation(-right, nose);
        }

        // ---------- the camera ----------
        // Behind the tube on its free side: the soldier on the right, the way it fires ahead.
        static void ShoulderPose(out Vector3 p, out Quaternion q)
        {
            var look = go.transform.TransformPoint(new Vector3(0.15f, 1.15f, 0.25f)); p = go.transform.TransformPoint(new Vector3(-1.35f, 1.45f, -2.1f));
            RaycastHit h; var way = p - look;
            if (Physics.SphereCast(look, 0.2f, way.normalized, out h, way.magnitude, Level, QueryTriggerInteraction.Ignore)) p = look + way.normalized * Mathf.Max(0.5f, h.distance - 0.1f);
            q = Quaternion.LookRotation(look - p);
        }
        // away: 1 = the whole scene, 0 = at the eyepiece.
        static void Shoulder(float away)
        {
            Vector3 p; Quaternion q; ShoulderPose(out p, out q);
            var eye = go.transform.TransformPoint(new Vector3(-0.10f, 1.02f, 0.02f)); var close = eye - go.transform.forward * 0.12f + Vector3.up * 0.03f;
            p = Vector3.Lerp(close, p, away); q = Quaternion.Slerp(Quaternion.LookRotation(go.transform.forward), q, away);
            float r = Time.time - recoil;
            if (r < 0.5f) p += UnityEngine.Random.insideUnitSphere * 0.05f * Mathf.Exp(-9f * r);
            shot.transform.position = p; shot.transform.rotation = q;
        }

        // From where the hit is best seen: short of it, or whichever side has a free view.
        static Vector3 ViewOf(Vector3 at)
        {
            var back = At - at; back.y = 0f; back = back.normalized; var from = at + Vector3.up * 1.5f;
            foreach (float turn in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, -150f })
            {
                var p = at + Quaternion.Euler(0f, turn, 0f) * back * M.ViewBack + Vector3.up * M.ViewUp;
                if (!Physics.Linecast(from, p, Level, QueryTriggerInteraction.Ignore)) return p;
            }
            return at + back * 5f + Vector3.up * 35f;
        }

        // Right stick or mouse turns the camera around the round, on top of its own way.
        static Vector2 turnTo, turn; static float turnedAt = -99f;      // degrees: x to the right, y up over it
        static bool Turned { get { return turn.sqrMagnitude > 0.01f; } }
        static void Steer(Gamepad pad, bool on, bool kb)
        {
            float dt = Time.deltaTime; var add = Vector2.zero;
            var rs = on ? pad.RightStick : Vector2.zero; float m = rs.magnitude;
            if (m > M.TurnDeadzone) add = rs / m * (Mathf.Min(1f, (m - M.TurnDeadzone) / (1f - M.TurnDeadzone)) * M.TurnPerSecond * dt);
            if (kb) add += new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * M.TurnPerMouse;
            if (add.sqrMagnitude > 1e-6f)
            {
                turnedAt = Time.time;
                turnTo.x += add.x; turnTo.y = Mathf.Clamp(turnTo.y - (Plugin.Instance.InvertLook ? -add.y : add.y), -90f, 90f);     // up = you look up, as everywhere
            }
            turn = Vector2.Lerp(turn, turnTo, 1f - Mathf.Exp(-12f * dt));
        }
        static Vector3 Around(Vector3 mid, Vector3 at, float settle)
        {
            if (!Turned) return at;
            var d = at - mid; var o = V(M.Orbit(new V3(d.x, d.y, d.z), turn.x, turn.y, settle));
            // Not into a wall or a hillside.
            var from = mid + Vector3.up * settle; var way = mid + o - from; RaycastHit h;
            if (Physics.SphereCast(from, 0.3f, way.normalized, out h, way.magnitude, Level, QueryTriggerInteraction.Ignore)) return from + way.normalized * Mathf.Max(1f, h.distance - 0.2f);
            return mid + o;
        }

        static void Chase()
        {
            var s = ride; var f = s.Target - At; f.y = 0f; f = f.normalized;
            float age = Time.time - s.At, up = Mathf.Sqrt(2f * gravity * M.Apex);
            float rise = s.Hit || s.P == null ? -1f : s.P.velocity.y / up;
            var chase = s.Last - f * M.ChaseBack + Vector3.up * M.ChaseUp(rise);
            Vector3 p; Quaternion q; ShoulderPose(out p, out q);
            float leave = M.Smooth(age / M.ChaseIn), settle = M.Settle(s.Flight - age);
            var at = Vector3.Lerp(Vector3.Lerp(p, chase, leave), viewAt, settle);
            var mid = Vector3.Lerp(s.Last, s.Target, settle);
            at = Around(mid, at, settle);
            var look = mid - at;
            shot.transform.position = at;
            if (look.sqrMagnitude > 0.01f) shot.transform.rotation = Quaternion.Slerp(shot.transform.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-14f * Time.deltaTime));
        }

        // ================================================================ per frame (Plugin.Update, after the PDA)
        internal static void Tick()
        {
            try
            {
                var now = GameModeBase.activeGameMode as SpecOpsMode;
                if (!ReferenceEquals(now, match))
                {
                    if (Showing) Close(null);
                    match = now; broken = false; left = M.Shells; Remove(); ClearPuff(); shots.Clear(); round = null; bang = null; firedAt = -99f;
                }
                Smoke();
                if (now == null) { atHand = false; return; }
                Shots();
                atHand = Near();
                if (grab.Update(atHand, SteelInput.GetButton(KB.Use))) { atHand = false; if (left > 0) TryOpen(); else PackUp(); return; }
                if (go != null && !told && Ready) { told = true; Toast.Show("Mortar ready, " + left + " shells"); }
                if (Showing) View();
            }
            catch (Exception e) { Fail(e); }
        }

        static bool Pressed(Btn b, KeyCode k)
        {
            var pad = Plugin.Pad;
            if (pad != null && pad.Connected && pad.Pressed(b)) { pad.Consume(b); return true; }
            return Application.isFocused && k != KeyCode.None && Input.GetKeyDown(k);
        }

        static void View()
        {
            var a = LocalPlayer.actor; var c = LocalPlayer.controller;
            if (a == null || c == null || a.dead || GameManager.gameOver || go == null) { Close(null); return; }
            if (a.health < hp - 0.5f) { Close("You're hit!"); return; }
            hp = a.health;
            if (a.IsSeated() || a.fallenOver || Kit.AnyOpen || LoadoutUi.IsOpen() || c.GetActiveCamera() != (phase == MortarPhase.Sight ? map : shot)) { Close(null); return; }
            if (InputScope.Paused || MenuNav.MenuMode) { trigger = true; return; }
            Plugin.EnsurePolled();
            var pad = Plugin.Pad; bool on = pad != null && pad.Connected, kb = Application.isFocused;
            bool pull = on && pad.RTHeld || kb && Input.GetMouseButton(0), fire = pull && !trigger; trigger = pull;
            if (Pressed(Btn.B, KeyCode.E)) { Close(null); return; }
            if (Pressed(Btn.Y, KeyCode.G)) { Close(null); PackUp(); return; }
            t += Time.deltaTime;
            SkyView.Look(false);
            if (phase == MortarPhase.Sight) { Sight(pad, on, kb, fire); return; }

            // One press ends the ride: straight back to the sight.
            if (M.CanSkip(phase) && (fire || Pressed(Btn.A, KeyCode.Space) || Pressed(Btn.X, KeyCode.None))) { if (left > 0) Go(MortarPhase.Sight); else Close("No shells left"); return; }
            switch (phase)
            {
                case MortarPhase.Enter:
                    if (enter > M.EnterFirst) { Hands(true); Hold(M.Round(t / (enter - M.Dolly) * M.LiftUntil * 0.9f), false); }      // he takes the next round
                    Shoulder(1f - M.Smooth((t - (enter - M.Dolly)) / M.Dolly));
                    if (t >= enter) Go(MortarPhase.Sight);
                    break;
                case MortarPhase.Drop:
                    Hands(true); Hold(M.Round(t), t > M.LiftUntil); Shoulder(1f);
                    if (t < M.FireAt) break;
                    recoil = Time.time; Hands(false); Fire(); viewAt = ViewOf(ride.Target);
                    Go(MortarPhase.Fly); Use(shot, true);
                    break;
                case MortarPhase.Fly:
                    Steer(pad, on, kb); Chase();
                    if (ride.Hit) { viewAt = Flat(ride.Last, ride.Target) > 6f ? ViewOf(ride.Last) : viewAt; Go(MortarPhase.Impact); }
                    else if (t > ride.Flight + 4f) Back();            // never seen to land
                    break;
                case MortarPhase.Impact:
                {
                    Steer(pad, on, kb);
                    float k = 1f - Mathf.Exp((Turned ? -12f : -4f) * Time.deltaTime);
                    var from = Around(ride.Last, ride.Last + Quaternion.Euler(0f, 3f * t, 0f) * (viewAt - ride.Last), 1f);       // a slow drift around it
                    shot.transform.position = Vector3.Lerp(shot.transform.position, from, k);
                    shot.transform.rotation = Quaternion.Slerp(shot.transform.rotation, Quaternion.LookRotation(ride.Last + Vector3.up - shot.transform.position), k);
                    if (M.ImpactOver(t, Time.time - turnedAt)) Back();
                    break;
                }
                case MortarPhase.Back:
                {
                    Vector3 p; Quaternion q; ShoulderPose(out p, out q);
                    float far = Flat(backFrom, p), k = M.Smooth(t / M.BackSeconds(far));
                    var at = Vector3.Lerp(backFrom, p, k) + Vector3.up * (4f * k * (1f - k) * M.BackLift(far));
                    shot.transform.position = at;
                    var look = go.transform.TransformPoint(new Vector3(0.15f, 1.15f, 0.25f)) - at;
                    shot.transform.rotation = Quaternion.Slerp(backTurn, Quaternion.LookRotation(look), M.Smooth(2f * k));
                    if (t < M.BackSeconds(far)) break;
                    if (left <= 0) { Close("No shells left"); break; }
                    SkyView.Ears(false); ride = null;
                    Go(MortarPhase.Enter); enter = M.EnterReload; Shoulder(1f);
                    break;
                }
            }
        }

        static void Back() { backFrom = shot.transform.position; backTurn = shot.transform.rotation; Go(MortarPhase.Back); }

        // ================================================================ the sight
        static void Sight(Gamepad pad, bool on, bool kb, bool fire)
        {
            float dt = Time.unscaledDeltaTime;
            bool closer = on && pad.LTHeld || kb && Input.GetMouseButton(1);
            half = Mathf.Lerp(half, closer ? M.HalfClose : M.HalfWide, 1f - Mathf.Exp(-9f * dt));
            var ls = on ? pad.LeftStick : Vector2.zero;
            if (on && pad.RightStick.sqrMagnitude > ls.sqrMagnitude) ls = pad.RightStick;
            if (kb)
            {
                if (Input.GetKey(KeyCode.W)) ls.y += 1f; if (Input.GetKey(KeyCode.S)) ls.y -= 1f;
                if (Input.GetKey(KeyCode.D)) ls.x += 1f; if (Input.GetKey(KeyCode.A)) ls.x -= 1f;
            }
            var v = PdaModel.Pan(ls.x, ls.y, dt, half * M.PanShare, 0.1f);
            if (kb) v = v + new V2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * (half * 0.03f);
            if (v.Length > 0f) { var w = east * v.X + north * v.Y; aim = aim + new V2(w.x, w.z); warnAt = -99f; }
            aim = M.Keep(aim, new V2(north.x, north.z) * M.RangeMin);
            Aim(1f - Mathf.Exp(-6f * dt));

            if (!fire || t < M.IrisSeconds) return;
            if (!hasTarget) { Say("Nothing to aim at there"); return; }
            if (Time.time - firedAt < M.Reload) { Say("Not loaded yet"); return; }
            if (blocked) { Say("Something is in the way of the round"); return; }
            if (close > 0 && Time.time - warnAt > M.WarnSeconds) { warnAt = Time.time; Say("Friendly soldiers there. Fire again if you mean it"); Plugin.Rumble(0.3f, 0.3f, 120); return; }
            warnAt = -99f; note = null;
            Turn(); Stand();
            Go(MortarPhase.Drop); Use(shot, false); Shoulder(1f);
        }
        static void Say(string s) { note = s; noteUntil = Time.time + M.WarnSeconds; }

        static void Aim(float follow)
        {
            float up = PdaModel.Height(half); float x = At.x + aim.X, z = At.z + aim.Y;
            var from = new Vector3(x, ground + Mathf.Max(up, 200f), z); RaycastHit h, w;
            hasTarget = Physics.Raycast(from, Vector3.down, out h, 3000f, Level, QueryTriggerInteraction.Ignore);
            if (WaterLevel.Raycast(new Ray(from, Vector3.down), out w) && (!hasTarget || w.distance < h.distance)) { h = w; hasTarget = true; }
            target = hasTarget ? h.point : new Vector3(x, ground, z);
            ground = Mathf.Lerp(ground, target.y, follow);
            map.transform.position = new Vector3(x, ground + up, z); map.transform.rotation = Quaternion.LookRotation(Vector3.down, north); map.farClipPlane = up + 600f;
            float time; blocked = hasTarget && Blocked(Muzzle, Launch(Muzzle, target, out time));
            float danger = M.Danger(Flat(target, At)); int team = LocalPlayer.actor.team;
            close = ActorManager.instance.actors.Count(a => a != null && !a.dead && a.team == team && Vector3.Distance(a.Position(), target) < danger);
        }

        // ================================================================ on the screen (IMGUI, tokens; the PDA's drawing helpers)
        static float scale;
        static Vector2 P(Vector3 w) { var s = map.WorldToScreenPoint(w); return new Vector2(s.x / scale, (Screen.height - s.y) / scale); }
        static float Px(float metres) { return metres / half * Screen.height / scale / 2f; }

        internal static void DrawGui()
        {
            if (!Showing || Event.current.type != EventType.Repaint) return;
            try { Draw(); }
            catch (Exception e) { Fail(e); }
        }

        // Black everywhere but a round hole.
        static void Mask(Vector2 mid, float r, float w, float h)
        {
            float far = w + h;
            GUI.DrawTexture(new Rect(mid.x - far, mid.y - far, 2f * far, 2f * far), Pda.white, ScaleMode.StretchToFill, true, 0, Theme.Shadow(1f), far - Mathf.Max(0.5f, r), far);
        }

        static void Draw()
        {
            Pda.Styles();
            scale = Screen.height / Tokens.ReferenceHeight;
            var old = GUI.matrix; var oldC = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale; var mid = new Vector2(w / 2f, h / 2f);
            var hints = new List<KeyValuePair<string, string>>();
            if (phase == MortarPhase.Sight) { Scope(mid, w, h); SightHints(hints); }
            else
            {
                // The eyepiece closes as you bend over it.
                float open = phase == MortarPhase.Enter ? 1f - M.Iris(t - (enter - M.IrisSeconds)) : 1f;
                if (open < 1f) Mask(mid, open * (w + h) / 2f, w, h);
                if (phase == MortarPhase.Fly) Pda.Label(new Vector2(mid.x, h * 0.84f), "Impact in " + Mathf.Max(0f, ride.Flight - (Time.time - ride.At)).ToString("0.0") + " s", Theme.TextPrimary);
                if (phase == MortarPhase.Fly || phase == MortarPhase.Impact) hints.Add(new KeyValuePair<string, string>("RS|Mouse", "Turn the camera"));
                if (M.CanSkip(phase)) hints.Add(new KeyValuePair<string, string>("A|Space", left > 0 ? "Back to the sight" : "Skip"));
                hints.Add(new KeyValuePair<string, string>("B|E", "Close"));
            }
            GUI.matrix = old; GUI.color = oldC;
            ImguiKit.HintBar(hints);
        }

        static void SightHints(List<KeyValuePair<string, string>> l)
        {
            l.Add(new KeyValuePair<string, string>("RT|Mouse0", "Fire"));
            l.Add(new KeyValuePair<string, string>("LT|Mouse1", "Closer"));
            l.Add(new KeyValuePair<string, string>("Y|G", "Pack up"));
            l.Add(new KeyValuePair<string, string>("B|E", "Close"));
        }

        static void Scope(Vector2 mid, float w, float h)
        {
            var me = LocalPlayer.actor; var team = Tactical.TeamColor(me.team); float r = h * M.Porthole, range = Flat(target, At);
            float size = Pda.IconS * 0.8f;
            bool friends = close > 0; Color sure = !hasTarget || blocked ? Theme.Danger : friends ? Theme.Warning : Theme.TextPrimary;

            // What can be reached from here.
            var tube = P(At);
            foreach (float ring in new[] { M.RangeMin, 100f, 200f, M.RangeMax }) Pda.Ring(tube, Px(ring), ring == M.RangeMin || ring == M.RangeMax ? 2f : 1f, Theme.Alpha(Theme.TextSecondary, 0.5f));
            Pda.Icon(tube, SquadRolesModel.Icon(SquadJob.Mortar), Theme.TextPrimary, size);

            // Enemies your side knows about, with the icon and color of their tags; one for everybody in a vehicle.
            SkyView.drawn.Clear();
            foreach (var e in SkyView.contacts)
            {
                var c = e.Value;
                if (e.Key == null || e.Key.dead || !SkyView.Known(e.Key) || c.Art == null || c.In != null && !SkyView.drawn.Add(c.In)) continue;
                Pda.Icon(P(c.At), c.Art, c.Col, size, Time.time - c.Seen < 1f ? 1f : 0.55f);
            }
            foreach (var a in ActorManager.instance.actors)
                if (a != null && !a.dead && a.team == me.team) Pda.Icon(P(a.Position()), TacticalArt.Friendly, a == me ? Theme.TextPrimary : team, size);

            // Rounds on their way: a ring that closes until they land.
            foreach (var s in shots)
            {
                if (s.Hit) continue;
                float to = s.Flight - (Time.time - s.At); var p = P(s.Target);
                Pda.Ring(p, 6f + Mathf.Max(0f, to) * 12f, 2f, Theme.Accent);
                Pda.Label(new Vector2(p.x, p.y + 10f), Mathf.Max(0f, to).ToString("0") + " s", Theme.Accent);
            }

            // The glass: darker towards the rim.
            for (int i = 0; i < 6; i++) Pda.Ring(mid, r + 1f - i * 9f, 9.5f, Theme.Shadow(0.36f - i * 0.06f));

            // Crosshair to scale, with a gap in the middle and the blast around it.
            float gap = 9f, tick = Px(M.Tick(half));
            foreach (var d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                var side = new Vector2(-d.y, d.x);
                Pda.Line(mid + d * gap, mid + d * r, 3f, Theme.Shadow(0.45f)); Pda.Line(mid + d * gap, mid + d * r, 1.5f, sure);
                int n = 1;
                for (float x = tick; x < r - 24f; x += tick, n++) { float arm = n % 5 == 0 ? 12f : 6f; Pda.Line(mid + d * x - side * arm, mid + d * x + side * arm, 1.5f, sure); }
            }
            Pda.Box(new Rect(mid.x - 2f, mid.y - 2f, 4f, 4f), sure, 2f);
            Pda.Ring(mid, Px(M.Lethal), 2f, sure); Pda.Ring(mid, Px(M.Blast), 1f, Theme.Alpha(sure, 0.5f));      // kills inside, hurts up to here

            // The rim, with the compass around it.
            Mask(mid, r * M.Iris(t), w, h);
            if (t < M.IrisSeconds) return;
            Pda.Ring(mid, r + 10f, 10f, Theme.Surface); Pda.Ring(mid, r, 2f, Theme.TextSecondary);
            float up = Mathf.Atan2(north.x, north.z) * Mathf.Rad2Deg;
            for (int b = 0; b < 360; b += 10)
            {
                float a = (b - up) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); bool big = b % 30 == 0;
                Pda.Line(mid + d * (r - (big ? 16f : 9f)), mid + d * r, big ? 2f : 1f, Theme.TextSecondary);
                if (!big) continue;
                var p = mid + d * (r - 30f); string s = b == 0 ? "N" : b == 90 ? "E" : b == 180 ? "S" : b == 270 ? "W" : b.ToString("000");
                Pda.Label(new Vector2(p.x, p.y - 11f), s, b % 90 == 0 ? Theme.TextPrimary : Theme.TextSecondary);
            }

            // The readings beside the glass.
            float time = 0f; if (hasTarget) Launch(Muzzle, target, out time);
            float wait = M.Reload - (Time.time - firedAt), left0 = mid.x - r - 40f, right0 = mid.x + r + 40f;
            Reading(left0 - 200f, mid.y - 76f, "Range", range.ToString("0") + " m", TextAnchor.MiddleRight);
            Reading(left0 - 200f, mid.y + 4f, "Bearing", M.Bearing(aim).ToString("000") + "°", TextAnchor.MiddleRight);
            Reading(right0, mid.y - 76f, "Time to impact", time.ToString("0.0") + " s", TextAnchor.MiddleLeft);
            Reading(right0, mid.y + 4f, "Shells", left + " of " + M.Shells, TextAnchor.MiddleLeft);

            string say = Time.time < noteUntil ? note : null;
            say = say ?? (!hasTarget ? "Nothing there" : blocked ? "Something is in the way" : friends ? "Friendly soldiers in the blast" : wait > 0f ? "Loading, " + Mathf.CeilToInt(wait) + " s" : "Ready");
            float sw = Pda.note.CalcSize(new GUIContent(say)).x + 2f * Tokens.Space.L; var plate = new Rect(mid.x - sw / 2f, mid.y + r * 0.62f - 5f, sw, 32f);
            Pda.Box(plate, Theme.HudBacking, plate.height / 2f);
            Pda.Text(plate, say, Pda.note, say == "Ready" ? Theme.Success : sure, TextAnchor.MiddleCenter);
        }

        static GUIStyle large;
        static void Reading(float x, float y, string name, string value, TextAnchor how)
        {
            if (large == null) large = new GUIStyle(Pda.body) { fontSize = TS.Heading };
            Pda.Text(new Rect(x, y, 200f, 24f), name, Pda.note, Theme.TextSecondary, how);
            Pda.Text(new Rect(x, y + 24f, 200f, 36f), value, large, Theme.TextPrimary, how);
        }

        // ================================================================ hooks
        internal static class Patches
        {
            // Our round goes off a little above the ground, and vehicles get their full share of it.
            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPrefix]
            static void Blow(ExplodingProjectile __instance, ref Vector3 position, out Before __state)
            {
                __state = null;
                if (shots.Count == 0) return;
                try
                {
                    var s = shots.FirstOrDefault(x => !x.Hit && ReferenceEquals(x.P, __instance)); if (s == null) return;
                    var up = position + Vector3.up * M.Raise;
                    if (!Physics.Linecast(position, up, Level, QueryTriggerInteraction.Ignore)) position = up;
                    __state = Look(s, position);
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Mortar] blast: " + e); }
            }
            [HarmonyPatch(typeof(ExplodingProjectile), "Explode")]
            [HarmonyPostfix]
            static void Blown(Before __state)
            {
                if (__state == null) return;
                try { Landed(__state); } catch (Exception e) { Plugin.Log.LogWarning("[Mortar] blast: " + e); }
            }

            // Use is for the mortar: not for a ladder that happens to be near.
            [HarmonyPatch(typeof(FpsActorController), "UseButtonHeld")]
            [HarmonyPrefix]
            static bool Use() { return !atHand && !grab.Spent; }

            // The seventh squadmate. nAttackers = you and your squad.
            [HarmonyPatch(typeof(SpecOpsMode), "SetDifficultyFlags")]
            [HarmonyPostfix]
            static void Size(ref int ___nAttackers)
            {
                try
                {
                    if (!Configured) return;
                    int n = M.SquadSize(___nAttackers - 1) + 1;
                    if (n != ___nAttackers) Plugin.Log.LogInfo("[Mortar] a mortarman joins: " + (n - 1) + " squadmates");
                    ___nAttackers = n;
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Mortar] squad size: " + e.Message); }
            }
        }
    }
}
