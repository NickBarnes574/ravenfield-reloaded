// Blackout (TR-2 / TR-3, plan https://claude.ai/artifact/9YhTXZWfK2ZSXyfpZFdXvr, level 3 in Nick's notes): a plain
// dark cover for short gameplay transitions that would otherwise show a frozen or unfinished screen. Through() fades it
// in over the old screen and only then runs the change; Show() puts it up fully in the frame it is asked for (the
// blocking work starts next frame, so it is drawn first). It says nothing for short waits, and lifts once its owner's
// readiness check holds, fading out when the long frames are over (CoverFade). While it is up, Reloaded screens and
// menu navigation get no controller input, and after it lifts input waits until every button is released.
// Rules in BlackoutModel.cs (pure, tested).
using System;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Blackout
    {
        static GameObject root, textBox;
        static CanvasGroup group;
        static Text caption, status;
        static RectTransform segment;

        static string owner = "";
        static Func<bool> ready;
        static Func<string> statusOf;
        static float shownAt, readySince = -1f, revealAt = -1f, timeout, releaseUntil = -1f;
        static readonly BlackoutFacts facts = new BlackoutFacts();
        static readonly CoverFade fade = new CoverFade();
        static Action then;       // Through: the change to make once the screen is dark
        static float fadeFrom;    // how dark it already was when that began

        public static bool Showing => root != null && root.activeSelf;
        public static bool Covering => Showing && revealAt < 0f;
        public static string Owner => Showing ? owner : "";
        // Controller input to Reloaded screens stops while the cover is up, and after it lifts until buttons are up
        // (so a held A from the pause menu or the deploy screen can't act on what comes next).
        public static bool BlocksInput => Showing || releaseUntil >= 0f;

        // IMGUI (markers, reticles, prompts) draws over every canvas: off while the cover is more than half there.
        public static bool HidesOverlays => Showing && group.alpha > 0.5f;
        // Fading in, the change hasn't been made yet.
        public static bool Pending => then != null;

        // Not in a co-op session: there the other player's game follows ours, and RavenM can hold a start.
        public static bool CanFade
        {
            get
            {
                try { if (CoopBridge.Present && CoopBridge.Active) return false; } catch { }
                return Kit.Animations && !Covering && !Loading.Covering;
            }
        }

        // Fades to dark over the screen as it is, runs the change, then fades into what is there afterwards. A second
        // request while one is under way is a double press and is ignored. Runs at once when it can't fade.
        public static void Through(string who, Action change)
        {
            if (Pending) return;
            if (!CanFade) { change(); return; }
            float dark = Showing ? group.alpha : 0f;
            Show(who, "", null, () => false, 0f);
            if (!Covering) { change(); return; }   // the cover could not be built
            group.alpha = fadeFrom = dark;
            fade.Start(Tokens.Motion.CoverInMs, false);
            then = change;
        }

        // Up now, fully opaque. A second request replaces the owner and its check (one cover at a time).
        public static void Show(string who, string captionText, Func<string> statusText, Func<bool> isReady, float timeoutSeconds)
        {
            try
            {
                if (root == null) Build();
                bool was = Covering;
                then = null;
                owner = who ?? ""; ready = isReady; statusOf = statusText; timeout = timeoutSeconds;
                if (!was) shownAt = Time.unscaledTime;
                readySince = revealAt = -1f;
                caption.text = (captionText ?? "").ToUpperInvariant();
                status.text = "";
                textBox.SetActive(false);
                group.alpha = 1f;
                root.SetActive(true);
                Plugin.Log.LogInfo("[Blackout] up: " + owner + (was ? " (took over)" : ""));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Blackout] " + e); }
        }

        // The owner gives up its cover now (for example another cover took over the screen).
        public static void Lift(string who)
        {
            if (!Showing || owner != who || revealAt >= 0f) return;
            revealAt = Time.unscaledTime;
            StartReveal();
            Plugin.Log.LogInfo("[Blackout] lifted by " + owner);
        }

        static void StartReveal() => fade.Start(Kit.Animations ? Tokens.Motion.CoverOutMs : 0f, true);

        // Through: darker until fully dark, then make the change.
        static void TickIn()
        {
            float t = fade.Step(Time.unscaledDeltaTime);
            group.alpha = Mathf.Max(fadeFrom, MotionModel.Smooth(t));
            if (t < 1f) return;
            var change = then;
            then = null;
            string who = owner;
            try { change(); }
            catch (Exception e) { Plugin.Log.LogWarning("[Blackout] " + who + ": " + e); }
            // The change may have put its own cover up (Show, with its own check). Otherwise what comes next is there already:
            // the loading curtain, or the same screen if nothing happened.
            if (owner == who && ready != null && timeout <= 0f) { ready = null; timeout = 5f; }
        }

        public static void Tick()
        {
            if (releaseUntil >= 0f && (!Plugin.Pad.AnyInput || Time.unscaledTime > releaseUntil)) releaseUntil = -1f;
            if (!Showing) return;
            if (Pending) { TickIn(); return; }
            float now = Time.unscaledTime;
            bool ok = false;
            if (revealAt < 0f) { try { ok = ready == null || ready(); } catch (Exception e) { Plugin.Log.LogWarning("[Blackout] ready check: " + e.Message); ok = true; } }
            if (ok) { if (readySince < 0f) readySince = now; } else readySince = -1f;
            facts.SinceShown = now - shownAt;
            facts.ReadyFor = readySince < 0f ? 0f : now - readySince;
            facts.Timeout = timeout;
            facts.SinceReveal = revealAt < 0f ? -1f : fade.Step(Time.unscaledDeltaTime) * BlackoutModel.FadeOut;
            var step = BlackoutModel.Next(facts);
            if (step == BlackoutStep.Reveal && revealAt < 0f)
            {
                revealAt = now;
                StartReveal();
                Plugin.Log.LogInfo("[Blackout] reveal: " + owner + (facts.ReadyFor > 0f ? " ready" : " TIMEOUT") + " after " + facts.SinceShown.ToString("0.00") + " s");
                facts.SinceReveal = 0f;
            }
            else if (step == BlackoutStep.Done)
            {
                root.SetActive(false);
                owner = ""; ready = null; statusOf = null;
                releaseUntil = Time.unscaledTime + 1f;
                return;
            }
            group.alpha = BlackoutModel.Alpha(facts);
            bool text = revealAt < 0f && BlackoutModel.ShowText(facts.SinceShown) && caption.text.Length > 0;
            if (textBox.activeSelf != text) textBox.SetActive(text);
            if (text)
            {
                string s = "";
                try { if (statusOf != null) s = statusOf() ?? ""; } catch { }
                if (status.text != s) status.text = s;
                // Indeterminate: one short segment that moves only while frames are drawn (same as the loading band).
                float x = Mathf.Repeat(now * 0.35f, 1.18f) - 0.18f;
                segment.anchorMin = new Vector2(Mathf.Clamp01(x), 0f); segment.anchorMax = new Vector2(Mathf.Clamp01(x + 0.18f), 1f);
            }
        }

        static void Build()
        {
            // Above the loading curtain (31000), below the startup screen (31500) and the splash (32000).
            root = Kit.MakeCanvas("RF Blackout", 31100);
            Kit.TrackMenuScale(root.GetComponent<CanvasScaler>());
            group = root.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true; group.interactable = false;
            var bg = Kit.Place(Kit.Child("Background", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(bg, Theme.Background, false).raycastTarget = true;   // swallows clicks on whatever is underneath

            textBox = Kit.Child("Text", root.transform);
            Kit.Fill(textBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-300, -40), new Vector2(300, 40));
            caption = Kit.Label(textBox.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerCenter,
                new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(0, 6), Vector2.zero);
            status = Kit.Label(textBox.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperCenter,
                new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(0, -2));
            // Track: 200 x 3 at the 1080 reference, under the status line (the band's indeterminate bar, centered).
            var track = Kit.Place(Kit.Child("Track", textBox.transform), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-100, -18), new Vector2(100, -15));
            Kit.Img(track, Theme.Thumbnail, false);
            var seg = Kit.Place(Kit.Child("Segment", track.transform), Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Kit.Img(seg, Theme.Accent, false);
            segment = (RectTransform)seg.transform;
            textBox.SetActive(false);
            root.SetActive(false);
        }
    }
}

namespace RavenfieldController
{
    // TR-2: returning to the menu (pause End match, AAR Main menu / Edit settings, co-op host closes, guest
    // disconnected, connect failure). GameManager.ReturnToMenu loads the menu scene synchronously next frame; without
    // a cover the pause menu or AAR stayed on screen, frozen with its focus ring, and the stock menu could flash.
    // Lifts once the menu scene has replaced the old one and a Reloaded screen (or the frontend's own dark cover) is
    // up; with the Reloaded frontend off, once the game's menu is there.
    internal static class ReturnCover
    {
        const string Owner = "return to menu";
        const float Timeout = 8f;   // safety net: the menu is a safe place to reveal onto
        const float PageWait = 2f;  // the menu is there but no page opened: reveal onto the frontend's dark cover
        static int fromScene;
        static float menuSince;

        internal static void Begin()
        {
            if (Loading.Covering) return;   // a loading curtain already covers this (for example a failed load)
            menuSince = -1f;
            fromScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            string phase = "Off";
            try { phase = CoopBridge.Present ? CoopBridge.Phase : "Off"; } catch { }
            bool lobby = phase != "Off" && phase != "Closing";
            Blackout.Show(Owner, lobby ? "Returning to lobby" : "Returning to menu", null, Ready, Timeout);
        }

        static bool Ready()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle == fromScene) return false;
            if (!GameManager.IsInMainMenu()) return false;
            var menu = MainMenu.instance;
            if (menu == null || !menu.isActiveAndEnabled) return false;
            if (Reloaded.SplashShowing || Startup.Showing) return true;
            if (!Frontend.Enabled) return true;
            // The page itself, not the dark cover it opens over: otherwise the fade shows nothing and the page pops in after it.
            if (menuSince < 0f) menuSince = Time.unscaledTime;
            return Kit.AnyOpen || (Frontend.CoverOn && Time.unscaledTime - menuSince > PageWait);
        }
    }
}

namespace RavenfieldController
{
    // TR-3: the first deploy of a match. After DEPLOY the game closes the deploy screen at once but only spawns you at
    // its next respawn wave (GameModeBase.SpawnWaveRoutine waits the full respawn time, 5 s by default), and until then
    // shows the map's fixed scenery camera. The blackout covers that wait, says "Deploying in N" from the game's own
    // countdown if it lasts, and lifts when you are alive with your own camera. Spawn timing is unchanged.
    // Respawns after a death keep the death card (it already covers that wait); the game fades in from black itself.
    internal static class DeployCover
    {
        const string Owner = "first deploy";
        static readonly System.Reflection.FieldInfo acceptedOnce = HarmonyLib.AccessTools.Field(typeof(LoadoutUi), "hasAcceptedLoadoutOnce");

        internal static bool IsFirst()
        {
            try { return LoadoutUi.instance != null && acceptedOnce != null && !(bool)acceptedOnce.GetValue(LoadoutUi.instance); }
            catch { return false; }
        }

        // The press on DEPLOY: dark first, then the game's own deploy (which closes the screen at once). True = under way.
        static bool dark;
        internal static bool FadeFirst(LoadoutUi ui)
        {
            var a = LocalPlayer.actor;
            if (dark || a == null || !a.dead || !IsFirst() || GameManager.IsSpectating()) return false;
            if (!Blackout.CanFade && !Blackout.Pending) return false;
            Blackout.Through(Owner, () => { dark = true; try { if (ui != null) ui.OnDeployClick(); } finally { dark = false; } });
            return true;
        }

        internal static void Begin()
        {
            var a = LocalPlayer.actor;
            if (a == null || !a.dead || GameManager.IsSpectating() || Loading.Covering) return;
            lastReason = null;
            float wait = 5f;
            try { wait = Mathf.Clamp(GameManager.GameParameters().GetRespawnTime(), 1f, 120f); } catch { }
            Blackout.Show(Owner, "Deploying", Status, Ready, wait + 10f);   // safety net: one wave plus 10 s
        }

        static string Status()
        {
            try
            {
                var gm = GameModeBase.activeGameMode;
                if (gm == null || !gm.allowDefaultRespawn) return BlackoutModel.DeployStatus(0, false);
                bool show = gm.ShowRemainingTimeToPlayerSpawn();
                return BlackoutModel.DeployStatus(show ? gm.TimeToPlayerRespawn() : 0, show);
            }
            catch { return BlackoutModel.DeployStatus(0, false); }
        }

        static string lastReason;

        static bool Ready()
        {
            string why = ReadyReason();
            if (why != null && why != lastReason) Plugin.Log.LogInfo("[Blackout] deploy ready: " + why);
            lastReason = why;
            return why != null;
        }

        // Why the cover may lift now, or null to keep it up.
        static string ReadyReason()
        {
            // Never trap the player: the pause menu, the deploy screen again, the end of the match or spectating reveal.
            if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) return "pause menu";
            if (LoadoutUi.instance != null && LoadoutUi.IsOpen()) return "deploy screen";
            if (GameManager.gameOver) return "game over";
            if (GameManager.IsSpectating()) return "spectating";
            if (Kit.AnyOpen) return "Reloaded screen";
            var a = LocalPlayer.actor;
            var c = LocalPlayer.controller as FpsActorController;
            if (a == null || c == null) return "no player";
            var scenery = SceneryCamera.instance != null ? SceneryCamera.instance.camera : null;
            var cam = c.GetActiveCamera();
            bool otherCamera = c.IsUsingOverrideCamera() && cam != null && cam != scenery;
            // Spec Ops' own insertion cinematic takes the camera: reveal onto it. Elsewhere a camera the map itself
            // puts over the player (AutoOverridePlayerCamera, possibly in some maps or night scenery) is not the spawn, so the
            // cover waits for the player (0.79.0.2: it used to lift at once there).
            if (otherCamera && GameModeBase.activeGameMode is SpecOpsMode) return "Spec Ops intro camera";
            if (a.dead) return null;
            if (otherCamera) return "alive, map camera";
            if (c.IsUsingOverrideCamera()) return null;
            if (scenery != null && scenery.enabled) return null;
            return IngameUI.instance == null || IngameUI.IsVisible() ? "alive" : null;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.OnDeployClick))]
    internal static class DeployCoverPatch
    {
        // Priority.First: decide before other prefixes (RavenM's co-op hold) can skip the call.
        [HarmonyLib.HarmonyPrefix, HarmonyLib.HarmonyPriority(HarmonyLib.Priority.First)]
        static void Prefix(out bool __state) { __state = DeployCover.IsFirst(); }

        // Only when the deploy really ran (RavenM holds the first deploy while the other player loads).
        [HarmonyLib.HarmonyPostfix]
        static void Postfix(bool __state, bool __runOriginal)
        {
            if (!__runOriginal || !__state) return;
            try { DeployCover.Begin(); } catch (System.Exception e) { Plugin.Log.LogWarning("[Blackout] deploy: " + e.Message); }
        }
    }
}
