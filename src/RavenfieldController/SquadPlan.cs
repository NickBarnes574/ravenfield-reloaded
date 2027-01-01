// The squad you chose, in the game: the saved squads on disk, the one you bring now, and the mission that starts with it (rules:
// SquadPlanModel.cs, screen: SquadScreen.cs, jobs: SquadRoles.cs). The game creates its attackers before the deploy menu, so it
// creates the most a squad can have; when you deploy, only the soldiers you chose spawn, with the weapons you gave them. The others
// were never in the world. Single-player Spec Ops with squad specialists on; every other match keeps the game's own squad.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Entry = WeaponManager.WeaponEntry;
using EntryType = WeaponManager.WeaponEntry.LoadoutType;
using M = RavenfieldController.SquadPlanModel;

namespace RavenfieldController
{
    // The saved squads (config folder, Squads/*.txt) and the one you bring now (_now.txt), so the next mission starts where you left off.
    internal static class SquadStore
    {
        const string NowFile = "_now.txt", BaseKey = "base=";
        public static readonly List<SquadSetup> All = new List<SquadSetup>();
        static SquadSetup now; static bool loaded;
        static string Folder { get { return Path.Combine(Reloaded.Folder, "Squads"); } }

        public static SquadSetup Now { get { EnsureLoaded(); return now; } }
        // The saved squad it started from, null when that one is gone.
        public static SquadSetup Base { get { EnsureLoaded(); return All.FirstOrDefault(s => s.Id == now.Id); } }

        static void EnsureLoaded()
        {
            if (loaded) return; loaded = true;
            try
            {
                if (!Directory.Exists(Folder)) { foreach (var s in M.Starters()) { All.Add(s); Write(s); } }
                else foreach (var f in Directory.GetFiles(Folder, "*.txt").OrderBy(f => File.GetCreationTimeUtc(f)).ThenBy(f => f, StringComparer.Ordinal))
                    if (Path.GetFileName(f) != NowFile) try { All.Add(M.Parse(File.ReadAllLines(f), Path.GetFileNameWithoutExtension(f))); } catch (Exception e) { Plugin.Log.LogWarning("[Squad] couldn't read " + f + ": " + e.Message); }
                var n = Path.Combine(Folder, NowFile);
                if (File.Exists(n)) { var l = File.ReadAllLines(n); var from = l.FirstOrDefault(x => x.StartsWith(BaseKey)); now = M.Parse(l, from != null ? from.Substring(BaseKey.Length) : ""); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Squad] couldn't read " + Folder + ": " + e.Message); }
            if (All.Count == 0) All.AddRange(M.Starters());
            if (now != null) M.Gather(now);
            if (now == null) now = (All.FirstOrDefault(s => s.Id == "full-squad") ?? All[0]).Clone();
            Plugin.Log.LogInfo("[Squad] " + All.Count + " saved squads, you bring " + now.Name + " (" + now.Count + ")");
        }

        static bool Write(SquadSetup s)
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllLines(Path.Combine(Folder, s.Id + ".txt"), M.Lines(s).ToArray()); return true; }
            catch (Exception e) { Plugin.Log.LogWarning("[Squad] couldn't save " + s.Name + ": " + e.Message); Toast.Show("Couldn't save the squad"); return false; }
        }
        public static void Remember()
        {
            try { Directory.CreateDirectory(Folder); File.WriteAllLines(Path.Combine(Folder, NowFile), new[] { BaseKey + now.Id }.Concat(M.Lines(now)).ToArray()); }
            catch (Exception e) { Plugin.Log.LogWarning("[Squad] couldn't save the current squad: " + e.Message); }
        }

        // ---------- you ----------
        // The squad as it is now, with what you carry and wear yourself.
        public static SquadSetup Snapshot()
        {
            var s = Now.Clone(); s.Yours = PresetStore.FromCurrent(s.Name, false); s.YourBuilds.Clear(); s.YourGear = SoldierKit.GearText;
            foreach (var slot in new[] { 0, 1, LoadoutModel.Back }) { var e = WeaponPicker.InSlot(slot); if (GunKit.Fits(e)) s.YourBuilds.Add(GunKit.BuildOf(e).ToString()); }
            return s;
        }
        // Not what the saved squad says.
        public static bool Changed { get { var b = Base; return b == null || !M.Same(Snapshot(), b); } }

        // Takes a saved squad. Returns how many of your own weapons are not there now: those slots keep what you have.
        public static int Take(SquadSetup s)
        {
            if (DeployTour.Refuse("take a squad")) return 0;
            now = M.Gather(s.Clone()); int kept = 0;
            if (s.Yours != null)
            {
                foreach (var b in s.YourBuilds) GunKit.Keep(GunBuild.Parse(b));
                if (s.YourGear != null) SoldierKit.GearText = s.YourGear;
                kept = PresetStore.Apply(s.Yours).Count;
            }
            Remember(); return kept;
        }

        // ---------- saving ----------
        public static void SaveOver(SquadSetup old)
        {
            if (DeployTour.Refuse("save a squad")) return; var s = Snapshot(); s.Id = old.Id; s.Name = old.Name;
            if (!Write(s)) return; int i = All.IndexOf(old); if (i >= 0) All[i] = s; else All.Add(s); now = s.Clone(); Remember();
        }
        public static SquadSetup SaveNew(string name)
        {
            if (DeployTour.Refuse("save a squad")) return null; var s = Snapshot(); s.Name = M.UniqueName(name, All); s.Id = M.NewId(s.Name, All.Select(x => x.Id).Concat(new[] { "_now" }));
            if (!Write(s)) return null; All.Add(s); now = s.Clone(); Remember(); return s;
        }
        public static void Rename(SquadSetup s, string name)
        {
            if (DeployTour.Refuse("rename a squad")) return; if (M.CleanName(name).Length == 0) return;
            s.Name = M.UniqueName(name, All, s.Id); Write(s); if (now.Id == s.Id) { now.Name = s.Name; Remember(); }
        }
        public static void Delete(SquadSetup s)
        {
            if (DeployTour.Refuse("delete a squad") || All.Count < 2) return; All.Remove(s);
            try { File.Delete(Path.Combine(Folder, s.Id + ".txt")); } catch (Exception e) { Plugin.Log.LogWarning("[Squad] couldn't delete " + s.Id + ": " + e.Message); }
        }
    }

    internal static class SquadPlan
    {
        static readonly System.Reflection.FieldInfo size = AccessTools.Field(typeof(SpecOpsMode), "nAttackers");
        static SpecOpsMode match; static bool spawning; static int spread;
        static readonly Dictionary<Actor, SquadSoldier> who = new Dictionary<Actor, SquadSoldier>();
        static readonly List<SquadSoldier> came = new List<SquadSoldier>();

        static bool Coop { get { return CoopBridge.Present && CoopBridge.Active; } }
        // This mission starts with the squad you chose.
        public static bool For(GameModeBase m) { return m is SpecOpsMode && !Coop && !GameManager.IsSpectating() && So01Director.RolesOn && WeaponPicker.On; }
        // The squad screen can be used: such a mission, before anyone has spawned.
        public static bool Can { get { var m = GameModeBase.activeGameMode; return For(m) && !ReferenceEquals(match, m); } }

        // SquadRoles: who came, in the order of the attackers behind you. Null = the game's own squad.
        internal static List<SquadSoldier> Came(SpecOpsMode m) { return m != null && ReferenceEquals(match, m) ? came : null; }
        // The jobs nobody came for.
        internal static bool LeftBehind(SquadJob j)
        {
            var m = GameModeBase.activeGameMode; if (m == null || !ReferenceEquals(match, m)) return false;
            return !came.Any(s => M.Jobs(s.Kind).Contains(j));
        }

        // What he should carry in this slot, null = his own pick, or it isn't there in this match.
        internal static Entry Chosen(SquadSoldier s, int slot)
        {
            var w = s != null && s.Items[slot] != null ? PresetStore.Find(s.Items[slot]) : null;
            return w != null && w.Allowed ? w.Ref as Entry : null;
        }

        // His main weapon: what you gave him, else what someone with his job takes. The same every time, so the squad screen shows what comes.
        // Our own guns first (Nick, 29 Dec: "so that reloaded feels like it's own thing"), as far as this army has them.
        internal static Entry Main(SquadSoldier s)
        {
            var own = Chosen(s, SquadSoldier.Main); if (own != null || s == null) return own; int team = GameManager.PlayerTeam(); if (team < 0 || team > 1) return null;
            if (s.Kind == SquadKind.Gunner) return SquadRoles.BestGun(team);
            var all = (s.Kind == SquadKind.Marksman ? So01Director.FarPrimaries(team) : GameManager.instance.gameInfo.team[team].availableWeapons.All()
                .Where(w => w != null && w.usableByAi && !w.hidden && w.slot == WeaponManager.WeaponSlot.Primary && w.type != EntryType.AntiArmor && w.distance != Entry.Distance.Far).ToList()).Where(w => w.prefab != null && !(GunKit.Fits(w) && GunKit.SpecOf(w).Heavy)).ToList();      // the machine gun is the gunner's
            return all.OrderBy(w => GunKit.Fits(w) ? 0 : 1).ThenBy(w => Silencers.CanBeSilent(w.prefab.GetComponent<Weapon>()) ? 0 : 1).ThenBy(w => w.sourceMod == null || w.sourceMod.isOfficialContent ? 0 : 1).ThenBy(w => w.name, StringComparer.Ordinal).FirstOrDefault();
        }
        // The parts on it, null = a gun without parts.
        internal static GunBuild Parts(SquadSoldier s, Entry e)
        {
            var g = GunKit.SpecOf(e); return g == null ? null : s.Build.Length > 0 && GunBuild.GunOf(s.Build) == g ? GunBuild.Parse(s.Build, g) : new GunBuild(g);
        }

        // The parts on a squadmate's gun, null = not one of the squad you chose.
        internal static GunBuild BuildFor(Actor a, Entry e, GunSpec g)
        {
            SquadSoldier s; if (match == null || !ReferenceEquals(match, GameModeBase.activeGameMode) || !who.TryGetValue(a, out s)) return null;
            return Main(s) == e ? Parts(s, e) : new GunBuild(g);
        }

        static void Start(SpecOpsMode m)
        {
            match = null; who.Clear(); came.Clear(); spawning = false;
            if (!For(m) || m.attackerActors == null || m.attackerActors.Length == 0) return;
            var wanted = SquadStore.Now.Mates.Where(s => s != null).Select(s => s.Clone()).ToList(); var ai = m.attackerActors.Where(a => a != null && a.aiControlled).ToList();
            if (wanted.Count > ai.Count) { Plugin.Log.LogWarning("[Squad] " + wanted.Count + " chosen, room for " + ai.Count); wanted.RemoveRange(ai.Count, wanted.Count - ai.Count); }
            for (int i = 0; i < wanted.Count; i++) { who[ai[i]] = wanted[i]; came.Add(wanted[i]); }
            m.attackerActors = m.attackerActors.Where(a => a != null && !a.aiControlled).Concat(ai.Take(wanted.Count)).ToArray(); size.SetValue(m, m.attackerActors.Length);
            match = m; spawning = true; spread = 0;
            Plugin.Log.LogInfo("[Squad] " + SquadStore.Now.Name + ": " + (came.Count == 0 ? "only you" : string.Join(", ", came.Select(s => M.Name(s.Kind)).ToArray())));
        }

        // The game puts everyone on one point. Yours start around you, where the ground is open and level with it.
        const int Ground = 2232321;      // the game's own standing ground mask (SpecOpsMode.SpawnAttackers)
        static Vector3 Beside(Vector3 at, int n)
        {
            var head = at + Vector3.up * 1.2f; RaycastHit hit;
            foreach (float far in new[] { 2.2f, 1.4f })
            {
                var to = head + Quaternion.Euler(0f, 360f / SquadSetup.Places * n + 25f, 0f) * Vector3.forward * far;
                if (!Physics.Linecast(head, to, Ground) && Physics.Raycast(to, Vector3.down, out hit, 2.4f, Ground) && Mathf.Abs(hit.point.y - at.y) < 1f) return hit.point;
            }
            return at;
        }

        // His weapons: what you chose, else what the game gave him. Only the anti-tank soldier brings a launcher.
        static void Arm(Actor a, WeaponManager.LoadoutSet l)
        {
            SquadSoldier s; if (l == null || !who.TryGetValue(a, out s)) return;
            l.primary = Main(s) ?? l.primary; l.secondary = Chosen(s, SquadSoldier.Sidearm) ?? l.secondary;
            // The game gave him gear in three slots. The first is his back now, the other two are for a launcher or the tools of his job (SquadRoles),
            // and one grenade may stay in the last.
            Func<Entry, bool> launcher = e => e != null && e.type == EntryType.AntiArmor; var had = new[] { l.gear1, l.gear2, l.gear3 };
            l.gear1 = Chosen(s, SquadSoldier.Back); l.gear2 = s.Kind == SquadKind.AntiTank ? had.FirstOrDefault(launcher) : null;
            l.gear3 = had.FirstOrDefault(e => e != null && e.prefab != null && e.type == EntryType.Normal && e.prefab.GetComponent<ThrowableWeapon>() != null);
            if (s.Kind != SquadKind.AntiTank || l.gear2 != null) return;
            var ai = a.controller as AiActorController; if (ai == null) return;
            var was = ai.loadoutStrategy.type; ai.loadoutStrategy.type = EntryType.AntiArmor;
            try { var e = WeaponManager.GetAiWeaponLargeGear(ai.loadoutStrategy, a.team); if (launcher(e)) l.gear2 = e; } finally { ai.loadoutStrategy.type = was; }
        }

        [HarmonyPatch]
        internal static class Patches
        {
            // As many as a squad can have; who really comes is decided when you deploy. After the mortar's own seventh squadmate.
            [HarmonyPatch(typeof(SpecOpsMode), "SetDifficultyFlags"), HarmonyPostfix, HarmonyPriority(Priority.Last)]
            static void Size(SpecOpsMode __instance, ref int ___nAttackers)
            {
                try { if (For(__instance)) ___nAttackers = SquadSetup.Places + 1; } catch (Exception e) { Plugin.Log.LogWarning("[Squad] size: " + e.Message); }
            }

            [HarmonyPatch(typeof(SpecOpsMode), "SpawnAttackers"), HarmonyPrefix, HarmonyPriority(Priority.First)]
            static void Before(SpecOpsMode __instance)
            {
                try { Start(__instance); } catch (Exception e) { match = null; spawning = false; Plugin.Log.LogWarning("[Squad] the game's own squad this time: " + e); }
            }
            [HarmonyPatch(typeof(SpecOpsMode), "SpawnAttackers"), HarmonyFinalizer]
            static void After() { spawning = false; }

            [HarmonyPatch(typeof(Actor), "SpawnAt"), HarmonyPrefix]
            static void Spawn(Actor __instance, ref Vector3 __0, ref WeaponManager.LoadoutSet __2)
            {
                if (!spawning) return;
                try { if (__instance.aiControlled) __0 = Beside(__0, spread++); } catch (Exception e) { Plugin.Log.LogWarning("[Squad] place: " + e.Message); }
                try { if (__instance.aiControlled) Arm(__instance, __2); else __2 = ExtraSlots.ForSpecOps(__2) ?? __2; } catch (Exception e) { Plugin.Log.LogWarning("[Squad] weapons: " + e.Message); }
            }
        }
    }
}
