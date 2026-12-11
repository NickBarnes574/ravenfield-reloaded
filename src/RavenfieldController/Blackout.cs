// Blackout (TR-2 / TR-3, plan https://claude.ai/artifact/9YhTXZWfK2ZSXyfpZFdXvr, level 3 in Nick's notes): a plain
// dark cover for short gameplay transitions that would otherwise show a frozen or unfinished screen. It goes up fully
// in the frame it is asked for (the blocking work starts next frame, so it is drawn first), says nothing for short
// waits, and lifts once its owner's readiness check holds, fading over 0.25 s. While it is up, Reloaded screens and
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

        public static bool Showing => root != null && root.activeSelf;
        public static bool Covering => Showing && revealAt < 0f;
        public static string Owner => Showing ? owner : "";
        // Controller input to Reloaded screens stops while the cover is up, and after it lifts until buttons are up
        // (so a held A from the pause menu or the deploy screen can't act on what comes next).
        public static bool BlocksInput => Showing || releaseUntil >= 0f;

        // Up now, fully opaque. A second request replaces the owner and its check (one cover at a time).
        public static void Show(string who, string captionText, Func<string> statusText, Func<bool> isReady, float timeoutSeconds)
        {
            try
            {
                if (root == null) Build();
                bool was = Covering;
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
            Plugin.Log.LogInfo("[Blackout] lifted by " + owner);
        }

        public static void Tick()
        {
            if (releaseUntil >= 0f && (!Plugin.Pad.AnyInput || Time.unscaledTime > releaseUntil)) releaseUntil = -1f;
            if (!Showing) return;
            float now = Time.unscaledTime;
            bool ok = false;
            if (revealAt < 0f) { try { ok = ready == null || ready(); } catch (Exception e) { Plugin.Log.LogWarning("[Blackout] ready check: " + e.Message); ok = true; } }
            if (ok) { if (readySince < 0f) readySince = now; } else readySince = -1f;
            facts.SinceShown = now - shownAt;
            facts.ReadyFor = readySince < 0f ? 0f : now - readySince;
            facts.Timeout = timeout;
            facts.SinceReveal = revealAt < 0f ? -1f : now - revealAt;
            var step = BlackoutModel.Next(facts);
            if (step == BlackoutStep.Reveal && revealAt < 0f)
            {
                revealAt = now;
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
        static int fromScene;

        internal static void Begin()
        {
            if (Loading.Covering) return;   // a loading curtain already covers this (for example a failed load)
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
            return Kit.AnyOpen || Frontend.CoverOn;
        }
    }
}
