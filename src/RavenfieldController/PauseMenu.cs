// Pause menu (v0.42): the match info block in the side panel, and confirmations before the actions
// that end the match (Restart, Quit to menu, Quit game). The panel itself is built in Screens.Pause.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        static Text infoLabels, infoValues;
        static float infoAt;
        const float InfoH = 230f;

        static void BuildPauseInfo(Transform side, Font font)
        {
            var box = Make("RF Match Info", side, false);
            Place(box, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(Tokens.Metrics.PageInset, 84), new Vector2(PanelW - 2 * Tokens.Metrics.PageInset, InfoH));
            var head = Make("Heading", box.transform, false);
            Place(head, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(0, 26));
            AddText(head, font, "THIS MATCH", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft);
            var line = Make("Line", box.transform, false);
            Place(line, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -28), new Vector2(0, 1));
            AddImage(line, Theme.Divider, false);
            // One row per fact (label + value side by side), so a value that wraps pushes the rows below it
            // down instead of drifting out of line with its label (v0.55.6: Battle's long Score line).
            var list = Make("Rows", box.transform, false);
            Place(list, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -40), new Vector2(0, -40));
            var vl = list.AddComponent<VerticalLayoutGroup>(); vl.spacing = Tokens.Space.XS; vl.childAlignment = TextAnchor.UpperLeft;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            infoRows = list.transform; infoFont = font;
            infoLabels = infoValues = null; rowLabels.Clear(); rowValues.Clear();
        }

        static Transform infoRows;
        static Font infoFont;
        static readonly List<Text> rowLabels = new List<Text>(), rowValues = new List<Text>();

        static void InfoRow(int i, string label, string value)
        {
            while (rowLabels.Count <= i)
            {
                var row = Make("Row", infoRows, false);
                var hl = row.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childAlignment = TextAnchor.UpperLeft;
                hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
                var l = Make("Label", row.transform, false);
                var lt = AddText(l, infoFont, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
                var lle = l.AddComponent<LayoutElement>(); lle.minWidth = lle.preferredWidth = 110;   // widest label ("Score") + gap
                var v = Make("Value", row.transform, false);
                var vt = AddText(v, infoFont, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperLeft);
                vt.horizontalOverflow = HorizontalWrapMode.Wrap;
                v.AddComponent<LayoutElement>().flexibleWidth = 1;
                rowLabels.Add(lt); rowValues.Add(vt);
            }
            var go = rowLabels[i].transform.parent.gameObject;
            if (label == null) { if (go.activeSelf) go.SetActive(false); return; }
            if (!go.activeSelf) go.SetActive(true);
            rowLabels[i].text = label; rowValues[i].text = value;
        }

        // Twice a second while the pause menu is open (the score and clock move).
        static void UpdatePauseInfo()
        {
            if (infoRows == null || Time.unscaledTime < infoAt) return;
            infoAt = Time.unscaledTime + 0.5f;
            var rows = PauseModel.Rows(ReadFacts());
            int n = 0;
            foreach (var r in rows) InfoRow(n++, r.Key, r.Value);
            for (int i = n; i < rowLabels.Count; i++) InfoRow(i, null, null);
        }

        static readonly FieldInfo battleArmies = AccessTools.Field(typeof(BattleMode), "remainingBattalions");
        static readonly FieldInfo battleTickets = AccessTools.Field(typeof(BattleMode), "tickets");

        static PauseFacts ReadFacts()
        {
            var f = new PauseFacts();
            try
            {
                var gm = GameManager.instance;
                var p = GameManager.GameParameters();
                if (gm != null && gm.lastMapEntry != null) f.Map = Lookup.MapName(gm.lastMapEntry);
                if (p != null && p.gameMode != null) f.Mode = p.gameMode.name;
                if (p != null) f.Night = p.nightMode;
                for (int t = 0; t < 2; t++) { try { var n = gm.GetTeamName(t); if (!string.IsNullOrEmpty(n)) f.Teams[t] = n; } catch { } }

                var mode = GameModeBase.activeGameMode;
                if (mode != null) f.Seconds = mode.ElapsedTime();
                if (mode is BattleMode bm && battleArmies != null && battleTickets != null
                    && battleArmies.GetValue(bm) is int[] armies && battleTickets.GetValue(bm) is int[] tickets && armies.Length == 2 && tickets.Length == 2)
                {
                    f.Score = new[] { Plural(armies[0], "army", "armies") + ", " + tickets[0] + " tickets", Plural(armies[1], "army", "armies") + ", " + tickets[1] + " tickets" };
                    f.Short = new[] { tickets[0].ToString(), tickets[1].ToString() };
                }
                else if (mode is PointMatch pm && pm.blueScoreText != null && pm.redScoreText != null)
                {
                    f.Score = new[] { pm.blueScoreText.text, pm.redScoreText.text };
                    f.Short = f.Score;
                }

                if (ActorManager.instance != null && ActorManager.instance.spawnPoints != null)
                {
                    var flags = new int[2]; int neutral = 0, any = 0;
                    foreach (var sp in ActorManager.instance.spawnPoints)
                    {
                        if (!(sp is CapturePoint)) continue;
                        any++;
                        if (sp.owner == 0 || sp.owner == 1) flags[sp.owner]++; else neutral++;
                    }
                    if (any > 0) { f.Flags = flags; f.Neutral = neutral; }
                }

                if (MapLists.RunInfo(out var name, out int idx, out int count, out var next, out var nextMode))
                {
                    f.ListName = name; f.ListIndex = idx; f.ListCount = count; f.NextMap = next; f.NextMode = nextMode;
                }
            }
            catch (Exception e) { Plugin.Log.LogDebug("Pause info: " + e.Message); }
            return f;
        }

        static string Plural(int n, string one, string many) => n + " " + (n == 1 ? one : many);
    }

    // Restart, Quit to menu and Quit game end the match: they ask first (B or Cancel keeps playing).
    [HarmonyPatch]
    internal static class PauseConfirmPatches
    {
        static bool confirmed;
        internal static bool Running;   // a confirmed action is running: let the game close its pause menu

        static bool Ask(string question, string action, Action run)
        {
            if (confirmed) { confirmed = false; return true; }
            // "Keep playing" first, so the highlight starts on the safe choice.
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep playing", null),
                new KeyValuePair<string, Action>(action, () =>
                {
                    confirmed = true; Running = true;
                    try { run(); } finally { confirmed = false; Running = false; }
                }),
            };
            ActionMenu.Show(question, items);
            return false;
        }

        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Restart))]
        [HarmonyPrefix]
        static bool Restart(IngameMenuUi __instance) => Ask("Restart this match?", "Restart", () => __instance.Restart());

        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Menu))]
        [HarmonyPrefix]
        static bool Menu(IngameMenuUi __instance) =>
            Ask(MapLists.Running ? "Leave this match? The map list ends too." : "Leave this match?", "Quit to menu", () => __instance.Menu());

        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Quit))]
        [HarmonyPrefix]
        static bool Quit(IngameMenuUi __instance) => Ask("Quit Ravenfield?", "Quit game", () => __instance.Quit());
    }
}
