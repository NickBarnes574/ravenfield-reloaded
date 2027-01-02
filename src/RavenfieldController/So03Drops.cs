// SO-03 vehicle drop call-ins for Spec Ops (Nick 16 Dec 22:17 + 22:22 UTC). Rules: So03DropModel (tested).
//
//   Match settings (MatchScreen.DropDefs): Vehicle drops On/Off; up to 3 vehicles for Player 1 (you / the co-op host)
//   and Player 2 (the co-op guest), chosen in the shared vehicle browser (PICK context).
//   In the match: hold LB (squad wheel) -> "Drop: <vehicle>" -> a smoke grenade goes in your grenade slot (your own
//   grenade comes back after the throw, with its ammo) -> where the smoke goes off, after DelaySeconds the vehicle
//   comes down under canopies cloned from the game's own soldier parachute (bigger vehicle, bigger canopies, 2-3 for
//   heavy ones). Helicopters are flown in by a friendly pilot bot instead (native Squad.LandAtPosition, the exfil
//   helicopter's recipe), who lands at the smoke, gets out and follows the player who called it.
//   Switching weapon before throwing cancels (the drop is kept). Each slot is used once per mission.
//
//   Co-op (Nick chose "include co-op guests now"): the host runs every drop (native creation; RavenM sends the
//   vehicle, the pilot and the helicopter to the guest as for any host vehicle/bot). The guest throws its own smoke
//   locally and asks the host through RavenM CoopApi v13 key/value mailbox (So03DropModel.Msg*); the host answers,
//   and lists the vehicles under canopies so the guest draws the same parachutes. No new RavenM packet type.
//
// Safeguards: validate the spot (spawner footprint checks + open sky) right before creating; nothing is consumed when
// a drop is refused; a runtime exception stops drops for the match (logged), vehicles already down stay.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using Ravenfield.SpecOps;
using UnityEngine;

namespace RavenfieldController
{
    internal static class So03Drops
    {
        static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

        // ================================================================ catalog + settings UI
        static Dictionary<string, VehicleInfo> byKey; static float catalogAt = -999f;
        static void Catalog()
        {
            if (byKey != null && Time.realtimeSinceStartup - catalogAt < 5f) return;
            byKey = new Dictionary<string, VehicleInfo>();
            foreach (var x in VehicleCatalog.All()) { var k = VehicleCatalog.Key(x.Info); if (k.Length > 0 && !byKey.ContainsKey(k)) byKey[k] = x.Info; }
            catalogAt = Time.realtimeSinceStartup;
        }
        public static VehicleInfo Find(string key) { if (string.IsNullOrEmpty(key)) return null; Catalog(); VehicleInfo vi; return byKey.TryGetValue(key, out vi) ? vi : null; }
        // The slots for so many vehicles on call: what every squad can use. On our own maps ours come instead (Humvee, a carrier, the Abrams).
        static readonly VehicleSpawner.VehicleSpawnType[] usual = { VehicleSpawner.VehicleSpawnType.JeepMachineGun, VehicleSpawner.VehicleSpawnType.Apc, VehicleSpawner.VehicleSpawnType.Tank };
        internal static string Usual(int count)
        {
            var all = VehicleCatalog.All(); var l = new List<string>();
            foreach (var t in usual.Take(count))
            {
                var x = all.FirstOrDefault(v => !v.Locked && v.MadeFor != null && !v.MadeFor.Turret && v.MadeFor.V == t && KindOf(v.Info) != DropKind.None);
                if (x != null) l.Add(VehicleCatalog.Key(x.Info));
            }
            return So03DropModel.EncodeSlots(l);
        }
        public static string NameOf(string key)
        {
            var vi = Find(key);
            if (vi != null) return VehicleCatalog.Called(vi, MatchScreen.Current != null && MatchScreen.Current.Team == 1 ? 1 : 0);
            int at = key.IndexOf('@');
            return (at > 0 ? key.Substring(0, at) : key) + " (not installed)";
        }

        static string KindName(GameObject prefab) { return SandboxSpawner.Kind(prefab).ToString(); }
        static bool Amphibious(GameObject prefab) { var v = prefab != null ? prefab.GetComponent<Vehicle>() : null; try { return v != null && v.IsAmphibious(); } catch { return false; } }
        // What it is, for its picture and word on the wheels.
        static string Category(VehicleInfo vi)
        {
            var x = vi == null ? null : VehicleCatalog.All().FirstOrDefault(v => v.Info == vi);
            return x != null && x.MadeFor != null && !x.MadeFor.Turret ? x.MadeFor.Category : TacticalIcons.OtherVehicle;
        }
        public static DropKind KindOf(VehicleInfo vi)
        {
            if (vi == null || vi.prefab == null) return DropKind.None;
            return So03DropModel.KindFor(KindName(vi.prefab), Amphibious(vi.prefab));
        }

        public static string Summary(List<string> slots)
        {
            var names = slots.Where(k => k.Length > 0).Select(NameOf).ToList();
            return names.Count == 0 ? "None" : string.Join(", ", names.ToArray());
        }

        // Match settings row: the slots of one player as a menu; a slot opens the vehicle browser.
        public static void EditSlots(int player, List<string> slots, Action<string> save)
        {
            var cur = slots.ToList();
            var items = new List<KeyValuePair<string, Action>>();
            for (int i = 0; i < So03DropModel.MaxSlots; i++)
            {
                int slot = i;
                items.Add(new KeyValuePair<string, Action>("Drop " + (i + 1) + ":  " + (cur[i].Length > 0 ? NameOf(cur[i]) : "Empty"), () => Pick(player, cur, slot, save)));
            }
            for (int i = 0; i < So03DropModel.MaxSlots; i++)
            {
                if (cur[i].Length == 0) continue;
                int slot = i;
                items.Add(new KeyValuePair<string, Action>("Clear drop " + (i + 1) + " (" + NameOf(cur[i]) + ")", () => { cur[slot] = ""; save(So03DropModel.EncodeSlots(cur)); }));
            }
            ActionMenu.Show("Player " + player + " vehicle drops", "Each drop is used once per mission. Ground vehicles come down on parachutes; helicopters are flown in by a friendly pilot.", items);
        }

        static void Pick(int player, List<string> cur, int slot, Action<string> save)
        {
            VehicleBrowser.Instance.ShowPick("PLAYER " + player + " · DROP " + (slot + 1), "Spec Ops  ·  Vehicle drops  ·  Player " + player + "  ·  Drop " + (slot + 1),
                it =>
                {
                    var p = (it.Ref as VehicleInfo)?.prefab;
                    if (p == null) return "Not a vehicle";
                    return So03DropModel.NotDroppable(KindName(p)) ?? (KindOf(it.Ref as VehicleInfo) == DropKind.None ? "Can't be dropped" : null);
                },
                it => { var k = KindOf(it.Ref as VehicleInfo); return k == DropKind.None ? "" : So03DropModel.How(k); },
                it =>
                {
                    if (it == null || it.Restricted || string.IsNullOrEmpty(it.Key)) return false;
                    cur[slot] = it.Key;
                    save(So03DropModel.EncodeSlots(cur));
                    VehicleStore.PushRecent(it.Key);
                    Toast.Show("Player " + player + " drop " + (slot + 1) + ": " + it.Name);
                    return true;
                }, null);
        }

        // ================================================================ arming (as So01Director.Arm)
        static GameModeParameters armedFor; static So03Settings armed;
        public static void Arm(GameModeParameters p, MatchSettings s)
        {
            try
            {
                bool specOps = p != null && p.gameMode != null && p.gameMode.name.Equals("spec ops", StringComparison.OrdinalIgnoreCase)
                    && p.gameMode.sourceMod != null && p.gameMode.sourceMod.isOfficialContent;
                bool fields = s != null && s.FieldsMode != null && p != null && p.gameMode != null && string.Equals(s.FieldsMode, p.gameMode.name, StringComparison.OrdinalIgnoreCase);
                armedFor = specOps ? p : null;
                armed = specOps ? So03Settings.From(fields ? s.Fields : null) : null;
            }
            catch (Exception e) { armedFor = null; armed = null; Plugin.Log.LogWarning("[SO03] arm failed: " + e.Message); }
        }
        static So03Settings ForThisMatch()
        {
            try { return armedFor != null && ReferenceEquals(GameManager.GameParameters(), armedFor) ? armed : null; } catch { return null; }
        }

        // ================================================================ match state
        class Slot { public string Key = "", Name = ""; public VehicleInfo Info; public DropKind Kind; public bool Used; }

        class Pending
        {
            public int Slot; public Weapon Marker; public WeaponManager.WeaponEntry OldEntry; public int OldAmmo, OldSpare; public bool HadOld;
            public float ArmedAt, ThrownAt = -1f; public Projectile Thrown; public bool Restored; public float OffSlotSince = -1f;
        }

        class Drop
        {
            public int Player, Slot; public Slot Def; public Actor Requester;
            public Vector3 Point; public Quaternion Rot; public float GroundY; public float StartAt;
            public Vehicle Vehicle; public float ReleasedAt, LandY, BottomOffset, Top; public bool Down;
            public GameObject Canopy; public float CutAt = -1f; public int Canopies; public float Diameter, Riser, NextLog;
            // helicopter delivery
            public Squad Squad; public Actor Pilot; public float AltitudeLimit; public bool Approach, Landing, Landed; public float LandedAt, LastMove = -999f, LowSince = -1f;
            public string Where = "";
            public SignalSmoke.Column Smoke;   // the colored column over the mark (27 Dec)
        }

        static object match;                // SpecOpsMode instance (host/solo) or level token (guest)
        static bool on, broken, guest;
        static readonly List<Slot> mine = new List<Slot>();
        static readonly List<Slot> guestSlots = new List<Slot>();   // host only
        static Pending pending;
        static readonly List<Drop> drops = new List<Drop>();
        static string file;
        static SpecOpsMode so;
        static WeaponManager.WeaponEntry smokeEntry; static bool smokeLooked;

        static void Log(string s)
        {
            Plugin.Log.LogInfo("[SO03] " + s);
            if (file == null) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.AppendAllText(file, "[" + DateTime.Now.ToString("HH:mm:ss", Inv) + "] " + s + "\n"); } catch { }
        }

        static bool Coop { get { try { return CoopBridge.Present && CoopBridge.Active && CoopBridge.Phase != "Lobby"; } catch { return false; } } }

        // On our own maps ours comes instead: its name, or what it is where any of several may come. null = the game's.
        static string Arrives(VehicleInfo vi) { var of = vi != null ? OwnVehicles.Instead(vi.prefab) : null; return of == null ? null : of.Length == 1 ? of[0].Name : TacticalIcons.Word(Category(vi)); }

        static List<Slot> MakeSlots(List<string> keys, IList<bool> used)
        {
            var l = new List<Slot>();
            for (int i = 0; i < So03DropModel.MaxSlots; i++)
            {
                string k = i < keys.Count ? keys[i] : "";
                var vi = Find(k);
                l.Add(new Slot { Key = k, Info = vi, Name = k.Length > 0 ? Arrives(vi) ?? NameOf(k) : "", Kind = KindOf(vi), Used = used != null && i < used.Count && used[i] });
            }
            return l;
        }

        static void Reset()
        {
            if (pending != null) Restore("match ended");
            pending = null;
            foreach (var d in drops) { try { if (d.Canopy != null) UnityEngine.Object.Destroy(d.Canopy); } catch { } try { if (d.Vehicle != null && d.Vehicle.rigidbody != null && !d.Down) d.Vehicle.rigidbody.isKinematic = false; } catch { } }
            drops.Clear(); mine.Clear(); guestSlots.Clear();
            ClearGuestFx();
            SignalSmoke.Clear(); guestSmoke = null;
            // Host: the guest must not see this match's drop list in the next (maybe Battle) match.
            if (!guest && Coop && CoopBridge.HasMailbox) { CoopBridge.SetSharedValue(So03DropModel.MsgConfig, ""); CoopBridge.SetSharedValue(So03DropModel.MsgFx, ""); }
            on = false; broken = false; guest = false; so = null; file = null;
            squadlessSeen.Clear();
            lastReqRaw = null; lastAckRaw = null; waitingSeq = 0; fxSent = ""; cfgSent = ""; cfgRaw = "";
        }

        // Every frame from Plugin.Update.
        public static void Tick()
        {
            object now = null; bool isGuest = false;
            try
            {
                bool inGame = GameManager.instance != null && GameManager.instance.ingame && !GameManager.IsInMainMenu();
                if (inGame)
                {
                    var mode = GameModeBase.activeGameMode as SpecOpsMode;
                    isGuest = Coop && !CoopBridge.IsHost;
                    if (mode != null) now = mode;
                    else if (isGuest) now = GameModeBase.activeGameMode;   // the guest's mode object (whatever RavenM runs)
                }
            }
            catch { now = null; }
            if (!ReferenceEquals(now, match))
            {
                if (match != null) Reset();
                match = now;
                if (now != null) Begin(now as SpecOpsMode, isGuest);
            }
            try { SignalSmoke.Tick(); } catch { }
            if (match == null || broken) return;
            try
            {
                if (guest) GuestMailbox(); else if (Coop) HostMailbox();
                UpdatePending();
                if (!guest) { UpdateDrops(); SquadlessCheck(); }
                if (guest) UpdateGuestFx();
            }
            catch (Exception e) { broken = true; Log("drops stopped for this match: " + e); Plugin.Log.LogWarning("[SO03] drops stopped: " + e.Message); }
        }

        static void Begin(SpecOpsMode mode, bool isGuest)
        {
            guest = isGuest; so = mode;
            file = Path.Combine(Path.Combine(BepInEx.Paths.BepInExRootPath, "so03"), "drops-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", Inv) + ".txt");
            if (guest)
            {
                // The host publishes our slots once its match starts; until then nothing is offered.
                on = false; cfgRaw = ""; lastAckRaw = CoopBridge.SharedValue(So03DropModel.MsgAck);
                CoopBridge.SetOwnValue(So03DropModel.MsgRequest, "");
                Log("co-op guest: waiting for the host's drop list (mailbox " + (CoopBridge.HasMailbox ? "v13" : "MISSING: RavenM older than API v13") + ")");
                return;
            }
            if (mode == null) return;
            var s = ForThisMatch();
            on = s != null && s.On;
            if (on)
            {
                mine.AddRange(MakeSlots(s.P1, null));
                if (Coop) guestSlots.AddRange(MakeSlots(s.P2, null));
            }
            if (Coop)
            {
                lastReqRaw = CoopBridge.PeerValue(So03DropModel.MsgRequest);   // anything already there is from an older match
                CoopBridge.SetSharedValue(So03DropModel.MsgAck, "");
                CoopBridge.SetSharedValue(So03DropModel.MsgFx, "");
                PublishConfig(true);
            }
            if (!on) { file = null; return; }
            Log("Spec Ops vehicle drops: " + s + (Coop ? " | co-op host, mailbox " + (CoopBridge.HasMailbox ? "v13" : "MISSING (guest drops off)") : " | single player"));
            foreach (var x in mine.Concat(guestSlots)) if (x.Key.Length > 0) Log("  slot " + x.Key + " -> " + (x.Info != null ? x.Kind.ToString() : "NOT INSTALLED"));
        }

        // SquadRoles: this match has drops of yours to call.
        internal static bool Configured { get { var s = ForThisMatch(); return s != null && s.On && s.P1.Any(k => k.Length > 0); } }

        // ================================================================ squad wheel
        public static void AddItems(List<WheelItem> items)
        {
            if (ImInsertion.Riding) return;           // IM-05a: not before the mission is live
            if (match == null || broken || !on) return;
            var a = LocalPlayer.actor;
            if (pending != null && pending.ThrownAt < 0f)
            {
                var s = mine[pending.Slot];
                items.Add(new WheelItem("Cancel", () => Restore("cancelled"), "Put the smoke away; you keep the drop") { Name = "Cancel drop: " + s.Name, Icon = IconId.X });
                return;
            }
            bool busy = pending != null || MyDropInFlight();
            for (int i = 0; i < mine.Count; i++)
            {
                var s = mine[i];
                if (s.Key.Length == 0 || s.Used) continue;
                int slot = i;
                string why = s.Info == null ? "Not installed" : s.Kind == DropKind.None ? "Can't be dropped"
                    : So03DropModel.Unavailable(a != null && !a.dead, a != null && a.IsSeated(), busy, guest && waitingSeq > 0);
                if (why == null) why = SquadRoles.Block(SquadJob.Radio);   // no radio, no drops (Nick, 26 Dec)
                if (why == null && SmokeEntry() == null) why = "No smoke grenade in this game";
                items.Add(new WheelItem(TacticalIcons.Word(Category(s.Info)), () => ArmSmoke(slot), So03DropModel.Detail(s.Kind))
                {
                    Sub = why ?? (s.Kind == DropKind.Helicopter ? "smoke, then a pilot flies it in" : "smoke, then parachutes"),
                    Enabled = why == null, Name = So03DropModel.Label(s.Name), Icon = Category(s.Info),
                });
            }
        }

        // The PDA marks the spot itself: no smoke grenade to throw.
        public static void AddPointItems(List<WheelItem> items, Vector3 at)
        {
            if (match == null || broken || !on || guest) return;
            var a = LocalPlayer.actor;
            bool busy = pending != null || MyDropInFlight();
            for (int i = 0; i < mine.Count; i++)
            {
                var s = mine[i];
                if (s.Key.Length == 0 || s.Used) continue;
                int slot = i;
                string why = s.Info == null ? "Not installed" : s.Kind == DropKind.None ? "Can't be dropped"
                    : So03DropModel.Unavailable(a != null && !a.dead, a != null && a.IsSeated(), busy, false) ?? SquadRoles.Block(SquadJob.Radio);
                items.Add(new WheelItem(TacticalIcons.Word(Category(s.Info)), () => { Log("marked on the PDA"); Marked(slot, at); }, So03DropModel.Detail(s.Kind))
                {
                    Sub = why ?? "at the crosshair", Enabled = why == null, Name = So03DropModel.Label(s.Name), Icon = Category(s.Info),
                });
            }
        }

        static bool MyDropInFlight()
        {
            if (guest) return false;
            return drops.Any(d => d.Player == 1 && !d.Landed && !d.Down);
        }

        // ================================================================ smoke marker
        internal static WeaponManager.WeaponEntry SmokeMarkerEntry() { return SmokeEntry(); }
        static WeaponManager.WeaponEntry SmokeEntry()
        {
            if (smokeLooked) return smokeEntry;
            smokeLooked = true;
            try
            {
                WeaponManager.WeaponEntry best = null; int bestScore = -1;
                foreach (var e in WeaponManager.instance.allWeapons)
                {
                    if (e == null || e.prefab == null || e.prefab.GetComponent<ThrowableWeapon>() == null) continue;
                    var w = e.prefab.GetComponent<Weapon>();
                    var proj = w != null && w.configuration != null ? w.configuration.projectilePrefab : null;
                    bool smokeName = (e.name ?? "").IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool smokeProj = proj != null && proj.name.IndexOf("smoke", StringComparison.OrdinalIgnoreCase) >= 0 && proj.GetComponent<GrenadeProjectile>() != null;
                    if (!smokeName && !smokeProj) continue;
                    bool official = e.sourceMod == null || e.sourceMod.isOfficialContent;
                    int score = (official ? 4 : 0) + (smokeProj ? 2 : 0) + (smokeName ? 1 : 0);
                    if (score > bestScore) { best = e; bestScore = score; }
                }
                smokeEntry = best;
                Plugin.Log.LogInfo("[SO03] smoke marker: " + (best != null ? best.name + " (" + best.prefab.name + ")" : "none found"));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[SO03] smoke lookup failed: " + e.Message); }
            return smokeEntry;
        }

        static void ArmSmoke(int slot)
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.IsSeated() || pending != null) return;
            var e = SmokeEntry();
            if (e == null) { Toast.Show("No smoke grenade in this game"); return; }
            if (a.weapons.Length < ExtraSlots.Count) { var arr = a.weapons; Array.Resize(ref arr, ExtraSlots.Count); a.weapons = arr; }
            var p = new Pending { Slot = slot, ArmedAt = Time.time };
            var old = a.weapons[ExtraSlots.GrenadeSlot];
            if (old != null) { p.HadOld = true; p.OldEntry = old.weaponEntry; p.OldAmmo = old.ammo; p.OldSpare = old.spareAmmo; }
            var marker = ExtraSlots.Put(a, ExtraSlots.GrenadeSlot, e);
            if (marker == null) { Restore(p, a); Toast.Show("Couldn't hand you a smoke grenade"); Log("smoke marker failed to spawn"); return; }
            SquadKit.Marker(marker); marker.ammo = 1; marker.spareAmmo = 0;
            p.Marker = marker;
            pending = p;
            ExtraSlots.RequestSwitch(ExtraSlots.GrenadeSlot);
            Toast.Show("Throw the smoke to mark the drop  (switch weapon to cancel)", 3.5f);
            Log("smoke armed for " + mine[slot].Name + " (slot " + (slot + 1) + ")");
        }

        // Weapon.SpawnProjectile postfix: our smoke left the hand.
        internal static void OnProjectile(Weapon w, Projectile p)
        {
            if (pending == null || p == null || w == null || !ReferenceEquals(w, pending.Marker) || pending.ThrownAt >= 0f) return;
            pending.Thrown = p; pending.ThrownAt = Time.time;
            Log("smoke thrown");
        }

        // GrenadeProjectile.Explode postfix: smoke went off: this is the mark.
        internal static void OnExplode(GrenadeProjectile g)
        {
            if (pending == null || g == null || !ReferenceEquals(g, pending.Thrown)) return;
            var at = g.transform.position;
            int slot = pending.Slot;
            if (!pending.Restored) Restore("thrown");
            pending = null;
            // The grey cloud is no marker: the colored column replaces it (the cloud stays if no column could be made).
            if (Marked(slot, at)) SignalSmoke.HideNative(g);
        }

        static void UpdatePending()
        {
            var p = pending;
            if (p == null) return;
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.IsSeated()) { Restore(a == null || a.dead ? "you died" : "you got in a vehicle"); pending = null; return; }
            if (p.ThrownAt < 0f)
            {
                // Switched away before throwing (after the switch had time to happen) = cancel.
                bool onMarker = a.activeWeapon == p.Marker;
                if (!onMarker && Time.time - p.ArmedAt > 0.6f) { if (p.OffSlotSince < 0f) p.OffSlotSince = Time.time; else if (Time.time - p.OffSlotSince > 0.25f) { Restore("switched weapon"); pending = null; Toast.Show("Drop cancelled: you keep it"); } }
                else p.OffSlotSince = -1f;
                return;
            }
            // Thrown: give the grenade slot back once the throw animation is done.
            if (!p.Restored && Time.time - p.ThrownAt > 0.8f) Restore("thrown");
            if (Time.time - p.ThrownAt > So03DropModel.MaxThrowSeconds)
            {
                // Never saw it go off (pooled away, out of the world): use where it rests, else keep the drop.
                var t = p.Thrown;
                pending = null;
                if (t != null && t.gameObject.activeInHierarchy) Marked(p.Slot, t.transform.position);
                else { Toast.Show("Lost the smoke: you keep the drop"); Log("smoke lost before going off; drop kept"); }
            }
        }

        static void Restore(string why) { if (pending != null) { Restore(pending, LocalPlayer.actor); Log("grenade slot restored (" + why + ")"); } }
        static void Restore(Pending p, Actor a)
        {
            p.Restored = true;
            if (a == null || a.dead || a.weapons.Length <= ExtraSlots.GrenadeSlot) return;
            bool wasActive = a.activeWeaponSlot == ExtraSlots.GrenadeSlot;
            try
            {
                if (p.HadOld && p.OldEntry != null)
                {
                    var w = ExtraSlots.Put(a, ExtraSlots.GrenadeSlot, p.OldEntry);
                    if (w != null) { w.ammo = p.OldAmmo; w.spareAmmo = p.OldSpare; }
                }
                else ExtraSlots.Put(a, ExtraSlots.GrenadeSlot, null);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[SO03] restore grenade slot: " + e.Message); }
            if (wasActive) ExtraSlots.ReturnToMain(a);
        }

        // true = a signal smoke column now marks the spot.
        static bool Marked(int slot, Vector3 at)
        {
            var s = mine[slot];
            if (guest)
            {
                if (!SendRequest(slot, at)) return false;
                if (guestSmoke != null) SignalSmoke.Stop(guestSmoke, 0f);
                guestSmoke = SignalSmoke.Spawn(at, SignalKind.Vehicle, SmokeSeconds(s.Kind));
                return guestSmoke != null;
            }
            string why = Start(1, slot, s, at, LocalPlayer.actor);
            if (why != null) Toast.Show(So03DropModel.Label(s.Name) + ": " + why + " (you keep it)", 3.5f);
            else Toast.Show(s.Kind == DropKind.Helicopter ? s.Name + " inbound: the pilot is on his way" : s.Name + " inbound: 10 seconds", 3f);
            return why == null && drops.Count > 0 && drops[drops.Count - 1].Smoke != null;
        }

        static SignalSmoke.Column guestSmoke;
        // Until the vehicle is there plus a little; the column is stopped early once it lands.
        static float SmokeSeconds(DropKind k) { return k == DropKind.Helicopter ? SignalSmokeModel.VehicleCap : SignalSmokeModel.Seconds(So03DropModel.DelaySeconds + 15f); }

        // ================================================================ host: start a drop
        // null = under way (slot used); otherwise the reason (nothing created, slot kept).
        static string Start(int player, int slot, Slot s, Vector3 at, Actor requester)
        {
            if (s == null || s.Used) return "Already used";
            if (s.Info == null || s.Info.prefab == null) return "Not installed";
            if (s.Kind == DropKind.None) return "Can't be dropped";
            if (drops.Any(x => x.Player == player && !x.Landed && !x.Down)) return "Another drop is under way";
            var facing = requester != null ? (at - requester.Position()).ToGround() : Vector3.forward;
            var plan = SandboxSpawner.PlanDrop(s.Info.prefab, at, facing, So03DropModel.Spots(SandboxSpawner.FootprintRadius(s.Info.prefab)), So03DropModel.DropHeight);
            if (!plan.Ok) { Log("player " + player + " " + s.Name + " refused at " + at.ToString("F0") + ": " + plan.Reason); return plan.Reason.Length > 0 ? plan.Reason : "No room there"; }
            var d = new Drop
            {
                Player = player, Slot = slot, Def = s, Requester = requester, Point = plan.Position, Rot = plan.Rotation, GroundY = plan.GroundY,
                StartAt = Time.time + (s.Kind == DropKind.Helicopter ? 0f : So03DropModel.DelaySeconds), Where = Where(plan.Position),
            };
            if (s.Kind == DropKind.Helicopter)
            {
                string why = LaunchHeli(d);
                if (why != null) { Log("player " + player + " " + s.Name + " helicopter refused: " + why); return why; }
            }
            s.Used = true;
            d.Smoke = SignalSmoke.Spawn(at, SignalKind.Vehicle, SmokeSeconds(s.Kind));
            drops.Add(d);
            if (Coop) PublishConfig(false);
            Log("player " + player + " " + s.Name + " (" + s.Kind + ") marked at " + d.Where + ", spot " + Vector3.Distance(at, plan.Position).ToString("0.0", Inv) + " m from the smoke");
            return null;
        }

        static string Where(Vector3 p)
        {
            SpawnPoint best = null; float bd = 1e9f;
            try { foreach (var sp in ActorManager.instance.spawnPoints) { if (sp == null) continue; var q = sp.transform.position - p; q.y = 0; float dd = q.magnitude; if (dd < bd) { bd = dd; best = sp; } } } catch { }
            return best != null ? (bd < 60f ? best.shortName : bd.ToString("0", Inv) + " m from " + best.shortName) : p.ToString("F0");
        }

        // ================================================================ host: per frame
        static void UpdateDrops()
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                if (d.Def.Kind == DropKind.Helicopter) { UpdateHeli(d); continue; }
                if (d.Vehicle == null && !d.Down)
                {
                    if (Time.time < d.StartAt) continue;
                    if (!Release(d)) { drops.RemoveAt(i); continue; }
                }
                if (d.Vehicle == null) { Cut(d); if (d.Canopy == null) drops.RemoveAt(i); continue; }
                if (!d.Down) Fall(d);
                else if (d.Canopy != null) Collapse(d);
                else if (d.Down) drops.RemoveAt(i);
            }
            if (Coop) PublishFx();
        }

        // The vehicle appears over the spot and starts falling, held kinematic (Workshop vehicle scripts can't fight it).
        static bool Release(Drop d)
        {
            var prefab = OwnVehicles.Ours(d.Def.Info.prefab);      // our own tank instead of the game's
            // Recheck the landing spot right before creating anything.
            // Someone may be standing on the smoke by now: the nearest clear spot around it (the same search as the mark).
            var plan = SandboxSpawner.PlanDrop(prefab, d.Point, d.Rot * Vector3.forward, So03DropModel.Spots(SandboxSpawner.FootprintRadius(prefab)), So03DropModel.DropHeight);
            if (plan.Ok && (plan.Position - d.Point).ToGround().magnitude > 0.5f) { Log("player " + d.Player + " " + d.Def.Name + ": spot moved " + (plan.Position - d.Point).ToGround().magnitude.ToString("0.0", Inv) + " m (something there now)"); d.Point = plan.Position; d.GroundY = plan.GroundY; }
            if (!plan.Ok)
            {
                d.Def.Used = false; if (Coop) PublishConfig(false);
                Log("player " + d.Player + " " + d.Def.Name + ": spot no longer clear (" + plan.Reason + "), drop given back");
                SignalSmoke.Stop(d.Smoke, 0f);
                Tell(d, d.Def.Name + ": the drop zone is blocked (" + plan.Reason + "). You keep the drop");
                return false;
            }
            GameObject go = null;
            try
            {
                var pos = new Vector3(d.Point.x, d.GroundY + So03DropModel.DropHeight, d.Point.z);
                go = UnityEngine.Object.Instantiate(prefab, pos, d.Rot);
                var v = go.GetComponent<Vehicle>();
                if (v == null) throw new Exception("not a vehicle");
                Physics.SyncTransforms();
                Bounds b; if (!SolidBounds(go, out b)) b = new Bounds(pos, Vector3.one * 2f);
                d.BottomOffset = pos.y - b.min.y; d.Top = b.max.y - pos.y;
                d.LandY = d.GroundY + 0.15f + d.BottomOffset;
                d.Vehicle = v; d.ReleasedAt = Time.time;
                if (v.rigidbody != null) { v.rigidbody.isKinematic = true; v.rigidbody.velocity = Vector3.zero; }
                d.Canopies = So03DropModel.Canopies(b.size.x, b.size.z, v.rigidbody != null ? v.rigidbody.mass : 0f);
                d.Diameter = So03DropModel.CanopyDiameter(b.size.x, b.size.z, d.Canopies);
                d.Riser = So03DropModel.RiserLength(d.Diameter, b.size.y);
                d.Canopy = Canopy.Build(d.Canopies, d.Diameter, d.Riser);
                Canopy.Follow(d.Canopy, v.transform, d.Top);
                Log("player " + d.Player + " " + d.Def.Name + " released over " + d.Where + ": " + d.Canopies + " canopy x " + d.Diameter.ToString("0.0", Inv) + " m, footprint " + b.size.x.ToString("0.0", Inv) + " x " + b.size.z.ToString("0.0", Inv) + " m, mass " + (v.rigidbody != null ? v.rigidbody.mass.ToString("0", Inv) : "?"));
                return true;
            }
            catch (Exception e)
            {
                try { if (go != null) UnityEngine.Object.Destroy(go); } catch { }
                if (d.Canopy != null) UnityEngine.Object.Destroy(d.Canopy);
                d.Def.Used = false; if (Coop) PublishConfig(false);
                Log("player " + d.Player + " " + d.Def.Name + " release FAILED, drop given back: " + e);
                Tell(d, d.Def.Name + ": the drop failed. You keep it");
                return false;
            }
        }

        static bool SolidBounds(GameObject go, out Bounds b)
        {
            b = new Bounds(); bool any = false;
            foreach (var c in go.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled || c.isTrigger) continue;
                if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
            }
            return any;
        }

        static void Fall(Drop d)
        {
            var t = d.Vehicle.transform;
            float since = Time.time - d.ReleasedAt;
            float h = t.position.y - d.LandY;
            float sp = So03DropModel.Speed(h, since);
            float dy = sp * Time.deltaTime;
            // A gentle sway under the canopy (no spin: the vehicle keeps its heading).
            float sway = Mathf.Sin(since * 0.9f) * 1.5f * Mathf.Clamp01(h / 20f);
            var pos = t.position; pos.y -= dy;
            var tilt = Quaternion.AngleAxis(sway, d.Rot * Vector3.right);
            if (pos.y <= d.LandY || since > So03DropModel.MaxDescentSeconds)
            {
                if (pos.y > d.LandY + 0.5f) Log("player " + d.Player + " " + d.Def.Name + ": descent timed out " + (pos.y - d.LandY).ToString("0.0", Inv) + " m up; set down on the spot");
                pos.y = d.LandY;   // never a free fall: 0.85.20.17 let a stuck Razorback drop 90 m (70% health)
                t.SetPositionAndRotation(pos, d.Rot);
                d.Down = true; d.CutAt = Time.time;
                SignalSmoke.Stop(d.Smoke, SignalSmokeModel.AfterArrival);
                if (d.Vehicle.rigidbody != null) { d.Vehicle.rigidbody.position = pos; d.Vehicle.rigidbody.rotation = d.Rot; d.Vehicle.rigidbody.isKinematic = false; d.Vehicle.rigidbody.velocity = Vector3.down * 0.5f; d.Vehicle.rigidbody.angularVelocity = Vector3.zero; }
                Log("player " + d.Player + " " + d.Def.Name + " touched down at " + d.Where + " after " + since.ToString("0.0", Inv) + " s");
                return;
            }
            // Teleport every frame (transform + body). 0.85.20.17 used MovePosition and the Razorback never moved.
            var rot = tilt * d.Rot;
            t.SetPositionAndRotation(pos, rot);
            if (d.Vehicle.rigidbody != null) { d.Vehicle.rigidbody.isKinematic = true; d.Vehicle.rigidbody.position = pos; d.Vehicle.rigidbody.rotation = rot; }
            if (Time.time >= d.NextLog) { d.NextLog = Time.time + 2f; Log("  " + d.Def.Name + " " + h.ToString("0.0", Inv) + " m up, " + sp.ToString("0.0", Inv) + " m/s"); }
            Canopy.Follow(d.Canopy, t, d.Top);
        }

        static void Collapse(Drop d) { if (!Canopy.Collapse(d.Canopy, Time.time - d.CutAt)) { UnityEngine.Object.Destroy(d.Canopy); d.Canopy = null; } }
        static void Cut(Drop d) { if (d.Canopy != null) { UnityEngine.Object.Destroy(d.Canopy); d.Canopy = null; } d.Down = true; }

        // Toast for whoever asked (host: local; guest: through the ack is only for the request, so use a shared note).
        static void Tell(Drop d, string text)
        {
            if (d.Player == 1) Toast.Show(text, 3.5f);
            else if (Coop) { noteSeq++; CoopBridge.SetSharedValue(NoteKey, noteSeq.ToString(Inv) + ";" + text.Replace(';', ',')); }
        }
        const string NoteKey = "rl_so03_note";
        static int noteSeq;

        // Diagnostics (0.85.20.17 run: native AiActorController NREs reading squad.attackTarget): every 5 s, name any
        // living AI soldier with no squad, once each, and whether it's one of ours.
        static float squadlessAt; static readonly HashSet<Actor> squadlessSeen = new HashSet<Actor>();
        static void SquadlessCheck()
        {
            if (Time.time < squadlessAt) return;
            squadlessAt = Time.time + 5f;
            try
            {
                foreach (var a in ActorManager.instance.actors)
                {
                    if (a == null || a.dead || !a.aiControlled) continue;
                    var ai = a.controller as AiActorController;
                    if (ai == null || ai.squad != null || squadlessSeen.Contains(a)) continue;
                    squadlessSeen.Add(a);
                    bool ours = drops.Any(d => d.Pilot == a);
                    Log("diag: AI with no squad: " + a.name + " team " + a.team + (a.IsSeated() && a.seat.vehicle != null ? " in " + a.seat.vehicle.name : " on foot") + (ours ? " (OUR delivery pilot)" : ""));
                }
            }
            catch { }
        }

        // ================================================================ helicopter delivery
        static string LaunchHeli(Drop d)
        {
            var prefab = d.Def.Info.prefab;
            var heli = prefab.GetComponent<Helicopter>();
            if (heli == null) return "Not a helicopter";
            if (heli.seats == null || heli.seats.Count == 0 || heli.seats[0] == null) return "That helicopter has no pilot seat";
            int team = d.Requester != null ? d.Requester.team : (so != null ? so.attackingTeam : 0);
            var me = d.Requester != null ? d.Requester.Position() : d.Point;
            var dir = (d.Point - me).ToGround();
            dir = dir.sqrMagnitude < 1f ? Vector3.back : -dir.normalized;     // comes in over the requester's shoulder
            var start = d.Point + dir * So03DropModel.HeliSpawnDistance;
            RaycastHit hit;
            if (Physics.Raycast(new Ray(start + Vector3.up * 1000f, Vector3.down), out hit, 2000f, 4194305)) start.y = hit.point.y + 200f; else start.y = d.Point.y + 200f;
            d.AltitudeLimit = ExfilHelicopter.CalculateFlightAltitudeLimit(start, d.Point);
            start.y = d.AltitudeLimit;
            var rot = Quaternion.LookRotation(-dir);
            Vehicle v = null; Actor pilot = null;
            try
            {
                v = UnityEngine.Object.Instantiate(prefab, start, rot).GetComponent<Vehicle>();
                Seat seat = v.seats.FirstOrDefault(x => x != null && x.IsDriverSeat()) ?? v.seats[0];
                pilot = ActorManager.instance.CreateAIActor(team);
                pilot.SpawnAt(start + new Vector3(20f, 0f, 0f), Quaternion.identity);
                if (!pilot.EnterSeat(seat, kickOutOccupant: false)) throw new Exception("pilot could not take the seat");
                pilot.isInvulnerable = true;   // as the native exfil pilot, until he is out
                pilot.isIgnored = true;
                var ai = pilot.controller as AiActorController;
                if (ai != null) { ai.modifier.canJoinPlayerSquad = false; ai.targetFlightHeight = 80f; }
                var o = new Order(Order.OrderType.Move, null, null, enabled: true);
                o.SetOverrideTargetPosition(d.Point);
                var sq = new Squad(new List<Actor> { pilot }, null, o, v, 0f);
                sq.allowRequestNewOrders = false;
                sq.allowAutoLeaveVehicle = false;
                if (v.rigidbody != null) v.rigidbody.velocity = -dir * 20f;
                d.Vehicle = v; d.Pilot = pilot; d.Squad = sq; d.ReleasedAt = Time.time;
                Log("player " + d.Player + " helicopter " + prefab.name + " launched " + So03DropModel.HeliSpawnDistance.ToString("0", Inv) + " m out, altitude limit " + d.AltitudeLimit.ToString("0", Inv));
                return null;
            }
            catch (Exception e)
            {
                try { if (pilot != null && !pilot.dead) pilot.KillSilently(); } catch { }
                try { if (v != null) UnityEngine.Object.Destroy(v.gameObject); } catch { }
                Log("helicopter launch FAILED: " + e);
                return "The helicopter couldn't take off";
            }
        }

        static void UpdateHeli(Drop d)
        {
            if (d.Vehicle == null || d.Vehicle.dead)
            {
                if (!d.Landed) Log("player " + d.Player + " delivery helicopter lost before landing");
                if (d.Pilot != null && !d.Pilot.dead) { d.Pilot.isInvulnerable = false; d.Pilot.isIgnored = false; }
                SignalSmoke.Stop(d.Smoke, 0f); d.Landed = true; drops.Remove(d); return;
            }
            var heli = d.Vehicle;
            if (!d.Landed)
            {
                var pos = heli.transform.position;
                var flat = (pos + (heli.rigidbody != null ? heli.rigidbody.velocity * 3f : Vector3.zero) - d.Point); flat.y = 0f;
                float dist = flat.magnitude;
                // As ExfilHelicopter.Update: stay above the terrain profile until on approach.
                if (!d.Approach && pos.y < d.AltitudeLimit)
                {
                    pos.y = d.AltitudeLimit; heli.transform.position = pos;
                    if (heli.rigidbody != null) { var vel = heli.rigidbody.velocity; vel.y = 0f; heli.rigidbody.velocity = vel; }
                }
                var ai = d.Pilot != null ? d.Pilot.controller as AiActorController : null;
                if (!d.Approach && dist < So03DropModel.HeliApproach) { d.Approach = true; if (ai != null) ai.targetFlightHeight = 40f; }
                if (!d.Landing && dist < So03DropModel.HeliLand && d.Squad != null)
                {
                    d.Landing = true;
                    d.Squad.LandAtPosition(d.Point);
                    d.Squad.onLandingCompleted = OnLanded;
                    Log("player " + d.Player + " helicopter landing at " + d.Where);
                }
                // Native landing done but the squad callback never came (0.85.20.17 run): low, slow and settled, the
                // pilot already out of his seat, or someone else got in = delivered.
                if (d.Landing)
                {
                    RaycastHit gh; float clearance = 99f;
                    if (Physics.Raycast(heli.transform.position + Vector3.up, Vector3.down, out gh, 60f, 1)) clearance = gh.distance - 1f;
                    float speed = heli.rigidbody != null ? heli.rigidbody.velocity.magnitude : 0f;
                    bool low = clearance < 3.5f && speed < 2f;
                    if (low) { if (d.LowSince < 0f) d.LowSince = Time.time; } else d.LowSince = -1f;
                    bool pilotOut = d.Pilot != null && !d.Pilot.dead && !d.Pilot.IsSeated();
                    bool boarded = heli.seats.Any(x => x != null && x.IsOccupied() && x.occupant != d.Pilot);
                    if ((d.LowSince >= 0f && Time.time - d.LowSince > 2f) || pilotOut || boarded)
                    {
                        Log("player " + d.Player + " helicopter delivered (" + (boarded ? "someone got in" : pilotOut ? "pilot already out" : "settled on the ground") + ")");
                        OnLanded(d.Squad);
                        return;
                    }
                }
                if (d.Pilot == null || d.Pilot.dead || Time.time - d.ReleasedAt > So03DropModel.HeliTimeout)
                {
                    Log("player " + d.Player + " helicopter: " + (d.Pilot == null || d.Pilot.dead ? "pilot lost" : "never landed in " + So03DropModel.HeliTimeout.ToString("0", Inv) + " s") + "; it stays where it is");
                    if (d.Pilot != null && !d.Pilot.dead) { d.Pilot.isInvulnerable = false; d.Pilot.isIgnored = false; }
                    SignalSmoke.Stop(d.Smoke, 0f); d.Landed = true; drops.Remove(d); return;
                }
                return;
            }
            // Landed: the pilot follows whoever called it, in his own squad (never theirs: extraction never waits for him).
            if (d.Pilot == null || d.Pilot.dead || d.Squad == null) { drops.Remove(d); return; }
            var who = d.Requester != null && !d.Requester.dead ? d.Requester : null;
            if (who != null && !d.Pilot.IsSeated() && Time.time - d.LastMove > 6f && (who.Position() - d.Pilot.Position()).ToGround().magnitude > 12f)
            {
                var o = new Order(Order.OrderType.Move, null, null, enabled: true);
                o.SetOverrideTargetPosition(who.Position());
                d.Squad.AssignOrder(o);
                d.LastMove = Time.time;
            }
        }

        static void OnLanded(Squad sq)
        {
            var d = drops.FirstOrDefault(x => x.Squad == sq);
            if (d == null || d.Landed) return;
            d.Landed = true; d.LandedAt = Time.time;
            SignalSmoke.Stop(d.Smoke, SignalSmokeModel.AfterArrival);
            try
            {
                sq.onLandingCompleted = null;
                sq.allowAutoLeaveVehicle = true;
                if (d.Pilot != null) { d.Pilot.isInvulnerable = false; d.Pilot.isIgnored = false; }
                if (d.Pilot != null && d.Pilot.IsSeated()) sq.ExitVehicle();
                if (d.Vehicle != null && d.Vehicle.rigidbody != null) d.Vehicle.rigidbody.velocity = Vector3.zero;
            }
            catch (Exception e) { Log("pilot exit failed: " + e.Message); }
            Log("player " + d.Player + " helicopter " + d.Def.Name + " landed at " + d.Where + " after " + (Time.time - d.ReleasedAt).ToString("0", Inv) + " s; pilot gets out");
            Tell(d, d.Def.Name + " has landed");
        }

        // ================================================================ co-op host
        static string lastReqRaw, cfgSent = "", fxSent = "";
        static float fxAt;

        static void PublishConfig(bool force)
        {
            if (!CoopBridge.HasMailbox) return;
            var cfg = So03DropModel.EncodeConfig(on && guestSlots.Any(x => x.Key.Length > 0), guestSlots.Select(x => x.Key).ToList(), guestSlots.Select(x => x.Used).ToList());
            if (!force && cfg == cfgSent) return;
            cfgSent = cfg;
            CoopBridge.SetSharedValue(So03DropModel.MsgConfig, cfg);
        }

        static void HostMailbox()
        {
            if (!CoopBridge.HasMailbox || !on) return;
            var raw = CoopBridge.PeerValue(So03DropModel.MsgRequest);
            if (raw == lastReqRaw) return;
            lastReqRaw = raw;
            So03DropModel.Request r;
            if (!So03DropModel.Request.TryDecode(raw, out r)) return;
            var guestActor = CoopBridge.HumanActors.FirstOrDefault(x => x != null && !x.dead);
            string why;
            if (r.Slot >= guestSlots.Count || guestSlots[r.Slot].Key.Length == 0) why = "That drop isn't set";
            else if (guestActor == null) why = "Deploy first";
            else why = Start(2, r.Slot, guestSlots[r.Slot], new Vector3(r.X, r.Y, r.Z), guestActor);
            CoopBridge.SetSharedValue(So03DropModel.MsgAck, So03DropModel.EncodeAck(r.Seq, why ?? ""));
            Log("guest request " + r.Seq + " slot " + (r.Slot + 1) + ": " + (why ?? "accepted"));
        }

        static void PublishFx()
        {
            if (!CoopBridge.HasMailbox || Time.time - fxAt < 0.25f) return;
            fxAt = Time.time;
            var list = new List<So03DropModel.Fx>();
            foreach (var d in drops)
            {
                if (d.Def.Kind != DropKind.Parachute || d.Vehicle == null || d.Down) continue;
                int id = CoopBridge.VehicleId(d.Vehicle);
                if (id >= 0) list.Add(new So03DropModel.Fx { Vehicle = id, Canopies = d.Canopies, Diameter = d.Diameter, Riser = d.Riser, Top = d.Top });
            }
            var s = So03DropModel.EncodeFx(list);
            if (s == fxSent) return;
            fxSent = s;
            CoopBridge.SetSharedValue(So03DropModel.MsgFx, s);
        }

        // ================================================================ co-op guest
        static string cfgRaw = "", lastAckRaw, lastNoteRaw;
        static int waitingSeq, reqSeq; static float waitingSince;
        static readonly Dictionary<int, GameObject> guestFx = new Dictionary<int, GameObject>();
        static readonly Dictionary<int, So03DropModel.Fx> guestFxDef = new Dictionary<int, So03DropModel.Fx>();
        static readonly Dictionary<GameObject, float> collapsing = new Dictionary<GameObject, float>();

        static void GuestMailbox()
        {
            if (!CoopBridge.HasMailbox) return;
            var cfg = CoopBridge.SharedValue(So03DropModel.MsgConfig);
            if (cfg != cfgRaw)
            {
                cfgRaw = cfg;
                bool o; List<string> keys; List<bool> used;
                if (So03DropModel.TryDecodeConfig(cfg, out o, out keys, out used))
                {
                    bool first = mine.Count == 0;
                    mine.Clear(); mine.AddRange(MakeSlots(keys, used));
                    on = o;
                    if (first && on) Log("co-op guest drops from the host: " + string.Join(", ", mine.Where(x => x.Key.Length > 0).Select(x => x.Name + (x.Info == null ? " (NOT INSTALLED here)" : "")).ToArray()));
                }
            }
            var ack = CoopBridge.SharedValue(So03DropModel.MsgAck);
            if (ack != lastAckRaw)
            {
                lastAckRaw = ack;
                int seq; string why;
                if (waitingSeq > 0 && So03DropModel.TryDecodeAck(ack, out seq, out why) && seq == waitingSeq)
                {
                    var s = mine.Count > pendingSlotSent ? mine[pendingSlotSent] : null;
                    string name = s != null ? s.Name : "Drop";
                    if (why.Length == 0) Toast.Show(s != null && s.Kind == DropKind.Helicopter ? name + " inbound: the pilot is on his way" : name + " inbound: 10 seconds", 3f);
                    else { Toast.Show(So03DropModel.Label(name) + ": " + why + " (you keep it)", 3.5f); SignalSmoke.Stop(guestSmoke, 0f); }
                    Log("host answered request " + seq + ": " + (why.Length == 0 ? "accepted" : why));
                    waitingSeq = 0;
                    CoopBridge.SetOwnValue(So03DropModel.MsgRequest, "");
                }
            }
            if (waitingSeq > 0 && Time.time - waitingSince > 8f) { SignalSmoke.Stop(guestSmoke, 0f); Toast.Show("The host didn't answer the drop request: you keep it"); Log("request " + waitingSeq + " timed out"); waitingSeq = 0; }
            var note = CoopBridge.SharedValue(NoteKey);
            if (note != lastNoteRaw)
            {
                bool firstRead = lastNoteRaw == null;
                lastNoteRaw = note;
                int i = note.IndexOf(';');
                if (!firstRead && i > 0) Toast.Show(note.Substring(i + 1), 3.5f);
            }
        }

        static int pendingSlotSent;
        static bool SendRequest(int slot, Vector3 at)
        {
            if (!CoopBridge.HasMailbox) { Toast.Show("Drops need the host on the same Reloaded co-op version"); return false; }
            reqSeq = Math.Max(reqSeq + 1, (int)(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond % 1000000000));
            var r = new So03DropModel.Request { Seq = reqSeq, Slot = slot, X = at.x, Y = at.y, Z = at.z };
            waitingSeq = r.Seq; waitingSince = Time.time; pendingSlotSent = slot;
            CoopBridge.SetOwnValue(So03DropModel.MsgRequest, r.Encode());
            Log("request " + r.Seq + " sent: slot " + (slot + 1) + " at " + at.ToString("F0"));
            return true;
        }

        static void UpdateGuestFx()
        {
            if (!CoopBridge.HasMailbox) return;
            var list = So03DropModel.DecodeFx(CoopBridge.SharedValue(So03DropModel.MsgFx));
            var live = new HashSet<int>();
            foreach (var f in list)
            {
                var v = CoopBridge.VehicleById(f.Vehicle);
                if (v == null) continue;
                live.Add(f.Vehicle);
                GameObject c;
                if (!guestFx.TryGetValue(f.Vehicle, out c) || c == null)
                {
                    c = Canopy.Build(f.Canopies, f.Diameter, f.Riser);
                    guestFx[f.Vehicle] = c; guestFxDef[f.Vehicle] = f;
                }
                Canopy.Follow(c, v.transform, f.Top);
            }
            foreach (var id in guestFx.Keys.ToList())
            {
                if (live.Contains(id)) continue;
                var c = guestFx[id]; guestFx.Remove(id); guestFxDef.Remove(id);
                if (c != null) collapsing[c] = Time.time;
            }
            foreach (var kv in collapsing.ToList())
            {
                if (kv.Key == null || !Canopy.Collapse(kv.Key, Time.time - kv.Value)) { if (kv.Key != null) UnityEngine.Object.Destroy(kv.Key); collapsing.Remove(kv.Key); }
            }
        }

        static void ClearGuestFx()
        {
            foreach (var c in guestFx.Values.Concat(collapsing.Keys)) { try { if (c != null) UnityEngine.Object.Destroy(c); } catch { } }
            guestFx.Clear(); guestFxDef.Clear(); collapsing.Clear();
        }

        // ================================================================ harmony
        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(Weapon), "SpawnProjectile")]
            [HarmonyPostfix]
            static void Thrown(Weapon __instance, Projectile __result)
            {
                if (pending == null) return;
                try { OnProjectile(__instance, __result); } catch (Exception e) { Plugin.Log.LogWarning("[SO03] throw hook: " + e.Message); }
            }

            [HarmonyPatch(typeof(GrenadeProjectile), "Explode")]
            [HarmonyPostfix]
            static void Exploded(GrenadeProjectile __instance)
            {
                if (pending == null) return;
                try { OnExplode(__instance); } catch (Exception e) { Plugin.Log.LogWarning("[SO03] smoke hook: " + e.Message); }
            }
        }
    }

    // Canopies for a dropped vehicle: copies of the game's own soldier parachute (Actor.parachuteParent, its animation
    // sampled fully open), scaled so the canopy is the wanted diameter. Pivot = where the risers meet = the vehicle's
    // top. Cluster canopies lean outwards so they don't overlap. Fallback when no soldier parachute is reachable:
    // a flattened sphere (no colour of ours: Unity's default material).
    internal static class Canopy
    {
        static GameObject template; static float templateWidth = 1f; static bool looked;

        static void Look()
        {
            if (looked && template != null) return;
            looked = true;
            try
            {
                Actor src = LocalPlayer.actor;
                if (src == null || src.parachuteParent == null)
                    foreach (var a in ActorManager.instance.actors) if (a != null && a.parachuteParent != null) { src = a; break; }
                if (src == null || src.parachuteParent == null) { Plugin.Log.LogWarning("[SO03] no soldier parachute to copy: fallback canopy"); return; }
                var t = UnityEngine.Object.Instantiate(src.parachuteParent.gameObject);
                t.name = "Reloaded drop canopy (template)";
                t.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(t);
                t.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                t.transform.localScale = Vector3.one;
                var anim = t.GetComponentInChildren<Animation>(true);
                if (anim != null && anim.clip != null)
                {
                    t.SetActive(true);
                    var st = anim[anim.clip.name];
                    anim.Play(anim.clip.name);
                    if (st != null) { st.normalizedTime = 1f; st.enabled = true; anim.Sample(); st.enabled = false; }
                    anim.Stop();
                    anim.enabled = false;
                    t.SetActive(false);
                }
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { r.enabled = true; r.gameObject.SetActive(true); }
                foreach (var c in t.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
                // Width at scale 1: the widest renderer (the canopy), measured with the template active at the origin.
                t.SetActive(true);
                float w = 0f; string what = "";
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { var b = r.bounds; float rw = Mathf.Max(b.size.x, b.size.z); if (rw > w) { w = rw; what = r.name + " " + b.size.ToString("F2") + " @ " + b.center.ToString("F2"); } }
                t.SetActive(false);
                templateWidth = Mathf.Max(0.2f, w);
                template = t;
                Plugin.Log.LogInfo("[SO03] canopy template from " + src.name + ": width " + templateWidth.ToString("0.00") + " (" + what + "), animation " + (anim != null ? (anim.clip != null ? anim.clip.name : "no clip") : "none"));
            }
            catch (Exception e) { template = null; Plugin.Log.LogWarning("[SO03] canopy template failed (fallback canopy): " + e.Message); }
        }

        public static GameObject Build(int canopies, float diameter, float riser)
        {
            Look();
            var root = new GameObject("Reloaded drop canopies");
            var offsets = So03DropModel.CanopyOffsets(canopies, diameter);
            foreach (var o in offsets)
            {
                GameObject c;
                if (template != null)
                {
                    c = UnityEngine.Object.Instantiate(template);
                    c.SetActive(true);
                    c.transform.localScale = Vector3.one * (diameter / templateWidth);
                }
                else
                {
                    c = new GameObject("canopy");
                    var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    UnityEngine.Object.Destroy(dome.GetComponent<Collider>());
                    dome.transform.SetParent(c.transform, false);
                    dome.transform.localPosition = Vector3.up * riser;
                    dome.transform.localScale = new Vector3(diameter, diameter * 0.35f, diameter);
                }
                c.transform.SetParent(root.transform, false);
                // Lean outwards: the canopy centre sits over its offset at riser height.
                float dist = Mathf.Sqrt(o[0] * o[0] + o[1] * o[1]);
                if (dist > 0.01f)
                {
                    var axis = Vector3.Cross(Vector3.up, new Vector3(o[0], 0f, o[1]).normalized);
                    c.transform.localRotation = Quaternion.AngleAxis(Mathf.Rad2Deg * Mathf.Atan2(dist, riser), axis);
                }
            }
            return root;
        }

        public static void Follow(GameObject root, Transform vehicle, float top)
        {
            if (root == null || vehicle == null) return;
            var fwd = vehicle.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            root.transform.SetPositionAndRotation(vehicle.position + Vector3.up * top, Quaternion.LookRotation(fwd.normalized, Vector3.up));
        }

        // Cut: the canopies sink and shrink over 1.5 s. false = done (destroy it).
        public static bool Collapse(GameObject root, float since)
        {
            if (root == null) return false;
            const float T = 1.5f;
            if (since >= T) return false;
            float k = 1f - since / T;
            root.transform.position += Vector3.down * 4f * Time.deltaTime;
            foreach (Transform c in root.transform) c.localScale = new Vector3(c.localScale.x, c.localScale.y * Mathf.Lerp(0.9f, 1f, k), c.localScale.z) * Mathf.Lerp(0.97f, 1f, k);
            return true;
        }
    }
}
