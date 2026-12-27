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

    // Restart, End and Quit game end the match: they ask first, with what is lost and kept (v0.61.1 wording).
    // Cancel is listed first, so the highlight starts on the safe choice; B also cancels.
    [HarmonyPatch]
    internal static class PauseConfirmPatches
    {
        static bool confirmed;
        internal static bool Running;   // a confirmed action is running: let the game close its pause menu

        static bool Ask(string[] q, Action run)
        {
            if (confirmed) { confirmed = false; return true; }
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>(q[2], () =>
                {
                    confirmed = true; Running = true;
                    try { run(); } finally { confirmed = false; Running = false; }
                }),
            };
            ActionMenu.Show(q[0], q[1], items);
            return false;
        }

        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Restart))]
        [HarmonyPrefix]
        static bool Restart(IngameMenuUi __instance) => Ask(PauseModel.RestartConfirm(PauseLabels.Context()), () => __instance.Restart());

        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Menu))]
        [HarmonyPrefix]
        static bool Menu(IngameMenuUi __instance) => Ask(PauseModel.EndConfirm(PauseLabels.Context()), () => __instance.Menu());

        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Quit))]
        [HarmonyPrefix]
        static bool Quit(IngameMenuUi __instance) => Ask(PauseModel.QuitConfirm(PauseLabels.Context()), () => __instance.Quit());
    }

    // Context-aware pause labels (v0.61.1): Resume says where it goes back to, session actions say what they end.
    // Buttons are found by the game method they call, so translations or other mods' renames don't matter.
    internal static class PauseLabels
    {
        static bool wasOpen, fromDeploy;

        internal static PauseContext Context()
        {
            var c = new PauseContext { FromDeploy = fromDeploy, SpecOps = GameModeBase.activeGameMode is SpecOpsMode, ListRunning = MapLists.Running };
            string n, nm, nmo; int idx, cnt;
            if (MapLists.RunInfo(out n, out idx, out cnt, out nm, out nmo)) { c.ListIndex = idx; c.ListCount = cnt; }
            return c;
        }

        // Every frame from Screens.Pause; relabels once each time the menu opens.
        internal static void Tick(Transform container)
        {
            bool open = IngameMenuUi.IsOpen();
            if (open && !wasOpen)
            {
                fromDeploy = LoadoutUi.instance != null && LoadoutUi.IsOpen();
                var c = Context();
                foreach (Transform child in container)
                {
                    var btn = child.GetComponent<Button>();
                    var label = child.GetComponentInChildren<Text>(true);
                    if (btn == null || label == null) continue;
                    string m = Method(btn);
                    if (m == "Resume") label.text = PauseModel.ResumeLabel(c);
                    else if (m == "Restart") label.text = PauseModel.RestartLabel(c);
                    else if (m == "Menu") label.text = PauseModel.EndLabel(c);
                    else if (m == "Quit") label.text = PauseModel.QuitLabel;
                }
            }
            wasOpen = open;
        }

        // The button's identity for ordering: the game's method name, or our own button's object name.
        internal static string Key(Button b)
        {
            string m = Method(b);
            return string.IsNullOrEmpty(m) ? b.gameObject.name : m;
        }

        static string Method(Button b)
        {
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
            {
                var m = b.onClick.GetPersistentMethodName(i);
                if (!string.IsNullOrEmpty(m)) return m;
            }
            return "";
        }
    }

    // Escape on the deploy screen (v0.61.1, Nick's table): a Reloaded screen or the game's weapon list on top
    // handles it themselves; alive = back to the game; not deployed yet or dead = the pause menu (the game's own
    // toggle). The controller's B does the same through MenuNav.Back.
    [HarmonyPatch]
    internal static class DeployEscapePatch
    {
        [HarmonyPatch(typeof(FpsActorController), nameof(FpsActorController.TogglePauseMenuInput))]
        [HarmonyPostfix]
        static void Toggle(ref bool __result)
        {
            if (!__result || InputScope.Paused || LoadoutUi.instance == null || !LoadoutUi.IsOpen()) return;
            if (Kit.AnyOpen || Screens.DeployPickerOpen) { __result = false; return; }   // that screen's own Back handles the key
            var a = LocalPlayer.actor;
            if (a != null && !a.dead) { __result = false; LoadoutUi.Hide(); }
        }
    }

    // Sorts the pause buttons into PauseModel's groups every frame and puts a gap between non-empty groups.
    internal static class PauseOrder
    {
        static readonly List<KeyValuePair<long, Transform>> items = new List<KeyValuePair<long, Transform>>();
        internal static int Apply(Transform container, GameObject[] gaps) => Apply(container, gaps, null);

        // UX-V01c: captions[g] (may be null) sits right after the gap above group g while that group has a visible button.
        internal static int Apply(Transform container, GameObject[] gaps, GameObject[] captions)
        {
            items.Clear();
            int idx = 0;
            foreach (Transform child in container)
            {
                idx++;
                var btn = child.GetComponent<Button>();
                if (btn == null) continue;
                string key = PauseLabels.Key(btn);
                long sort = PauseModel.Group(key) * 10000L + PauseModel.Order(key) * 100L + idx;
                items.Add(new KeyValuePair<long, Transform>(sort, child));
            }
            items.Sort((a, b) => a.Key.CompareTo(b.Key));
            int n = 0, sib = 0, lastGroup = -1, gapUsed = 0;
            bool[] gapOn = new bool[gaps != null ? gaps.Length : 0];
            bool[] capOn = new bool[captions != null ? captions.Length : 0];
            foreach (var it in items)
            {
                int g = (int)(it.Key / 10000L);
                bool active = it.Value.gameObject.activeSelf;
                if (active && lastGroup >= 0 && g != lastGroup && gaps != null && gapUsed < gaps.Length && gaps[gapUsed] != null)
                {
                    if (gaps[gapUsed].transform.GetSiblingIndex() != sib) gaps[gapUsed].transform.SetSiblingIndex(sib);
                    gapOn[gapUsed] = true; gapUsed++; sib++;
                }
                if (active && g != lastGroup && captions != null && g < captions.Length && captions[g] != null)
                {
                    if (captions[g].transform.GetSiblingIndex() != sib) captions[g].transform.SetSiblingIndex(sib);
                    capOn[g] = true; sib++;
                }
                if (it.Value.GetSiblingIndex() != sib) it.Value.SetSiblingIndex(sib);
                sib++;
                if (active) { n++; lastGroup = g; }
            }
            for (int i = 0; i < gapOn.Length; i++)
                if (gaps[i] != null && gaps[i].activeSelf != gapOn[i]) gaps[i].SetActive(gapOn[i]);
            for (int i = 0; i < capOn.Length; i++)
                if (captions[i] != null && captions[i].activeSelf != capOn[i]) captions[i].SetActive(capOn[i]);
            return n;
        }
    }
}
