// Spec Ops squad takeover (Nick 25 Dec): when you are killed you take over the next living soldier of your squad and
// assume command, instead of losing the mission. The squad is your remaining lives; defeat comes when nobody is left.
// The swap itself is the game's own (ActorManager.PlayerTakeOverBot, what Skirmish uses): the player's actor respawns
// with the soldier's position, weapons, ammo and seat, and the soldier is removed. Around it we:
//   - hold the native defeat (SpecOpsMode.Update) and the extraction lift-off while a takeover is running;
//   - carry the squad rules, the mission's squad reference and enemy orders over to the new squad;
//   - keep the roster right: you go by the soldier's name, the body left behind gets yours.
// Single player only: co-op keeps RavenM's own defeat rules until the co-op slice. Rules in SquadTakeoverModel.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class SquadTakeover
    {
        const float ViewHeight = 50f;     // the game's own Skirmish takeover height (SkirmishMode.PlayerTakeOverBot)

        static SpecOpsMode match;         // the mission the state below belongs to
        static int[] numbers;             // roster number per attackerActors slot (0-based)
        static Coroutine running;
        static bool failed;               // a takeover went wrong: the game's own defeat runs
        static float startedAt;
        static Actor target;
        static Squad oldSquad;
        static bool nightVision;
        static AudioClip viewClip, swapClip;

        static bool Coop { get { return CoopBridge.Present && CoopBridge.Active; } }
        static SpecOpsMode Mode { get { return GameModeBase.activeGameMode as SpecOpsMode; } }
        static bool Allowed(SpecOpsMode so) { return so != null && !Coop && !GameManager.IsSpectating() && So01Director.TakeoverOn; }

        // A takeover is under way: the player is dead, the mission is not over.
        public static bool Running { get { return running != null && match != null && ReferenceEquals(match, Mode); } }
        // The view has moved to the next soldier (the death card steps aside).
        public static bool Viewing { get; private set; }
        public static string NextName { get { return Running && target != null ? target.name : ""; } }

        // The roster number of an attacker slot, for callsign names ("TALON-2").
        public static int Number(SpecOpsMode so, int slot)
        {
            return ReferenceEquals(so, match) && numbers != null && slot < numbers.Length ? numbers[slot] : slot;
        }

        // SquadSwitch: you and the soldier in that slot trade names, so also roster numbers.
        public static void TradeNumbers(SpecOpsMode so, int slot) { Begin(so); SquadTakeoverModel.Swap(numbers, slot); }

        static void Begin(SpecOpsMode so)
        {
            if (ReferenceEquals(so, match)) return;
            match = so; running = null; failed = false; target = null; oldSquad = null; Viewing = false;
            numbers = Enumerable.Range(0, so.attackerActors != null ? so.attackerActors.Length : 0).ToArray();
        }

        // ---------- the moment of death ----------
        static void OnDying() { try { nightVision = NightVision.isEnabled; } catch { nightVision = false; } }

        static void OnDied(FpsActorController c)
        {
            var so = Mode;
            if (!Allowed(so) && !Revive.On) return;
            Begin(so);
            // The squad is leaderless for a few seconds: without this it asks for a new order and wanders off to a flag.
            oldSquad = c.playerSquad;
            if (oldSquad != null) oldSquad.allowRequestNewOrders = false;
        }

        static int NextSlot(SpecOpsMode so)
        {
            var a = so.attackerActors;
            if (a == null) return -1;
            return SquadTakeoverModel.Next(
                a.Select(x => x != null && x.aiControlled && !x.dead).ToList(),
                a.Select(x => x != null && (x.fallenOver || x.IsSwimming() || x.IsOnLadder())).ToList());
        }

        // Revive: may you take over instead of waiting for help?
        internal static bool CanTakeOver(SpecOpsMode so) { return Allowed(so) && !failed && NextSlot(so) >= 0; }

        // Replaces "player.dead" in SpecOpsMode.Update: true = the game's defeat sequence starts.
        internal static bool PlayerLost(Actor player)
        {
            if (!player.dead) return false;
            var so = Mode;
            try
            {
                if (!GameManager.gameOver && !(failed && ReferenceEquals(so, match)) && Revive.HoldsDefeat(player)) return false;   // a squadmate is coming to revive you
                if (!Allowed(so) || GameManager.gameOver) return true;
                Begin(so);
                if (failed) return true;
                if (running != null)
                {
                    if (Time.time - startedAt > SquadTakeoverModel.Timeout) { Stop("timed out"); return true; }
                    if (NextSlot(so) < 0) { Stop("nobody left"); return true; }
                    return false;
                }
                int next = NextSlot(so);
                if (next < 0) { Plugin.Log.LogInfo("[Takeover] nobody left: defeat"); return true; }
                target = so.attackerActors[next];
                startedAt = Time.time;
                Plugin.Log.LogInfo("[Takeover] " + player.name + " killed, next is " + target.name);
                So01Director.Write("[" + So01Director.Now() + "] player killed (" + player.name + "), takeover: next is " + target.name);
                running = so.StartCoroutine(Sequence(so, player));
                return false;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Takeover] " + e); Stop("error"); return true; }
        }

        // Gives the screen and camera back and leaves the outcome to the game.
        static void Stop(string why)
        {
            Plugin.Log.LogInfo("[Takeover] stopped: " + why);
            failed = true;
            if (running != null && match != null) match.StopCoroutine(running);
            running = null; Viewing = false;
            if (target != null) target.isInvulnerable = false;
            FpsActorController.ReleaseThirdPersonCameraControl();
            EffectUi.FadeIn(EffectUi.FadeType.FullScreen, SquadTakeoverModel.FadeSeconds, Color.black);
        }

        // ---------- the sequence ----------
        static IEnumerator Sequence(SpecOpsMode so, Actor player)
        {
            string fallen = player.name;
            Plugin.Instance.StartCoroutine(Radio(so, "actorFrown", target.name, SquadTakeoverModel.ManDown(fallen, target.name)));
            yield return new WaitForSeconds(SquadTakeoverModel.CardSeconds);
            while (true)
            {
                EffectUi.FadeOut(EffectUi.FadeType.FullScreen, SquadTakeoverModel.FadeSeconds, Color.black);
                yield return new WaitForSeconds(SquadTakeoverModel.FadeSeconds);
                if (GameManager.gameOver) { Stop("match over"); yield break; }
                if (!View(so)) yield break;
                yield return new WaitForSeconds(SquadTakeoverModel.ViewSeconds);
                EffectUi.FadeOut(EffectUi.FadeType.FullScreen, SquadTakeoverModel.FadeSeconds, Color.black);
                yield return new WaitForSeconds(SquadTakeoverModel.FadeSeconds);
                if (GameManager.gameOver) { Stop("match over"); yield break; }
                if (target != null && !target.dead) break;
                // Something the protection doesn't cover (a script, falling out of the map): go to the one after.
            }
            if (!Swap(so, player)) yield break;
            running = null; Viewing = false;
            int left = LocalPlayer.squad != null ? LocalPlayer.squad.aiMembers.Count : 0;
            Plugin.Instance.StartCoroutine(Radio(so, "hqNeutral", null, SquadTakeoverModel.Acknowledge(player.name, left)));
        }

        // From above onto the next soldier, who can't be killed until you have him.
        static bool View(SpecOpsMode so)
        {
            try
            {
                int slot = NextSlot(so);
                if (slot < 0) { Stop("nobody left"); return false; }
                if (target != null) target.isInvulnerable = false;
                target = so.attackerActors[slot];
                target.isInvulnerable = true;
                ((AiActorController)target.controller).FreezeFacingDirection();
                KillCamera.Hide();
                FpsActorController.TakeThirdPersonCameraControl();
                var cam = LocalPlayer.controller.tpCamera.transform;
                cam.position = target.CenterPosition() + new Vector3(0f, ViewHeight, 0f);
                cam.rotation = Quaternion.LookRotation(Vector3.down, target.controller.FacingDirection());
                Viewing = true;
                EffectUi.FadeIn(EffectUi.FadeType.FullScreen, SquadTakeoverModel.FadeSeconds, Color.black);
                if (!Death.Enabled) Toast.Show(target.name + " takes command", 3f);
                Play(so, true);
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Takeover] view: " + e); Stop("error"); return false; }
        }

        static bool Swap(SpecOpsMode so, Actor player)
        {
            try
            {
                int slot = Array.IndexOf(so.attackerActors, target);
                var taken = target;
                string name = taken.name, fallen = player.name;
                // The game's squad may already be a new one (it forms one around you on spawn), so note who follows now.
                var followers = Followers(so, taken);
                var body = Revive.BeforeTakeover(player, taken);
                foreach (var w in taken.weapons) TopUp(w);
                taken.InstantlyReloadCarriedWeapons();
                if (LoadoutUi.IsOpen()) LoadoutUi.Hide();
                FpsActorController.ReleaseThirdPersonCameraControl();
                taken.isInvulnerable = false;
                LeaderGlass.BeforeTakeover(player, taken);
                ActorManager.PlayerTakeOverBot(taken);        // logs its own exceptions instead of throwing
                if (player.dead) { Stop("the game's takeover failed"); return false; }

                player.hasHeroArmor = true;                   // as SpawnAttackers gives every attacker
                player.name = name; taken.name = fallen;
                SquadTakeoverModel.Swap(numbers, slot);
                SquadRoles.OnTakeover(taken, player);         // a specialist's job comes along
                Revive.AfterTakeover(player, taken, body);
                Reform(so, followers);
                var squad = LocalPlayer.squad;
                Play(so, false);
                Plugin.Log.LogInfo("[Takeover] you are now " + name + ", " + squad.aiMembers.Count + " soldier(s) with you");
                So01Director.Write("[" + So01Director.Now() + "] takeover done: you are " + name + ", " + squad.aiMembers.Count + " with you, " + (Time.time - startedAt).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s after the death");
                target = null;
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("[Takeover] swap: " + e);
                if (player.dead) { Stop("error"); return false; }
                return true;                                  // you are alive: play on
            }
        }

        // Who follows you, before the game gives you a new squad (it does whenever you spawn).
        internal static List<AiActorController> Followers(SpecOpsMode so, Actor except)
        {
            return so.attackerActors.Where(x => x != null && x != except && x.aiControlled && !x.dead).Select(x => x.controller as AiActorController)
                .Where(c => c != null && c.squad != null && c.squad == oldSquad).ToList();
        }

        // You are alive again, by takeover or revive: the squad, its rules and the enemy's orders move over to your new squad.
        internal static void Reform(SpecOpsMode so, List<AiActorController> followers)
        {
            var squad = LocalPlayer.squad;
            foreach (var c in followers) if (!c.actor.dead && c.squad != squad) c.ChangeToSquad(squad);
            if (oldSquad != null)
            {
                squad.engagementRule = oldSquad.engagementRule;
                squad.followersInvisibleToUnalertedSquads = oldSquad.followersInvisibleToUnalertedSquads;
            }
            squad.SetFormationSize(2f, 0.5f);                 // as SpecOpsMode.SpawnAttackers sets it
            so.attackerSquad = squad;
            foreach (var team in ActorManager.instance.squadsOnTeam)
                foreach (var s in team)
                    if (s.order != null && s.order.targetSquad != null && s.order.targetSquad == oldSquad) s.order.targetSquad = squad;
            if (nightVision && !NightVision.isEnabled) GameManager.EnableNightVision();
            oldSquad = null;
        }

        // Skirmish's own rule: at least two resupplies of ammo in every weapon you take over.
        static void TopUp(Weapon w)
        {
            if (w == null || !w.AllowsResupply()) return;
            int want = w.configuration.resupplyNumber * 2, have = w.spareAmmo + w.ammo;
            if (have < want) w.spareAmmo += want - have;
        }

        // The Skirmish mode's own takeover sounds, when its prefab is loaded; silent otherwise.
        static void Play(SpecOpsMode so, bool view)
        {
            try
            {
                if (viewClip == null)
                {
                    var prefab = GameModeInfo.officialSkirmish != null ? GameModeInfo.officialSkirmish.prefab : null;
                    var sk = prefab != null ? prefab.GetComponent<SkirmishMode>() : null;
                    if (sk != null) { viewClip = sk.satelliteAudio; swapClip = sk.controlBotAudio; }
                }
                var clip = view ? viewClip : swapClip;
                if (clip == null) return;
                var src = so.GetComponent<AudioSource>();
                if (src == null) { src = so.gameObject.AddComponent<AudioSource>(); src.spatialBlend = 0f; src.playOnAwake = false; }
                src.PlayOneShot(clip);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Takeover] sound: " + e.Message); }
        }

        // ---------- radio (the game's own dialog; waits for a line in progress, never talks over it) ----------
        static IEnumerator Radio(SpecOpsMode so, string poseField, string speaker, string text)
        {
            float until = Time.time + 8f;
            yield return new WaitForSeconds(0.6f);
            while (Time.time < until && IngameDialog.instance != null && IngameDialog.IsActorTalking()) yield return null;
            if (so == null || GameManager.gameOver || IngameDialog.instance == null || IngameDialog.IsActorTalking()) yield break;
            string pose = So01Director.Field(so.dialog, poseField) as string;
            if (string.IsNullOrEmpty(pose)) yield break;
            string who = speaker ?? (RadioComms.ScriptOn ? RadioScript.NameOf(RadioScript.RoleOf(pose, ""), "", Callsign.Value) : "HQ") ?? "";
            HqRadio.Speaking = true;                          // already worded and named: portrait and role only
            try { IngameDialog.PrintActorText(pose, text, who); }
            finally { HqRadio.Speaking = false; }
            IngameDialog.HideAfter(HqRadioModel.HoldSeconds(text));
        }

        [HarmonyPatch]
        internal static class Patches
        {
            [HarmonyPatch(typeof(FpsActorController), "Die")]
            [HarmonyPrefix]
            static void Dying() { OnDying(); }                // the game switches night vision off in Die

            [HarmonyPatch(typeof(FpsActorController), "Die")]
            [HarmonyPostfix]
            static void Died(FpsActorController __instance)
            {
                try { OnDied(__instance); } catch (Exception e) { Plugin.Log.LogWarning("[Takeover] death: " + e.Message); }
            }

            [HarmonyPatch(typeof(SpecOpsMode), "Update")]
            [HarmonyTranspiler]
            static IEnumerable<CodeInstruction> Defeat(IEnumerable<CodeInstruction> instructions)
            {
                var codes = new List<CodeInstruction>(instructions);
                try
                {
                    int n = SquadTakeoverModel.Patch(codes, AccessTools.Field(typeof(ActorManager), "player"), AccessTools.Field(typeof(Actor), "dead"),
                        AccessTools.Method(typeof(SquadTakeover), "PlayerLost"));
                    if (n == 1) Plugin.Log.LogInfo("[Takeover] ready");
                    else Plugin.Log.LogWarning("[Takeover] defeat check found " + n + " times (expected 1): native defeat may apply");
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Takeover] not available: " + e.Message); }
                return codes;
            }

            // The extraction helicopter doesn't leave while you are between soldiers.
            [HarmonyPatch(typeof(Ravenfield.SpecOps.ExfilHelicopter), "AllAttackersPickedUp")]
            [HarmonyPostfix]
            static void PickedUp(ref bool __result) { if (Running || Revive.Helper.Length > 0) __result = false; }
        }
    }
}
