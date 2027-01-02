// HOME (menu rebuild step 2, Nick 2 Jan 2027, picture docs/ux/menus-2027/1-home.jpg): the main menu. A list on the left, the
// squad in the middle, what START MISSION starts on the right. START MISSION is selected and repeats the last mission, so
// playing it again is two presses: here and DEPLOY. Replaces the PLAY / MODS / SETTINGS tabs and the single player question.
// ARMORY (Armory.cs): your weapons and squad without a mission.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class HomeScreen : KitScreen
    {
        public static readonly HomeScreen Instance = new HomeScreen();
        // From the picture at 1080p: the list, the panel on the right, a line with and without a second line.
        const float ListW = 430f, NextW = 440f, PicH = 232f, Tall = 88f, Low = 62f, TextX = 74f;
        const float SdlBarH = 76f;   // two text lines + buttons (same as the Mods reload bar)
        const float SquadW = 930f;

        sealed class Line { public GameObject Go; public Button B; public Text Title, Sub; public Image Icon; }
        readonly List<Line> lines = new List<Line>();
        Line start, coop, armory;
        GameObject sdlBar, nextPanel;
        static bool sdlDismissed;    // v0.66.0 (board Safe 5): hidden for this session
        Image nextPic, squad;
        Text nextName, nextAbout;
        KitFacts facts;
        bool canStart, resume;

        protected override void Build()
        {
            TitleText.supportRichText = true;
            TitleText.text = "RAVENFIELD  " + Theme.Rich(Tokens.Colors.Accent) + "RELOADED</color>";   // wordmark (Nick 7 Dec: plain text); Accent is the brand mark here
            // The wordmark stands alone in the header, with the version beside it.
            TitleText.rectTransform.offsetMin = new Vector2(0, -78); TitleText.rectTransform.offsetMax = new Vector2(0, -16);
            TitleText.alignment = TextAnchor.MiddleLeft;
            SubText.fontSize = TS.SmallStatus; SubText.alignment = TextAnchor.LowerLeft;

            squad = Kit.Child("Squad", Body).AddComponent<Image>();
            squad.raycastTarget = false; squad.preserveAspect = true;
            var tex = Glyphs.Resource("art.home-squad.png");
            squad.enabled = tex != null;
            if (tex != null) squad.sprite = Kit.Sprite(tex);

            var list = Kit.Child("Menu", Body);
            float pad = Tokens.Space.M, y = pad;
            start = Add(list.transform, "START MISSION", "x", IconId.Play, Frontend.QuickPlay, ref y);
            Add(list.transform, "MISSIONS", "Choose where you go", IconId.Map, () => Frontend.OpenHub(null), ref y);
            coop = Add(list.transform, "CO-OP", "Host or join a friend", IconId.Users, CoopEntry.Open, ref y);
            armory = Add(list.transform, "ARMORY", "Weapons and squad", "tactical.role-assault", Armory.Show, ref y);
            Add(list.transform, "SERVICE RECORD", null, IconId.ListOrdered, ServiceScreen.Instance.Open, ref y);
            Add(list.transform, "SETTINGS", null, IconId.Settings, () => SettingsTab.OpenStandalone(), ref y);
            Add(list.transform, "QUIT", null, IconId.X, Frontend.Quit, ref y);
            Kit.Fill(list, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -(y - Tokens.Space.S + pad)), new Vector2(ListW, 0));
            KitHousing.Round(list);

            nextPanel = Kit.Place(Kit.Child("Next Mission", Body), Vector2.one, Vector2.one, new Vector2(-NextW, -PicH), Vector2.zero);
            KitHousing.Round(nextPanel, "NEXT MISSION");
            var n = nextPanel.transform; float x = Tokens.Space.XL;
            nextPic = Kit.Picture(n, new Vector2(0, -PicH), Vector2.zero, new Vector2(0, 1), Vector2.one);
            Kit.ShowWhole(nextPic);
            nextName = Kit.Label(n, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(x, -PicH - 58), new Vector2(-x, -PicH - 10));
            KitFitLabel.Attach(nextName);
            nextAbout = Kit.Label(n, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), Vector2.one, new Vector2(x, -PicH - 118), new Vector2(-x, -PicH - 62));
            nextAbout.horizontalOverflow = HorizontalWrapMode.Wrap;
            facts = KitControls.FactRows(n, 43f);
            Kit.Fill(facts.Root.gameObject, Vector2.zero, Vector2.one, new Vector2(x, 0), new Vector2(-x, -PicH - 130));
            BuildSdlBar();
        }

        Line Add(Transform list, string title, string sub, string icon, Action click, ref float y)
        {
            float pad = Tokens.Space.M, h = sub != null ? Tall : Low;
            var l = new Line { Go = Kit.Child("RF Home " + title, list) };
            Kit.Fill(l.Go, new Vector2(0, 1), Vector2.one, new Vector2(pad, -y - h), new Vector2(-pad, -y));
            l.B = Kit.MakeCard(l.Go, Theme.Interactive);
            l.B.onClick.AddListener(() => click());
            l.Icon = Icons.Place(l.Go.transform, icon, new Vector2(0, 0.5f), new Vector2(20, 0), 34f, Theme.TextPrimary);
            l.Title = Kit.Label(l.Go.transform, title, TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, sub != null ? new Vector2(0, 0.5f) : Vector2.zero, Vector2.one, new Vector2(TextX, sub != null ? -2 : 0), new Vector2(-pad, sub != null ? -8 : 0));
            if (sub != null)
            {
                l.Sub = Kit.Label(l.Go.transform, sub, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(TextX, 6), new Vector2(-pad, -4));
                KitFitLabel.Attach(l.Sub);
            }
            lines.Add(l);
            y += h + Tokens.Space.S;
            return l;
        }

        // v0.66.0 (board Safe 5): "Controller support is off" when SDL2 didn't load; DISMISS hides it this session.
        void BuildSdlBar()
        {
            sdlBar = Kit.Child("RF Sdl Bar", Body);
            Kit.Fill(sdlBar, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, SdlBarH));
            Kit.Img(sdlBar, Theme.Surface, true);
            var stripe = Kit.Child("Stripe", sdlBar.transform);
            Kit.Fill(stripe, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(4, 0));
            Kit.Img(stripe, Theme.Warning, false);
            Kit.Label(sdlBar.transform, AboutModel.SdlBarTitle, TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(20, 0), new Vector2(-480, -8));
            var t = Kit.Label(sdlBar.transform, AboutModel.SdlBarText, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(20, 8), new Vector2(-480, -2));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            var bh = Kit.Child("Buttons", sdlBar.transform);
            Kit.Fill(bh, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-464, -24), new Vector2(-14, 24));
            var hl = bh.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            Kit.Button(bh.transform, "DETAILS", Kit.Style.Secondary, () => SettingsTab.OpenStandalone(SettingsTab.AboutCat), 200).gameObject.name = "RF Sdl Details";
            Kit.Button(bh.transform, "DISMISS", Kit.Style.Ghost, () => { sdlDismissed = true; UpdateSdlBar(); MenuNav.RequestFocus(First()); }, 200).gameObject.name = "RF Sdl Dismiss";
        }
        void UpdateSdlBar() { bool on = AboutModel.ShowSdlBar(Plugin.Pad != null && Plugin.Pad.Available, sdlDismissed); if (sdlBar.activeSelf != on) sdlBar.SetActive(on); }

        GameObject First() => (canStart ? start : lines[1]).Go;
        string lastLine;

        public override void OnShown()
        {
            SubText.text = "v" + Plugin.Version;
            SubText.rectTransform.offsetMin = new Vector2(TitleText.preferredWidth + Tokens.Space.M, -66); SubText.rectTransform.offsetMax = new Vector2(0, -30);
            Refresh();
            var at = lines.FirstOrDefault(l => l.Go.name == lastLine && l.Go.activeSelf && l.B.interactable);
            MenuNav.RequestFocus(at != null && at != lines[1] ? at.Go : First());    // back from a mission or its setup: ready to start
            resume = CoopEntry.AfterHub != CoopEntry.Resume.None;
        }

        public override void OnHidden()
        {
            var f = MenuNav.CurrentFocus;
            lastLine = f != null && lines.Any(l => l.Go == f) ? f.name : null;
        }

        internal void Refresh()
        {
            MatchScreen.EndLook();
            string map = null, name = null, time = null, mode = null; Sprite art = null; MapEntryData md = null; MatchSettings last = null;
            string own = MissionsScreen.Scenes().FirstOrDefault();
            bool own1 = false;
            try
            {
                last = MatchScreen.PeekLast(out map);
                md = map != null ? Lookup.Map(map) : null;
                if (map != null) name = md != null ? Lookup.MapName(md) : System.IO.Path.GetFileNameWithoutExtension(map);
                if (last != null && md != null) time = last.TimeWord(OwnMaps.Is(md));
            }
            catch { }
            start.Sub.text = MissionModel.Start(name, md != null, time, own != null ? Lookup.MapName(own) : null, CoopBridge.Active, out canStart);
            KitFitLabel.SetText(start.Sub, start.Sub.text);
            start.B.interactable = canStart;
            start.Title.color = canStart ? Theme.TextPrimary : Theme.TextDisabled;
            if (start.Icon != null) start.Icon.color = start.Title.color;
            bool showCoop = CoopEntry.Offered;
            bool showArmory = Armory.Can;
            if (coop.Go.activeSelf != showCoop || armory.Go.activeSelf != showArmory) { coop.Go.SetActive(showCoop); armory.Go.SetActive(showArmory); Arrange(); }
            KitFitLabel.SetText(armory.Sub, Armory.About);
            if (coop.Sub != null) KitFitLabel.SetText(coop.Sub, CoopBridge.Active ? "Back to your session" : "Host or join a friend");

            if (md == null && own != null) { md = Lookup.Map(own); own1 = true; }
            nextPanel.SetActive(md != null);
            if (md != null)
            {
                try { art = md.GetOrLoadImage(); } catch { }
                if (!own1) try { var gm = last != null ? Lookup.Mode(OwnMaps.Mode(md, last.Mode)) : null; mode = md.metaData.hasBuiltInGameMode ? null : gm != null ? gm.name : null; } catch { }
                var info = MissionModel.Of(Lookup.MapName(md));
                KitFitLabel.SetText(nextName, Lookup.MapName(md).ToUpperInvariant());
                nextAbout.text = info != null ? info.Short : mode ?? "Map's own mode";
                Kit.SetPicture(nextPic, art); Kit.FillFrame(nextPic, OwnMaps.Is(md));
                KitBackdrop.Show(art);
                var f = new List<KeyValuePair<string, string>> { Fact("Time of day", own1 || time == null ? "Day" : time) };
                if (OwnMaps.Is(md)) f.Add(Fact("Difficulty", MissionSetup.Levels[MissionRules.LevelOf(own1 ? null : last, md)]));
                if (OwnMaps.Is(md) && Armory.Can) f.Add(Fact("Your squad", SquadPlanModel.Line(SquadStore.Now)));
                int mut = MissionsScreen.Mutators();
                if (mut > 0) f.Add(Fact("Mutators", mut + " on"));
                AarOutcome r;
                if (!own1 && LastResult.For(map, mode, out r))
                    f.Add(Fact("Last time", Theme.Rich(AarModel.Good(r) ? Tokens.Colors.Success : AarModel.Bad(r) ? Tokens.Colors.Danger : Tokens.Colors.TextPrimary) + AarModel.Phrase(r) + "</color>"));
                facts.Set(f);
                ((RectTransform)nextPanel.transform).offsetMin = new Vector2(-NextW, -(PicH + 130 + f.Count * (43f + Tokens.Space.XS) + Tokens.Space.M));
            }
            UpdateSdlBar();
        }

        static KeyValuePair<string, string> Fact(string name, string value) => new KeyValuePair<string, string>(name, value);

        void Arrange()
        {
            float pad = Tokens.Space.M, y = pad;
            foreach (var l in lines)
            {
                if (!l.Go.activeSelf) continue;
                float h = l.Sub != null ? Tall : Low;
                Kit.Fill(l.Go, new Vector2(0, 1), Vector2.one, new Vector2(pad, -y - h), new Vector2(-pad, -y));
                y += h + Tokens.Space.S;
            }
            ((RectTransform)lines[0].Go.transform.parent).offsetMin = new Vector2(0, -(y - Tokens.Space.S + pad));
        }

        public override void Tick()
        {
            if (Kit.Top == this && resume) { resume = false; CoopEntry.ResumeOnHome(); return; }
            // The squad fills the room between the panels, feet a little below them; narrower screens make it smaller.
            float w = Mathf.Clamp(Body.rect.width - ListW - NextW - Tokens.Space.S, 300f, SquadW);
            var rt = squad.rectTransform;
            if (Mathf.Abs(rt.sizeDelta.x - w) < 0.5f) return;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(w, squad.sprite != null ? w * squad.sprite.rect.height / squad.sprite.rect.width : w);
            rt.anchoredPosition = new Vector2((ListW - NextW) / 2f, -42f);
        }

        public override bool OnBack() { Frontend.Quit(); return true; }
        public override bool OnPrimary() { if (canStart) Frontend.QuickPlay(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", focus == start.Go ? "Start mission" : "Open"));
            if (canStart && focus != start.Go) p.Add(new KeyValuePair<string, string>("Start", "Start mission"));
            p.Add(new KeyValuePair<string, string>("B", "Quit"));
        }
    }
}
