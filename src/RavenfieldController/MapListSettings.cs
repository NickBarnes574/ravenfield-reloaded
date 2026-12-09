// MAP LIST SETTINGS (v0.62.6, board Rules 1): order, repeat and what happens after each match, per list.
// Opened with View on the list's defaults row, or "Map list settings" in the list's View menu. Saved in the list
// file (rule.* lines, see ListRules). The right panel explains the focused rule in plain words.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class MapListSettings : KitScreen
    {
        public static readonly MapListSettings Instance = new MapListSettings();
        MapList list;
        Action changed, editDefaults;
        bool persist = true;                // false = the Match queue (v0.68.2): edits stay in memory until SAVE LIST
        SettingsPanel panel;
        Text expCaption, expTitle, expBody, expChoices;
        const float LeftW = 960f;   // settings column as board Rules 1 (640 x 1.5)

        static readonly int[] Countdowns = { ListRules.Global, ListRules.Off, 5, 10, 15, 20, 30, 45, 60 };

        protected override void Build()
        {
            var left = Kit.Child("Settings", Body);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(LeftW, 0));
            panel = new SettingsPanel(left.transform);
            Kit.Fill(panel.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            panel.Changed = Save;

            var right = Kit.Child("Explain", Body);
            Kit.Fill(right, new Vector2(0, 1), new Vector2(1, 1), new Vector2(LeftW + 60, -290), Vector2.zero);
            Kit.Img(right, Theme.Surface, true);
            expCaption = Kit.Label(right.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -52), new Vector2(-24, -22));
            expTitle = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -100), new Vector2(-24, -54));
            expBody = Kit.Label(right.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(24, 60), new Vector2(-24, -108));
            expBody.horizontalOverflow = HorizontalWrapMode.Wrap; expBody.lineSpacing = 1.25f;
            expChoices = Kit.Label(right.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 18), new Vector2(-24, 54));
            expChoices.supportRichText = true;

            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => Close(), 220);
        }

        public static void Show(MapList l, Action onChanged) { Show(l, onChanged, true, null); }

        // persist false: the working queue's copy (nothing written to a list file). editDefaults: adds the
        // "Defaults for added maps" row (mock 08), which opens the defaults editor.
        public static void Show(MapList l, Action onChanged, bool persist, Action editDefaults)
        {
            var s = Instance;
            s.list = l; s.changed = onChanged; s.persist = persist; s.editDefaults = editDefaults;
            s.Open();
            s.TitleText.text = persist ? "MAP LIST SETTINGS" : "QUEUE SETTINGS";
            s.SubText.text = persist ? l.Name + "  ·  " + l.Entries.Count + (l.Entries.Count == 1 ? " map" : " maps")
                : l.Entries.Count + (l.Entries.Count == 1 ? " match queued" : " matches queued") + "  ·  changes apply to the queue; SAVE LIST keeps them";
            Kit.Clear(s.TabRow);
            s.Rebuild();
            s.panel.Rows.Focus(1);
        }

        void Save()
        {
            if (persist) MapLists.Save(list, null);
            changed?.Invoke();
        }

        void Rebuild() { panel.Set(Defs()); }

        static SettingDef Header(string t) => new SettingDef { Label = t, Header = true };

        static T Cycle<T>(T[] all, T cur, int dir)
        {
            int i = Array.IndexOf(all, cur); if (i < 0) i = 0;
            return all[(i + dir + all.Length) % all.Length];
        }

        List<SettingDef> Defs()
        {
            var r = list.Rules;
            var d = new List<SettingDef>
            {
                Header(persist ? "ORDER" : "PLAYBACK"),
                new SettingDef { Label = "Order", Value = () => list.Shuffle ? "Shuffled" : "In order", Change = x => list.Shuffle = !list.Shuffle, Reset = () => list.Shuffle = false, IsOverridden = () => list.Shuffle },
                new SettingDef { Label = "Repeat", Value = () => list.Repeat ? "On" : "Off", Change = x => list.Repeat = !list.Repeat, Reset = () => list.Repeat = false, IsOverridden = () => list.Repeat },
                Header("AFTER EACH MATCH"),
                new SettingDef { Label = "Countdown", Value = () => CountdownWord(r.Countdown), Change = x => r.Countdown = Cycle(Countdowns, r.Countdown, x), Reset = () => r.Countdown = ListRules.Global, IsOverridden = () => r.Countdown != ListRules.Global },
                new SettingDef { Label = "After a victory", Value = () => ListRules.StepWord(r.AfterWin), Change = x => r.AfterWin = r.AfterWin == ListStep.Next ? ListStep.Wait : ListStep.Next, Reset = () => r.AfterWin = ListStep.Next, IsOverridden = () => r.AfterWin != ListStep.Next },
                new SettingDef { Label = "After a defeat", Value = () => ListRules.StepWord(r.AfterLoss), Change = x => { r.AfterLoss = Cycle(new[] { ListStep.Next, ListStep.Retry, ListStep.Wait }, r.AfterLoss, x); Rebuild(); }, Reset = () => { r.AfterLoss = ListStep.Next; Rebuild(); }, IsOverridden = () => r.AfterLoss != ListStep.Next },
            };
            if (r.AfterLoss == ListStep.Retry)
                d.Add(new SettingDef { Label = "      Retries", Value = () => "Up to " + r.Attempts + " attempts", Change = x => r.Attempts = Cycle(ListRules.AttemptChoices, r.Attempts, x), Reset = () => r.Attempts = 3, IsOverridden = () => r.Attempts != 3 });
            d.Add(Header("END OF THE LIST"));
            d.Add(new SettingDef { Label = "After the last map", Value = () => r.EndToMenu ? "Back to Instant Action" : "Show summary", Change = x => r.EndToMenu = !r.EndToMenu, Reset = () => r.EndToMenu = false, IsOverridden = () => r.EndToMenu });
            if (!persist)
            {
                // Global (MapLists.AutoAdvance), shown here because the queue is where it matters now.
                d.Insert(3, new SettingDef { Label = "Auto-advance", Value = () => MapLists.AutoAdvance ? "On (all lists)" : "Off (all lists)", Change = x => MapLists.AutoAdvance = !MapLists.AutoAdvance, Reset = () => MapLists.AutoAdvance = true, IsOverridden = () => !MapLists.AutoAdvance });
            }
            if (editDefaults != null)
            {
                d.Add(Header("NEW MATCHES"));
                var ed = editDefaults;
                d.Add(new SettingDef { Label = "Defaults for added maps", Value = () => QueueColumn.Summary("", list.Defaults ?? new MatchSettings()), Activate = () => ed() });
            }
            return d;
        }

        static string CountdownWord(int c) => c == ListRules.Global ? MapLists.CountdownSeconds + " s (global)" + (MapLists.AutoAdvance ? "" : ", off") : c == ListRules.Off ? "Off" : c + " s";

        // ---------- right panel: the focused rule in plain words ----------
        public override void Tick()
        {
            var def = panel.DefOf(MenuNav.CurrentFocus);
            if (def == null || list == null) return;
            var r = list.Rules;
            expCaption.text = def.Label.Trim().ToUpperInvariant();
            expTitle.text = def.Value != null ? def.Value() : "";
            string body = "", choices = "";
            switch (def.Label.Trim())
            {
                case "Order": body = list.Shuffle ? "The maps play in a new random order each time the list starts." : "The maps play from top to bottom."; choices = "In order · Shuffled"; break;
                case "Repeat": body = list.Repeat ? "After the last map the list starts again from map 1, so it never ends by itself." : "The list ends after its last map."; choices = "Off · On"; break;
                case "Countdown": body = "How long the After Action Report counts down before it goes to the next step on its own. Global uses the Map Lists countdown setting. Off always waits for you."; choices = "Global · Off · 5 to 60 s"; break;
                case "After a victory": body = r.AfterWin == ListStep.Wait ? "After a victory the report waits for you: no countdown, you pick what's next." : "After a victory the report counts down to the next map."; choices = "<b>Next map</b> (as before) · <b>Wait for me</b>"; break;
                case "After a defeat":
                    body = r.AfterLoss == ListStep.Retry ? "After a defeat the report counts down to the same map again, up to " + r.Attempts + " attempts. After the last one the countdown goes to the next map. You can still pick any action yourself."
                         : r.AfterLoss == ListStep.Wait ? "After a defeat the report waits for you: no countdown, you pick what's next."
                         : "After a defeat the report counts down to the next map.";
                    choices = "<b>Next map</b> (as before) · <b>Retry this map</b> · <b>Wait for me</b>"; break;
                case "Retries": body = "Attempts at one map, the first one included, before the list moves on. The summary counts the map once."; choices = "2 · 3 · 5"; break;
                case "Auto-advance": body = "After a queued match ends, the report counts down and starts the next one on its own. Off waits until you pick Next map. This setting is shared by every map list."; choices = "On · Off"; break;
                case "Defaults for added maps": body = "The settings ADD MAPS gives new matches. ADD TO QUEUE always copies the match you set up instead. Changing these doesn't change matches already in the queue."; choices = "A edits them"; break;
                case "After the last map": body = r.EndToMenu ? "When the last map ends, Finish map list goes straight back to Instant Action." : "When the last map ends, Finish map list shows the summary of the whole list."; choices = "Show summary · Back to Instant Action"; break;
            }
            expBody.text = body; expChoices.text = "Choices: " + choices;
        }

        public override bool OnDirection(Vector2 d) => panel.Direction(MenuNav.CurrentFocus, d);

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (panel.DefOf(focus) != null && pad.Pressed(Btn.X)) panel.Reset(focus);
            return false;
        }

        public override bool OnPrimary() { Close(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            SettingsPanel.AddPrompt(p, panel.DefOf(focus));
            p.Add(new KeyValuePair<string, string>("X", "Reset"));
            p.Add(new KeyValuePair<string, string>("Start", "Done"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
