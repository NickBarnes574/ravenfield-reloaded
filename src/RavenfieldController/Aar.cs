// After Action Report (v0.60.0, L03; boards AAR 1-4, plan https://claude.ai/artifact/2rpP9jMej5y4imUQDrPCSr).
// The game ends every non-campaign match the same way: Win -> VictoryUi.EndGame -> victory camera ->
// GameManager.OnGameEnded (~18.5 s later) -> menu. We copy the results at EndGame (before anything is
// destroyed), hold OnGameEnded, and open the report ~6 s after the result. Retry is the game's own
// RestartLevel (same map entry, GameModeParameters, armies and mutators); Change map (v0.62.4) is the same path on another map. Campaign, spectating, neverending
// battles and script-consumed endings keep their own flow. Map list matches (v0.62.3, boards AAR 5-7) get the
// report too, with Next map + countdown, the list strip, and a summary at the end of the list.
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
            enabled = c.Bind("Interface", "AfterActionReport", true, "After a match ends, show the After Action Report (results, Play again / Retry, End game) instead of going straight back to the menu. Map lists get Next map with a countdown and a summary at the end. Campaign keeps its own flow.");
        }
        public static bool Enabled => enabled == null || enabled.Value;

        internal static MatchRecord Record;
        static bool handling;
        static float endedAt = -1f, startAt = -1f;
        static VictoryUi seenVictory;
        internal static readonly TransitionLock Lock = new TransitionLock();
        static readonly BarFacts bar = new BarFacts();

        public static bool Handling => handling;

        // This match belongs to a running map list and the report runs it (MapLists' own bar and hold stay off).
        static bool ownsList;
        public static bool OwnsList => ownsList;
        internal static ListContext List;                 // null for single matches
        internal static readonly ListCountdown Countdown = new ListCountdown();

        // ---------- match end ----------
        internal static void OnEndGame(int winner)
        {
            bool spectating = GameManager.IsSpectating();
            bool counts = AarModel.Handles(true, GameManager.gameOver, GameManager.IsPlayingCampaign(), spectating);
            handling = Enabled && counts;
            Plugin.Log.LogInfo("[AAR] match ended, winner " + winner + (handling ? ": report" : ": game's own flow"));
            if (!counts) return;
            Lock.Reset();
            endedAt = Time.unscaledTime;
            // The service record counts the match also when the report is switched off.
            try { Record = Capture(winner); ServiceRecord.Add(Record); }
            catch (Exception e) { Plugin.Log.LogWarning("[AAR] capture: " + e); handling = false; }
            if (!handling) return;
            ownsList = handling && MapLists.Running;
            if (handling && !ownsList && !CoopBridge.Active) LastResult.Save(Record);   // what Quick Play repeats is a solo match
            List = null;
            if (ownsList)
            {
                try { MapLists.RecordResult(AarModel.Outcome(Record), Record.Seconds); List = MapLists.Context(AarModel.Outcome(Record)); }
                catch (Exception e) { Plugin.Log.LogWarning("[AAR] map list: " + e); List = new ListContext { Last = true }; }
            }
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
                r.LongRange = tr.longRangeKills; r.Close = tr.closeCombatKills; r.FriendlyFire = tr.friendlyFireKills;
                r.Ground = tr.groundDestroyed; r.Air = tr.aerialDestroyed; r.Naval = tr.navalDestroyed;
            }
            // The squad at the end (AAR 8): members who died and left it are gone, so the game can't list them.
            try
            {
                var c = LocalPlayer.controller; var me = LocalPlayer.actor;
                var sq = c != null ? c.playerSquad : null;
                if (sq != null)
                    foreach (var ac in sq.members)
                    {
                        var a = ac != null ? ac.actor : null;
                        if (a == null || a == me) continue;
                        var e = a.scoreboardEntry;
                        r.Squad.Add(new AarSquadMember { Name = a.name, Kills = e != null ? e.kills : -1, Deaths = e != null ? e.deaths : -1 });
                    }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[AAR] squad: " + e.Message); }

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
            // GOTCHA: after a scene change VictoryUi.instance still points at the destroyed object and Unity's ==
            // calls it null, so `v != seenVictory` stayed false in the menu and the report never closed when something
            // else returned to the menu (co-op guest whose host pressed Play again, COOP-00 G3). Compare references.
            var v = VictoryUi.instance;
            if (v == null) v = null;
            if (!ReferenceEquals(v, seenVictory))
            {
                // New level (or back in the menu): forget the last match.
                seenVictory = v; handling = false; ownsList = false; List = null; endedAt = -1f; startAt = -1f; freed = false;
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
                if (List != null) { Countdown.Start(List.Seconds, List.Auto); AarListModel.Words(List, Countdown); }   // starts when the report opens (AAR 5); length and target from the list's rules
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
            // Actions that stay on the report: no transition, so no lock.
            switch (act)
            {
                case AarAction.PauseCountdown: TogglePause(); return;
                case AarAction.ListSummary:
                    if (List != null && List.EndToMenu) { if (Lock.TryFire()) { Plugin.Log.LogInfo("[AAR] list finished, back to Instant Action (list rule)"); Leave(MapLists.EndSession); } return; }
                    ShowSummary(); return;
                case AarAction.ChangeMap:
                    if (Lock.Fired) return;
                    // The game's own map grid, on top of the report; B returns to the report (decision 3).
                    string cur = null;
                    try { var e = GameManager.instance.lastMapEntry; if (e != null) cur = e.sceneName; } catch { }
                    MapBrowser.Show("CHANGE MAP", "Same mode, settings, armies and mutators", false, maps => { if (maps.Count > 0) ChangeMap(maps[0]); }, cur);
                    return;
                case AarAction.EndList:
                    if (Lock.Fired) return;
                    Countdown.Pause();
                    ActionMenu.Show("End map list?", "Ends this map list. Results so far go to the summary.", new List<KeyValuePair<string, Action>>
                    {
                        new KeyValuePair<string, Action>("Cancel", null),
                        new KeyValuePair<string, Action>("End map list", ShowSummary),
                    });
                    return;
            }
            if (!Lock.TryFire()) return;
            Plugin.Log.LogInfo("[AAR] " + act);
            Leave(() =>
            {
                switch (act)
                {
                    case AarAction.Retry: GameManager.RestartLevel(); break;   // a list stays on this map (runIndex kept)
                    case AarAction.NextMap: MapLists.NextMap(); break;
                    case AarAction.ReplayList: MapLists.Replay(); break;
                    case AarAction.EditList: MapLists.EditList(); break;
                    case AarAction.EndSession: MapLists.EndSession(); break;
                    case AarAction.EditSettings: EditSettings(); break;
                    default: GameManager.ReturnToMenu(); break;
                }
            });
        }

        // Every way out of the report: fade to dark over it, then close it and go.
        static void Leave(Action go) => Blackout.Through("leave report", () =>
        {
            AarScreen.Instance.Close();
            FreeCursor(false);
            handling = false;
            go();
        });

        // Change map (L06): the match's own GameModeParameters on another map, through the game's restart path
        // (the same way Retry and map lists start the next level), so armies and mutators carry over.
        static readonly System.Reflection.FieldInfo restartArmed = AccessTools.Field(typeof(GameManager), "restartArmed");
        static void ChangeMap(MapEntryData map)
        {
            if (map == null || !Lock.TryFire()) return;
            Plugin.Log.LogInfo("[AAR] ChangeMap -> " + Lookup.MapName(map));
            Leave(() => GoToMap(map));
        }

        static void GoToMap(MapEntryData map)
        {
            if (MatchScreen.Enabled) { MatchScreen.CurrentMap = map.sceneName; MatchScreen.PushRecent(map.sceneName); if (MatchScreen.Current != null) MatchScreen.SaveLast(); }
            var gm = GameManager.instance;
            var p = GameManager.GameParameters();
            gm.lastMapEntry = map;
            GameManager.SetGameModeParameters(p);
            if (restartArmed != null) { restartArmed.SetValue(gm, true); GameManager.ReturnToMenu(); }
            else GameManager.StartLevel(map, p);
        }

        // Edit match settings (L06): back to Instant Action on the MATCH tab with this match's map. The MATCH tab
        // still holds the settings this match started with (they are saved when a match starts).
        static void EditSettings()
        {
            if (MatchScreen.Enabled)
            {
                try { var e = GameManager.instance.lastMapEntry; if (e != null) MatchScreen.PendingMap = e.sceneName; } catch { }
                MatchScreen.ReopenTab = CoopBridge.Active || !OwnMaps.Is(MatchScreen.PendingMap) ? MatchScreen.Instance : (KitScreen)MissionsScreen.Instance;
            }
            GameManager.ReturnToMenu();
        }

        internal static void TogglePause()
        {
            if (List == null || Lock.Fired) return;
            Countdown.Toggle();
            List.Paused = Countdown.Paused;
            AarScreen.Instance.RefreshList();
        }

        internal static void PauseCountdown()
        {
            if (List == null || !Countdown.Running) return;
            Countdown.Pause();
            List.Paused = true;
            AarScreen.Instance.RefreshList();
        }

        // End of the list (or End map list): the run is over, the results stay for the summary (AAR 7).
        static void ShowSummary()
        {
            if (Lock.Fired) return;
            Countdown.Pause();
            MapLists.Finish();
            AarScreen.Instance.ShowSummary();
        }

        // Per frame while the report is open: the countdown to the next map.
        internal static void TickCountdown(float dt)
        {
            if (List == null || Lock.Fired) return;
            if (Countdown.Tick(dt)) Act(List.RetryFirst ? AarAction.Retry : AarAction.NextMap);
        }
    }

    internal class AarScreen : KitScreen
    {
        public static readonly AarScreen Instance = new AarScreen();
        RectTransform leftCol, rightCol, resultsBox, tilesRow, stripRow, summaryCol, summaryTiles;
        Text outcome, line, listCaption, listName;
        Image picture;
        KitList actions, summaryRows;
        readonly List<AarAction> acts = new List<AarAction>();
        bool summary;

        // Detailed tabs (AAR 8): RESULTS (the report), PERSONAL, SQUAD.
        List<AarTab> tabs = new List<AarTab>();
        AarTab tab;
        RectTransform personalPanel, statGrid, squadPreview, squadPanel, squadList;
        const float StatsW = 1170f;   // 3 stat columns as board AAR 8 (780 x 1.5)

        // Up next card (AAR 5/6): replaces the picture while another map follows.
        GameObject upNext;
        Image upPicture, upBar, upTrack;
        Text upCaption, upMap, upLine, upCount;

        const float LeftW = 900f, Gap = 60f;   // two columns as boards AAR 1-7 (1280 board x 1.5)
        const float TopH = 225f;               // picture / up next card height (150 x 1.5)

        protected override void Build()
        {
            TitleText.text = "AFTER ACTION REPORT";
            leftCol = (RectTransform)Kit.Child("Results", Body).transform;
            leftCol.anchorMin = new Vector2(0, 0); leftCol.anchorMax = new Vector2(0, 1); leftCol.pivot = new Vector2(0, 1);
            leftCol.offsetMin = Vector2.zero; leftCol.offsetMax = new Vector2(LeftW, 0);
            var vl = leftCol.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = Tokens.Metrics.ColumnGap; vl.childAlignment = TextAnchor.UpperLeft;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            outcome = Kit.Txt(Kit.Child("Outcome", leftCol), "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft);   // outcome word: Display, the screen's one headline
            line = Kit.Txt(Kit.Child("Line", leftCol), "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
            stripRow = (RectTransform)Kit.Child("Strip", leftCol).transform;
            var sh = stripRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            sh.spacing = 9; sh.childControlWidth = sh.childControlHeight = true; sh.childForceExpandWidth = true; sh.childForceExpandHeight = false;
            stripRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
            resultsBox = (RectTransform)Kit.Child("Box", leftCol).transform;
            var rv = resultsBox.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.spacing = Tokens.Metrics.ColumnGap; rv.childControlWidth = rv.childControlHeight = true; rv.childForceExpandWidth = true; rv.childForceExpandHeight = false;
            tilesRow = TileRow(leftCol);

            rightCol = (RectTransform)Kit.Child("Next", Body).transform;
            rightCol.anchorMin = new Vector2(0, 0); rightCol.anchorMax = new Vector2(1, 1); rightCol.pivot = new Vector2(0, 1);
            rightCol.offsetMin = new Vector2(LeftW + Gap, 0); rightCol.offsetMax = Vector2.zero;
            var framed = Kit.Child("Picture Frame", rightCol);
            Kit.Fill(framed, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -TopH), Vector2.zero);
            KitHousing.Round(framed);
            picture = Kit.Picture(framed.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
            BuildUpNext();
            var list = Kit.Child("Actions", rightCol);
            Kit.Fill(list, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -TopH - Tokens.Metrics.ColumnGap));
            KitHousing.Round(list);
            actions = new KitList(list.transform, "Rows", Tokens.Metrics.CardGap, CreateAction, BindAction);
            Kit.Fill(actions.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, KitHousing.Pad), new Vector2(-KitHousing.Pad, -KitHousing.Pad));

            // Map list name, top right (AAR 5/6).
            listCaption = Kit.Label(Header, "MAP LIST", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-900, -40), new Vector2(0, -14));
            listName = Kit.Label(Header, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-900, -78), new Vector2(0, -44));

            // Summary (AAR 7): tiles, then one row per list entry.
            summaryCol = (RectTransform)Kit.Child("Summary", Body).transform;
            summaryCol.anchorMin = new Vector2(0, 0); summaryCol.anchorMax = new Vector2(0, 1); summaryCol.pivot = new Vector2(0, 1);
            summaryCol.offsetMin = Vector2.zero; summaryCol.offsetMax = new Vector2(LeftW, 0);
            summaryTiles = TileRow(summaryCol);
            Kit.Fill(summaryTiles.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -90), Vector2.zero);
            var rows = Kit.Child("Rows", summaryCol);
            Kit.Fill(rows, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -90 - Tokens.Metrics.ColumnGap));
            KitHousing.Round(rows);
            summaryRows = new KitList(rows.transform, "Entries", 10, CreateRow, BindRow);
            Kit.Fill(summaryRows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, KitHousing.Pad), new Vector2(-KitHousing.Pad, -KitHousing.Pad));
            summaryCol.gameObject.SetActive(false);
            BuildDetailPanels();
        }

        void BuildDetailPanels()
        {
            personalPanel = (RectTransform)Kit.Child("Personal", Body).transform;
            Kit.Fill(personalPanel.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            statGrid = (RectTransform)Kit.Child("Stats", personalPanel).transform;
            statGrid.anchorMin = new Vector2(0, 1); statGrid.anchorMax = new Vector2(0, 1); statGrid.pivot = new Vector2(0, 1);
            statGrid.anchoredPosition = Vector2.zero; statGrid.sizeDelta = new Vector2(StatsW, 600);
            var g = statGrid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2((StatsW - 2 * Tokens.Metrics.ColumnGap) / 3f, 120); g.spacing = new Vector2(Tokens.Metrics.ColumnGap, Tokens.Metrics.ColumnGap);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 3;
            squadPreview = SquadColumn(personalPanel, StatsW + Gap, "SQUAD");
            squadPanel = (RectTransform)Kit.Child("Squad", Body).transform;
            Kit.Fill(squadPanel.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            squadList = SquadColumn(squadPanel, 0, "SQUAD AT THE END OF THE MATCH");
            var sl = (RectTransform)squadList.parent; sl.anchorMax = new Vector2(0, 1); sl.offsetMax = new Vector2(StatsW, 0);   // same width as the stat grid
            personalPanel.gameObject.SetActive(false); squadPanel.gameObject.SetActive(false);
        }

        // A caption and a column of member rows; returns the rows' parent.
        static RectTransform SquadColumn(Transform parent, float left, string caption)
        {
            var col = Kit.Child("Squad Column", parent);
            var rt = (RectTransform)col.transform;
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0, 1);
            rt.offsetMin = new Vector2(left, 0); rt.offsetMax = Vector2.zero;
            var vl = col.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 10; vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            Kit.Txt(Kit.Child("Caption", col.transform), caption, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
            var rows = (RectTransform)Kit.Child("Rows", col.transform).transform;
            var rv = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.spacing = 9; rv.childControlWidth = rv.childControlHeight = true; rv.childForceExpandWidth = true; rv.childForceExpandHeight = false;
            return rows;
        }

        void FillDetails(MatchRecord r)
        {
            Kit.Clear(statGrid);
            foreach (var st in AarModel.Personal(r))
            {
                var t = Kit.Child("Stat", statGrid);
                Kit.Img(t, Theme.Surface, true); KitHousing.Round(t);
                Kit.Label(t.transform, st.Value, TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -62), new Vector2(-12, -14));
                Kit.Label(t.transform, st.Label, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -90), new Vector2(-12, -64));
                if (!string.IsNullOrEmpty(st.Sub))
                    Kit.Label(t.transform, st.Sub, TS.SmallStatus - 2, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -114), new Vector2(-12, -92));
            }
            SquadRows(squadPreview, r, 48);
            squadPreview.parent.gameObject.SetActive(r.Squad.Count > 0);
            SquadRows(squadList, r, 64);
        }

        static void SquadRows(RectTransform rows, MatchRecord r, float h)
        {
            Kit.Clear(rows);
            foreach (var m in r.Squad)
            {
                var row = Kit.Child("Member", rows);
                Kit.Img(row, Theme.Interactive, true);
                row.AddComponent<LayoutElement>().preferredHeight = h;
                Kit.Label(row.transform, m.Name, TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(18, 0), new Vector2(-200, 0));
                Kit.Label(row.transform, AarModel.SquadLine(m), TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(-200, 0), new Vector2(-18, 0));
            }
        }

        void BuildTabs()
        {
            Kit.Clear(TabRow);
            if (summary || tabs.Count == 0) return;
            Kit.Glyph(TabRow, "LB");
            foreach (var t in tabs)
            {
                var target = t;
                Kit.Tab(TabRow, AarModel.TabName(t), t == tab, t == tab ? (Action)null : () => SetTab(target));
            }
            Kit.Glyph(TabRow, "RB");
        }

        void SetTab(AarTab t)
        {
            if (t == tab) return;
            if (t != AarTab.Results) Aar.PauseCountdown();   // switching tabs is moving off Next map (AAR 5)
            tab = t;
            BuildTabs();
            ApplyTab();
            UpdatePrompts();
        }

        public override bool OnTab(int dir)
        {
            if (summary || tabs.Count == 0) return false;
            int i = tabs.IndexOf(tab);
            SetTab(tabs[(i + dir + tabs.Count) % tabs.Count]);
            return true;
        }

        void ApplyTab()
        {
            bool results = tab == AarTab.Results;
            leftCol.gameObject.SetActive(results && !summary);
            rightCol.gameObject.SetActive(results || summary);
            personalPanel.gameObject.SetActive(tab == AarTab.Personal && !summary);
            squadPanel.gameObject.SetActive(tab == AarTab.Squad && !summary);
            if (results) actions.Focus(0);
        }

        static RectTransform TileRow(Transform parent)
        {
            var r = (RectTransform)Kit.Child("Tiles", parent).transform;
            var th = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = Tokens.Metrics.ColumnGap; th.childControlWidth = th.childControlHeight = true; th.childForceExpandWidth = true; th.childForceExpandHeight = false;
            return r;
        }

        void BuildUpNext()
        {
            upNext = Kit.Child("Up Next", rightCol);
            Kit.Fill(upNext, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -TopH), Vector2.zero);
            Kit.Img(upNext, Theme.Surface, true); KitHousing.Round(upNext);
            upPicture = Kit.Picture(upNext.transform, new Vector2(18, 18), new Vector2(18 + 300, -18), new Vector2(0, 0), new Vector2(0, 1));
            const float x = 18 + 300 + 24;
            upCaption = Kit.Label(upNext.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(x, -50), new Vector2(-18, -18));
            upMap = Kit.Label(upNext.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(x, -100), new Vector2(-18, -52));
            upLine = Kit.Label(upNext.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(x, -136), new Vector2(-18, -104));
            upCount = Kit.Label(upNext.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(x, 34), new Vector2(-18, 70));
            var track = Kit.Child("Track", upNext.transform);
            Kit.Fill(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(x, 20), new Vector2(-18, 27));
            upTrack = Kit.Img(track, Theme.Interactive, true);
            var bar = Kit.Child("Bar", track.transform);
            Kit.Fill(bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            upBar = Kit.Img(bar, Theme.TextPrimary, false);   // white fill as board AAR 5 (Accent is kept for focus)
            upNext.SetActive(false);
        }

        CanvasGroup group;
        float shownAt, navAt = -1f;
        GameObject lastFocus;

        public override void Tick()
        {
            if (group != null) group.alpha = AarModel.Alpha(Time.unscaledTime - shownAt);
            var c = Aar.List;
            if (summary || c == null || !c.Auto) return;
            // Moving focus off Next map on purpose (D-pad / stick, arrows, click, wheel; not mouse drift) pauses it.
            var pad = Plugin.Pad;
            bool nav = (pad != null && pad.Connected && (pad.Held(Btn.DUp) || pad.Held(Btn.DDown) || pad.Held(Btn.DLeft) || pad.Held(Btn.DRight) || pad.LeftStick.magnitude > 0.5f))
                || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.Tab)
                || Input.GetMouseButtonDown(0) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f;
            if (nav) navAt = Time.unscaledTime;
            var f = MenuNav.CurrentFocus;
            var next = actions.Row(0);   // the rule's first action (Next map, or Retry this map)
            if (f != lastFocus)
            {
                lastFocus = f;
                if (f != null && next != null && f != next && Time.unscaledTime - navAt < 0.3f) Aar.PauseCountdown();
            }
            Aar.TickCountdown(Time.unscaledDeltaTime);
            UpdateCountdown();
        }

        public override bool OnBack() => true;   // B never closes the report (decision 4): leaving is an explicit action

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (!summary && Aar.List != null && Aar.List.Auto && pad.Pressed(Btn.X)) Aar.TogglePause();
            return false;
        }

        public override void OnShown()
        {
            if (group == null) group = Root.GetComponent<CanvasGroup>() ?? Root.AddComponent<CanvasGroup>();
            shownAt = Time.unscaledTime; group.alpha = 0f;
            summary = false;
            ShowReport();
        }

        void ShowReport()
        {
            var r = Aar.Record ?? new MatchRecord();
            var c = Aar.List;
            TitleText.text = "AFTER ACTION REPORT";
            SubText.text = AarModel.Header(r);
            leftCol.gameObject.SetActive(true); summaryCol.gameObject.SetActive(false);
            listCaption.gameObject.SetActive(c != null); listName.gameObject.SetActive(c != null);
            if (c != null) listName.text = MapLists.ListName + "  ·  " + AarListModel.Position(c.Index, c.Count);
            var o = AarModel.Outcome(r);
            outcome.text = AarModel.Word(o);
            outcome.color = AarModel.Good(o) ? Theme.Success : AarModel.Bad(o) ? Theme.Danger : Theme.TextPrimary;
            line.text = AarModel.Line(r);
            BuildStrip(c);
            Kit.Clear(resultsBox);
            if (r.SpecOps) BuildObjectives(r); else if (r.HasScore) BuildScore(r);
            resultsBox.gameObject.SetActive(resultsBox.childCount > 0);
            Tiles(tilesRow, AarModel.Tiles(r));
            Sprite s = null;
            try { var e = GameManager.instance.lastMapEntry; if (e != null) s = e.image != null ? e.image : e.GetOrLoadImage(); } catch { }
            Kit.SetPicture(picture, s);
            bool next = c != null && (!c.Last || c.RetryFirst);
            picture.gameObject.SetActive(!next);
            upNext.SetActive(next);
            if (next) BindUpNext(c);
            acts.Clear();
            acts.AddRange(c != null ? AarListModel.Actions(c) : AarModel.Actions(r, true, true));
            actions.SetCount(acts.Count);
            tabs = AarModel.Tabs(r); tab = AarTab.Results;
            FillDetails(r);
            BuildTabs(); ApplyTab();
            lastFocus = null; navAt = -1f;
            UpdatePrompts();
        }

        // Summary of the whole list (AAR 7). Kept in memory only.
        internal void ShowSummary()
        {
            var ses = MapLists.Session ?? new ListSession();
            summary = true;
            TitleText.text = AarListModel.Heading(ses);
            SubText.text = ses.Name;
            listCaption.gameObject.SetActive(false); listName.gameObject.SetActive(false);
            tab = AarTab.Results; BuildTabs(); ApplyTab();
            leftCol.gameObject.SetActive(false); summaryCol.gameObject.SetActive(true);
            Tiles(summaryTiles, AarListModel.Tiles(ses));
            summaryRows.SetCount(ses.Rows.Count);
            picture.gameObject.SetActive(false); upNext.SetActive(false);
            acts.Clear(); acts.AddRange(AarListModel.SummaryActions());
            actions.SetCount(acts.Count);
            actions.Focus(0);
            UpdatePrompts();
        }

        internal void RefreshList()
        {
            if (!IsOpen || summary) return;
            actions.Refresh();
            UpdateCountdown();
            UpdatePrompts();
        }

        void BuildStrip(ListContext c)
        {
            Kit.Clear(stripRow);
            stripRow.gameObject.SetActive(c != null && MapLists.Session != null);
            if (c == null || MapLists.Session == null) return;
            var res = AarListModel.Strip(MapLists.Session, MapLists.Order());
            for (int i = 0; i < res.Count; i++)
            {
                var seg = Kit.Child("Entry " + (i + 1), stripRow);
                seg.AddComponent<LayoutElement>().preferredHeight = 34;
                var bar = Kit.Child("Bar", seg.transform);
                Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -6), Vector2.zero);
                Kit.Img(bar, ResultColor(res[i], Theme.Thumbnail), true);
                bool cur = i == c.Index;
                Kit.Label(seg.transform, (i + 1).ToString(), TS.SmallStatus, cur ? FontStyle.Bold : FontStyle.Normal, cur ? Theme.TextPrimary : Theme.TextSecondary,
                    TextAnchor.UpperCenter, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -10));
            }
        }

        static Color ResultColor(EntryResult r, Color none)
            => r == EntryResult.Win ? Theme.Success : r == EntryResult.Loss ? Theme.Danger : r == EntryResult.Draw ? Theme.TextSecondary : none;

        void BindUpNext(ListContext c)
        {
            upCaption.text = AarListModel.CardCaption(c).ToUpperInvariant();
            upMap.text = c.RetryFirst ? c.CurMap : c.NextMap;
            upLine.text = c.RetryFirst ? c.CurLine + "  ·  list rule: retry after a defeat" : c.NextLine;
            Sprite s = null;
            try { var id = c.RetryFirst ? MapLists.CurrentMapId() : MapLists.NextMapId(); var m = id != null ? Lookup.Map(id) : null; if (m != null) s = m.image != null ? m.image : m.GetOrLoadImage(); } catch { }
            Kit.SetPicture(upPicture, s);
            UpdateCountdown();
        }

        void UpdateCountdown()
        {
            if (upNext == null || !upNext.activeSelf) return;
            var cd = Aar.Countdown;
            upCount.text = cd.ShowPauseMark ? "II   " + cd.Text : cd.Text;
            upCount.color = cd.ShowPauseMark ? Theme.TextSecondary : Theme.TextPrimary;
            upTrack.gameObject.SetActive(cd.ShowBar);
            upBar.rectTransform.anchorMax = new Vector2(cd.Fraction, 1);
            upBar.color = cd.Paused ? Theme.TextDisabled : Theme.TextPrimary;
        }

        void BuildScore(MatchRecord r)
        {
            var card = Kit.Child("Score", resultsBox);
            Kit.Img(card, Theme.Surface, true); KitHousing.Round(card);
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
            Kit.Img(card, Theme.Surface, true); KitHousing.Round(card);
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

        static void Tiles(RectTransform row, List<KeyValuePair<string, string>> tiles)
        {
            Kit.Clear(row);
            foreach (var t in tiles) Tile(row, t.Key, t.Value);
            row.gameObject.SetActive(row.childCount > 0);
        }

        static void Tile(RectTransform row, string value, string label)
        {
            var t = Kit.Child("Tile", row);
            Kit.Img(t, Theme.Surface, true); KitHousing.Round(t);
            t.AddComponent<LayoutElement>().preferredHeight = 90;
            Kit.Label(t.transform, value, TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), Vector2.one, new Vector2(18, 0), new Vector2(-12, -8));
            Kit.Label(t.transform, label, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(18, 4), new Vector2(-12, -2));
        }

        // Summary rows: not interactive (number, map, mode, attempts, final result).
        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Entry", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 70;
            Kit.Img(go, Theme.Interactive, true);
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0, 1), new Vector2(18, 0), new Vector2(54, 0)).name = "Number";
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), Vector2.one, new Vector2(60, 0), new Vector2(-300, -6)).name = "Map";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(60, 4), new Vector2(-300, -2)).name = "Mode";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-300, 0), new Vector2(-150, 0)).name = "Attempts";
            Kit.Label(go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-150, 0), new Vector2(-18, 0)).name = "Result";
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var ses = MapLists.Session;
            var order = MapLists.Order();
            int id = i < order.Count ? order[i] : i;   // running order (shuffled lists show the order played)
            if (ses == null || id < 0 || id >= ses.Rows.Count) return;
            var row = ses.Rows[id];
            go.transform.Find("Number").GetComponent<Text>().text = (i + 1).ToString();
            go.transform.Find("Map").GetComponent<Text>().text = row.Map;
            go.transform.Find("Mode").GetComponent<Text>().text = row.Mode;
            go.transform.Find("Attempts").GetComponent<Text>().text = AarListModel.Attempts(row.Attempts);
            var res = go.transform.Find("Result").GetComponent<Text>();
            res.text = AarListModel.Word(row.Result);
            res.color = ResultColor(row.Result, Theme.TextSecondary);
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
            var art = Kit.Child("Art", ic.transform).AddComponent<Image>(); art.raycastTarget = false; art.preserveAspect = true; art.color = Theme.TextPrimary;
            Kit.Fill(art.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-12, -12), new Vector2(12, 12));
            Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.45f), Vector2.one, new Vector2(80, 0), new Vector2(-16, -6)).name = "Label";
            Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.45f), new Vector2(80, 4), new Vector2(-16, -2)).name = "Detail";
            b.onClick.AddListener(() => { int i = actions.IndexOf(go); if (i >= 0 && i < acts.Count) Aar.Act(acts[i]); });
            return go;
        }

        void BindAction(GameObject go, int i)
        {
            var r = Aar.Record ?? new MatchRecord();
            var a = acts[i];
            var c = Aar.List;
            var label = go.transform.Find("Label").GetComponent<Text>();
            var detail = go.transform.Find("Detail").GetComponent<Text>();
            string icon = c != null || summary ? AarListModel.Icon(a, c) : AarModel.Icon(a);
            var art = go.transform.Find("Icon/Art").GetComponent<Image>(); art.sprite = icon.Length > 2 || icon == "x" ? Icons.Get(icon) : null; art.enabled = art.sprite != null;
            go.transform.Find("Icon/Glyph").GetComponent<Text>().text = art.enabled || icon.Length > 2 ? "" : icon;
            label.text = c != null || summary ? AarListModel.Label(a, r, c) : AarModel.Label(a, r);
            detail.text = c != null || summary ? AarListModel.Detail(a, r, c) : AarModel.Detail(a, r);
            // A label without a detail line sits in the middle of the card (Pause countdown).
            var lrt = label.rectTransform;
            bool solo = detail.text.Length == 0;
            lrt.anchorMin = new Vector2(0, solo ? 0 : 0.45f); lrt.offsetMin = new Vector2(80, 0); lrt.offsetMax = new Vector2(-16, solo ? 0 : -6);
            label.alignment = solo ? TextAnchor.MiddleLeft : TextAnchor.LowerLeft;
        }

        // UX-01: Menu = the report's first action (Play again / Next map / ...), once its actions have the highlight.
        public override bool OnPrimary()
        {
            if (actions == null || actions.IndexOf(MenuNav.CurrentFocus) < 0) return false;
            var b = actions.Row(0) != null ? actions.Row(0).GetComponent<Button>() : null;
            if (b != null && b.IsInteractable()) { b.onClick.Invoke(); return true; }
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (actions != null && actions.IndexOf(focus) >= 0 && actions.Row(0) != null)
            {
                var l = actions.Row(0).transform.Find("Label");
                var lt = l != null ? l.GetComponent<Text>() : null;
                if (lt != null && lt.text.Length > 0) p.Add(new KeyValuePair<string, string>("Start", lt.text));
            }
            if (tab == AarTab.Results || summary) p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (!summary && tabs.Count > 0) p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            var c = Aar.List;
            if (!summary && c != null && c.Auto) p.Add(new KeyValuePair<string, string>("X", c.Paused ? "Resume" : "Pause"));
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

        // 0.79.0.1 (Nick): crashing into water as the match ended left the victory camera at the water line. The game's
        // UnderwaterCamera.OnGUI then drew its blue full-screen IMGUI quad over the report (IMGUI draws above uGUI),
        // popping in and out as the camera bobbed through the surface. Skip it while the report is open.
        [HarmonyPrefix, HarmonyPatch(typeof(UnderwaterCamera), "OnGUI")]
        static bool UnderwaterTint() => !(Aar.Handling && AarScreen.Instance.IsOpen);
    }
}
