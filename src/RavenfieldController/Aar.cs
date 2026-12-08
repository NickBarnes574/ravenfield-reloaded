// After Action Report (v0.60.0, L03; boards AAR 1-4, plan https://claude.ai/artifact/2rpP9jMej5y4imUQDrPCSr).
// The game ends every non-campaign match the same way: Win -> VictoryUi.EndGame -> victory camera ->
// GameManager.OnGameEnded (~18.5 s later) -> menu. We copy the results at EndGame (before anything is
// destroyed), hold OnGameEnded, and open the report ~6 s after the result. Retry is the game's own
// RestartLevel (same map entry, GameModeParameters, armies and mutators). Campaign, spectating, neverending
// battles, script-consumed endings and map lists (until v0.60.1) keep their own flow.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Aar
    {
        static ConfigEntry<bool> enabled;
        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Interface", "AfterActionReport", true, "After a match ends, show the After Action Report (results, Play again / Retry, End game) instead of going straight back to the menu. Campaign and map lists keep their own flow.");
        }
        public static bool Enabled => enabled == null || enabled.Value;

        internal static MatchRecord Record;
        static bool handling;
        static float endedAt = -1f, startAt = -1f;
        static VictoryUi seenVictory;
        internal static readonly TransitionLock Lock = new TransitionLock();
        static readonly BarFacts bar = new BarFacts();

        public static bool Handling => handling;

        // ---------- match end ----------
        internal static void OnEndGame(int winner)
        {
            bool spectating = GameManager.IsSpectating();
            handling = AarModel.Handles(Enabled, GameManager.gameOver, GameManager.IsPlayingCampaign(), spectating, MapLists.Running);
            Plugin.Log.LogInfo("[AAR] match ended, winner " + winner + (handling ? ": report" : ": game's own flow"));
            if (!handling) return;
            Lock.Reset();
            endedAt = Time.unscaledTime;
            try { Record = Capture(winner); }
            catch (Exception e) { Plugin.Log.LogWarning("[AAR] capture: " + e); handling = false; }
        }

        static MatchRecord Capture(int winner)
        {
            var r = new MatchRecord { Winner = winner, PlayerTeam = GameManager.PlayerTeam() };
            var mode = GameModeBase.activeGameMode;
            r.SpecOps = mode is SpecOpsMode;
            try { var p = GameManager.GameParameters(); if (p != null && p.gameMode != null) r.Mode = p.gameMode.name; } catch { }
            var gm = GameManager.instance;
            if (gm != null && gm.lastMapEntry != null) r.Map = Lookup.MapName(gm.lastMapEntry);
            for (int t = 0; t < 2; t++) { try { var n = gm.GetTeamName(t); if (!string.IsNullOrEmpty(n)) r.TeamName[t] = n; } catch { } }
            r.Seconds = startAt >= 0f ? Time.unscaledTime - startAt : -1f;

            var tr = GameManager.gameResultsTracker;
            if (tr != null)
            {
                r.HasTracker = true;
                r.Kills = tr.playerKills; r.Deaths = tr.playerDeaths; r.Streak = tr.longestKillStreak;
                r.Vehicles = tr.groundDestroyed + tr.navalDestroyed + tr.aerialDestroyed;
            }

            if (!r.SpecOps)
            {
                Hud.ReadBarNow(bar);
                if (bar.Bar && bar.Score[0] >= 0)
                {
                    r.HasScore = true; r.Score[0] = bar.Score[0]; r.Score[1] = bar.Score[1];
                    r.ScoreUnit = mode is PointMatch ? "points" : "tickets left";
                    for (int i = 0; i < bar.Flags && i < BarFacts.MaxFlags; i++) r.Flags.Add(new KeyValuePair<string, int>(bar.Letter[i] ?? "?", bar.Owner[i]));
                }
            }
            else
            {
                foreach (var o in Objectives.Tracker.Items)
                    r.Objectives.Add(new AarObjective { Text = AarModel.StripProgress(o.Text), Progress = AarModel.Progress(o.Text), Done = o.Completed, Failed = o.Failed });
            }
            return r;
        }

        // The game's return to the menu, ~18.5 s after the result: held while the report owns this match.
        internal static bool AllowGameEnded() => !handling;

        // ---------- per frame ----------
        public static void Tick()
        {
            var v = VictoryUi.instance;
            if (v != seenVictory)
            {
                // New level (or back in the menu): forget the last match.
                seenVictory = v; handling = false; endedAt = -1f; startAt = -1f; freed = false;
                if (AarScreen.Instance.IsOpen) AarScreen.Instance.Close();
            }
            if (v == null) return;
            FreeCursor(AarScreen.Instance.IsOpen);
            var a = LocalPlayer.actor;
            if (startAt < 0f && a != null && !a.dead && !GameManager.gameOver) startAt = Time.unscaledTime;   // match time = from the first spawn
            if (!handling || Lock.Fired || AarScreen.Instance.IsOpen) return;
            var pad = Plugin.Pad;
            bool pressed = (pad != null && pad.Connected && (pad.Pressed(Btn.A) || pad.Pressed(Btn.B) || pad.Pressed(Btn.Start)))
                || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(0);
            if (AarModel.ShouldOpen(Time.unscaledTime - endedAt, pressed))
            {
                if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) IngameMenuUi.Hide();
                Kit.CloseAll();
                try { VictoryUi.instance.victoryContainer.SetActive(false); } catch { }
                AarScreen.Instance.Open();
                Plugin.Log.LogInfo("[AAR] report opened after " + (Time.unscaledTime - endedAt).ToString("0.0") + " s");
            }
        }

        // The game locks the cursor during the victory camera (FpsActorController.UpdateMouseControl), which also
        // keeps MenuNav out of menu mode, so neither pad nor mouse reached the report (v0.60.1 bug). The game's own
        // Ravenscript override frees it while the report is open.
        static bool freed;
        static void FreeCursor(bool free)
        {
            var c = LocalPlayer.controller;
            if (c == null || free == freed) return;
            c.unlockCursorRavenscriptOverride = free;
            freed = free;
        }

        // ---------- actions (one per match) ----------
        internal static void Act(AarAction act)
        {
            if (!Lock.TryFire()) return;
            Plugin.Log.LogInfo("[AAR] " + act);
            AarScreen.Instance.Close();
            FreeCursor(false);
            handling = false;
            switch (act)
            {
                case AarAction.Retry: GameManager.RestartLevel(); break;
                default: GameManager.ReturnToMenu(); break;
            }
        }
    }

    internal class AarScreen : KitScreen
    {
        public static readonly AarScreen Instance = new AarScreen();
        RectTransform leftCol, rightCol, resultsBox, tilesRow;
        Text outcome, line;
        Image picture;
        KitList actions;
        readonly List<AarAction> acts = new List<AarAction>();

        const float LeftW = 900f, Gap = 60f;   // two columns as boards AAR 1-4 (1280 board x 1.5)

        protected override void Build()
        {
            TitleText.text = "AFTER ACTION REPORT";
            leftCol = (RectTransform)Kit.Child("Results", Body).transform;
            leftCol.anchorMin = new Vector2(0, 0); leftCol.anchorMax = new Vector2(0, 1); leftCol.pivot = new Vector2(0, 1);
            leftCol.offsetMin = Vector2.zero; leftCol.offsetMax = new Vector2(LeftW, 0);
            var vl = leftCol.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 20; vl.childAlignment = TextAnchor.UpperLeft;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            outcome = Kit.Txt(Kit.Child("Outcome", leftCol), "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft);   // outcome word: Display, the screen's one headline
            line = Kit.Txt(Kit.Child("Line", leftCol), "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
            resultsBox = (RectTransform)Kit.Child("Box", leftCol).transform;
            var rv = resultsBox.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.spacing = Tokens.Metrics.CardGap; rv.childControlWidth = rv.childControlHeight = true; rv.childForceExpandWidth = true; rv.childForceExpandHeight = false;
            tilesRow = (RectTransform)Kit.Child("Tiles", leftCol).transform;
            var th = tilesRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = Tokens.Metrics.CardGap; th.childControlWidth = th.childControlHeight = true; th.childForceExpandWidth = true; th.childForceExpandHeight = false;

            rightCol = (RectTransform)Kit.Child("Next", Body).transform;
            rightCol.anchorMin = new Vector2(0, 0); rightCol.anchorMax = new Vector2(1, 1); rightCol.pivot = new Vector2(0, 1);
            rightCol.offsetMin = new Vector2(LeftW + Gap, 0); rightCol.offsetMax = Vector2.zero;
            picture = Kit.Picture(rightCol, new Vector2(0, -225), Vector2.zero, new Vector2(0, 1), new Vector2(1, 1));
            var list = Kit.Child("Actions", rightCol);
            Kit.Fill(list, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -225 - 16));
            actions = new KitList(list.transform, "Rows", Tokens.Metrics.CardGap, CreateAction, BindAction);
            Kit.Fill(actions.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        CanvasGroup group;
        float shownAt;

        public override void Tick()
        {
            if (group != null) group.alpha = AarModel.Alpha(Time.unscaledTime - shownAt);
        }

        public override bool OnBack() => true;   // B never closes the report (decision 4): leaving is an explicit action

        public override void OnShown()
        {
            var r = Aar.Record ?? new MatchRecord();
            if (group == null) group = Root.GetComponent<CanvasGroup>() ?? Root.AddComponent<CanvasGroup>();
            shownAt = Time.unscaledTime; group.alpha = 0f;
            Kit.Clear(TabRow);
            SubText.text = AarModel.Header(r);
            var o = AarModel.Outcome(r);
            outcome.text = AarModel.Word(o);
            outcome.color = AarModel.Good(o) ? Theme.Success : AarModel.Bad(o) ? Theme.Danger : Theme.TextPrimary;
            line.text = AarModel.Line(r);
            Kit.Clear(resultsBox);
            if (r.SpecOps) BuildObjectives(r); else if (r.HasScore) BuildScore(r);
            resultsBox.gameObject.SetActive(resultsBox.childCount > 0);
            Kit.Clear(tilesRow);
            foreach (var t in AarModel.Tiles(r)) Tile(t.Key, t.Value);
            tilesRow.gameObject.SetActive(tilesRow.childCount > 0);
            Sprite s = null;
            try { var e = GameManager.instance.lastMapEntry; if (e != null) s = e.image != null ? e.image : e.GetOrLoadImage(); } catch { }
            Kit.SetPicture(picture, s);
            acts.Clear(); acts.AddRange(AarModel.Actions(r, false, false));   // Change map / Edit settings arrive in v0.60.2
            actions.SetCount(acts.Count);
            actions.Focus(0);
        }

        void BuildScore(MatchRecord r)
        {
            var card = Kit.Child("Score", resultsBox);
            Kit.Img(card, Theme.Surface, true);
            card.AddComponent<LayoutElement>().preferredHeight = r.Flags.Count > 0 ? 150 : 110;
            for (int t = 0; t < 2; t++)
            {
                var anchor = new Vector2(t, 1);
                var col = Screens.TeamColorOf(t);
                var ta = t == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight;
                Kit.Label(card.transform, r.TeamName[t].ToUpperInvariant(), TS.SectionLabel, FontStyle.Bold, col, ta, anchor, anchor, new Vector2(t == 0 ? 24 : -324, -46), new Vector2(t == 0 ? 324 : -24, -18));
                Kit.Label(card.transform, r.Score[t].ToString(), TS.Display, FontStyle.Bold, col, ta, anchor, anchor, new Vector2(t == 0 ? 24 : -324, -100), new Vector2(t == 0 ? 324 : -24, -48));
            }
            Kit.Label(card.transform, r.ScoreUnit, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-150, -80), new Vector2(150, -50));
            if (r.Flags.Count == 0) return;
            var row = Kit.Child("Flags", card.transform);
            var rrt = (RectTransform)row.transform;
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = Vector2.zero; rrt.anchoredPosition = new Vector2(24, 16); rrt.sizeDelta = new Vector2(800, 30);
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childAlignment = TextAnchor.MiddleLeft; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var cap = Kit.Txt(Kit.Child("Caption", row.transform), "Flags at the end", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            cap.gameObject.AddComponent<LayoutElement>().preferredWidth = cap.preferredWidth + 6;
            foreach (var f in r.Flags)
            {
                var dot = Kit.Child("Flag " + f.Key, row.transform);
                Kit.Img(dot, f.Value == 0 || f.Value == 1 ? Screens.TeamColorOf(f.Value) : Theme.TeamNeutral, true);
                var le = dot.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = 28;   // same dot as the HUD bar's smaller variant
                Kit.Label(dot.transform, f.Key, TS.SmallStatus - 2, FontStyle.Bold, Theme.OnMarker, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
        }

        void BuildObjectives(MatchRecord r)
        {
            var card = Kit.Child("Objectives", resultsBox);
            Kit.Img(card, Theme.Surface, true);
            var vl = card.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(18, 18, 16, 16); vl.spacing = 8;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            Kit.Txt(Kit.Child("Caption", card.transform), "OBJECTIVES", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            if (r.Objectives.Count == 0) Kit.Txt(Kit.Child("None", card.transform), "No objectives reported", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            foreach (var o in r.Objectives)
            {
                var row = Kit.Child("Row", card.transform);
                Kit.Img(row, Theme.Interactive, true);
                row.AddComponent<LayoutElement>().preferredHeight = 52;
                var ic = Kit.Child("Icon", row.transform);
                Kit.Fill(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, -11), new Vector2(38, 11));
                var img = ic.AddComponent<Image>(); img.raycastTarget = false;
                Objectives.SetIcon(img, o.Done ? ObjState.Complete : o.Failed ? ObjState.Failed : ObjState.Pending);
                Kit.Label(row.transform, o.Text, TS.Body, FontStyle.Normal, o.Done ? Theme.TextSecondary : Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(54, 0), new Vector2(-140, 0));
                string right = o.Done ? "Done" : o.Failed ? "Failed" : o.Progress;
                Kit.Label(row.transform, right, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(-140, 0), new Vector2(-16, 0));
            }
        }

        void Tile(string value, string label)
        {
            var t = Kit.Child("Tile", tilesRow);
            Kit.Img(t, Theme.Surface, true);
            t.AddComponent<LayoutElement>().preferredHeight = 90;
            Kit.Label(t.transform, value, TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), Vector2.one, new Vector2(18, 0), new Vector2(-12, -8));
            Kit.Label(t.transform, label, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(18, 4), new Vector2(-12, -2));
        }

        GameObject CreateAction(RectTransform parent)
        {
            var go = Kit.Child("RF Action", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 84;
            var b = Kit.MakeCard(go, Theme.Interactive);
            var ic = Kit.Child("Icon", go.transform);
            Kit.Fill(ic, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, -21), new Vector2(62, 21));
            Kit.Img(ic, Theme.Thumbnail, true);
            Kit.Label(ic.transform, "", TS.ItemTitle, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).name = "Glyph";
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), Vector2.one, new Vector2(80, 0), new Vector2(-16, -6)).name = "Label";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(80, 4), new Vector2(-16, -2)).name = "Detail";
            b.onClick.AddListener(() => { int i = actions.IndexOf(go); if (i >= 0 && i < acts.Count) Aar.Act(acts[i]); });
            return go;
        }

        void BindAction(GameObject go, int i)
        {
            var r = Aar.Record ?? new MatchRecord();
            var a = acts[i];
            go.transform.Find("Icon/Glyph").GetComponent<Text>().text = AarModel.Icon(a);
            go.transform.Find("Label").GetComponent<Text>().text = AarModel.Label(a, r);
            go.transform.Find("Detail").GetComponent<Text>().text = AarModel.Detail(a, r);
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
        }
    }

    internal static class AarPatches
    {
        [HarmonyPostfix, HarmonyPatch(typeof(VictoryUi), "EndGame", new[] { typeof(int), typeof(bool) })]
        static void EndGame(int winner)
        {
            try { Aar.OnEndGame(winner); } catch (Exception e) { Plugin.Log.LogWarning("[AAR] " + e); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.OnGameEnded))]
        static bool GameEnded() => Aar.AllowGameEnded();

        // v0.60.1 (Nick): the game's big VICTORY / DEFEAT text and its fade to black (14 s in) covered the report.
        // The report shows the outcome itself, so both are skipped for matches it handles.
        [HarmonyPrefix, HarmonyPatch(typeof(VictoryUi), nameof(VictoryUi.FadeInVictoryGraphics))]
        static bool VictoryGraphics()
        {
            if (!Aar.Handling) return true;
            try { if (VictoryUi.instance != null) VictoryUi.instance.victoryContainer.SetActive(false); } catch { }
            return false;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(EffectUi), nameof(EffectUi.FadeOut))]
        static bool FadeToBlack(EffectUi.FadeType type)
        {
            var c = LocalPlayer.controller;
            return !(Aar.Handling && type == EffectUi.FadeType.FullScreen && c != null && c.playingVictoryAnimation);
        }
    }
}
