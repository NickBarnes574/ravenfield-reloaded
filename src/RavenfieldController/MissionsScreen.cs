// MISSIONS (menu rebuild step 2, Nick 2 Jan 2027, picture docs/ux/menus-2027/2-missions.jpg): our own maps on the left, the
// drawn map in the middle, the goals and the few choices on the right, one START MISSION. Replaces Match, the map browser and
// More Match Settings for our own maps; those stay behind OTHER MAPS. Opens over the game's Instant Action page (MatchScreen).
// Difficulty and Support join the choices when they work on our maps (step 4); until then the rules that do are one row.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class MissionsScreen : KitScreen
    {
        public static readonly MissionsScreen Instance = new MissionsScreen();
        // From the picture at 1080p.
        const float ListW = 430f, SideW = 460f, CardH = 232f, CardPic = 156f, OtherH = 70f, GoalH = 46f, Badge = 32f;
        const float ZoomIn = 2.4f;

        List<string> scenes = new List<string>();
        int sel;
        KitList cards;
        GameObject other;
        Image picture;
        RectTransform pictureBox;
        bool zoomed;
        Text title, about, goalsCaption, choicesCaption;
        readonly List<GameObject> goals = new List<GameObject>();
        RectTransform side;
        SettingsPanel choices;
        Button startBtn;
        readonly Dictionary<string, Sprite> drawn = new Dictionary<string, Sprite>();

        // ---------- what there is ----------
        public static List<string> Scenes() { try { return Lookup.Maps().Where(OwnMaps.Is).Select(m => m.sceneName).ToList(); } catch { return new List<string>(); } }
        public static bool Any => OwnMaps.Any();
        public static int Mutators() { try { return ArmiesScreen.AllMutators().Count(m => ArmiesScreen.Active.Contains(m)); } catch { return 0; } }

        // Makes this mission the match that starts next. You always play your own side there: the mission is built round it.
        public static void Use(string scene) { MatchScreen.CurrentMap = scene; if (MatchScreen.Current != null) MatchScreen.Current.Team = 0; }

        string Scene => sel >= 0 && sel < scenes.Count ? scenes[sel] : null;

        protected override void Build()
        {
            TitleText.text = "MISSIONS"; SubText.text = "Pick one, then start";
            float gap = Tokens.Metrics.ColumnGap, pad = Tokens.Space.M, x = Tokens.Space.XL;

            var left = Kit.Place(Kit.Child("Missions", Body), Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(ListW, 0));
            KitHousing.Round(left, "OUR MISSIONS");
            cards = new KitList(left.transform, "Cards", pad, CreateCard, BindCard);
            Kit.Fill(cards.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, OtherH + pad * 2 + 1), new Vector2(-KitHousing.Pad, -KitHousing.Pad));
            Kit.Img(Kit.Place(Kit.Child("Line", left.transform), Vector2.zero, new Vector2(1, 0), new Vector2(pad, OtherH + pad + Tokens.Space.S), new Vector2(-pad, OtherH + pad + Tokens.Space.S + 1)), Theme.Divider, false);
            other = Kit.Place(Kit.Child("RF Other Maps", left.transform), Vector2.zero, new Vector2(1, 0), new Vector2(pad, pad), new Vector2(-pad, pad + OtherH));
            Kit.MakeCard(other, Theme.Interactive).onClick.AddListener(OpenOther);
            Icons.Place(other.transform, IconId.Folder, new Vector2(0, 0.5f), new Vector2(20, 0), 34f, Theme.TextPrimary);
            Kit.Label(other.transform, "Other maps", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(74, 1), new Vector2(-pad, -4));
            Kit.Label(other.transform, "The game and the Workshop", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(74, 4), new Vector2(-pad, -5));

            var mid = Kit.Place(Kit.Child("Map", Body), Vector2.zero, Vector2.one, new Vector2(ListW + gap, 0), new Vector2(-SideW - gap, 0));
            KitHousing.Round(mid);
            picture = Kit.Picture(mid.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
            pictureBox = (RectTransform)picture.transform.parent;

            var right = Kit.Place(Kit.Child("Details", Body), new Vector2(1, 0), Vector2.one, new Vector2(-SideW, 0), Vector2.zero);
            KitHousing.Round(right);
            side = (RectTransform)right.transform;
            title = Kit.Label(side, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, new Vector2(x, -66), new Vector2(-x, -16));
            KitFitLabel.Attach(title);
            about = Kit.Label(side, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), Vector2.one, new Vector2(x, -146), new Vector2(-x, -72));
            about.horizontalOverflow = HorizontalWrapMode.Wrap;
            goalsCaption = Caption("YOUR GOALS"); choicesCaption = Caption("HOW YOU PLAY");
            choices = new SettingsPanel(side, true) { Direct = true };
            choices.Changed = () => UpdatePrompts();
            startBtn = Kit.Button(ActionRow, "START MISSION", Kit.Style.Primary, Start, SideW);
        }

        Text Caption(string s) => Kit.Label(side, s, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), Vector2.one, Vector2.zero, Vector2.zero);
        static void Under(Component c, float y, float h, float x) => Kit.Fill(c.gameObject, new Vector2(0, 1), Vector2.one, new Vector2(x, -y - h), new Vector2(-x, -y));

        // ---------- cards ----------
        GameObject CreateCard(RectTransform parent)
        {
            var go = Kit.Child("RF Mission", parent);
            go.AddComponent<LayoutElement>().preferredHeight = CardH;
            Kit.MakeCard(go, Theme.Interactive).onClick.AddListener(() => { Pick(cards.IndexOf(go)); MenuNav.RequestFocus(startBtn.gameObject); });
            Kit.ShowWhole(Kit.Picture(go.transform, new Vector2(3, -CardPic), new Vector2(-3, -3), new Vector2(0, 1), Vector2.one));
            var n = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(1, 0), new Vector2(18, 36), new Vector2(-18, 72)); n.name = "Name"; KitFitLabel.Attach(n);
            var l = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(1, 0), new Vector2(18, 8), new Vector2(-18, 36)); l.name = "Line"; KitFitLabel.Attach(l);
            return go;
        }

        void BindCard(GameObject go, int i)
        {
            var depth = go.GetComponent<KitDepth>(); if (depth != null) depth.Row = false;     // a card, not a line of a list
            var m = Lookup.Map(scenes[i]);
            Sprite art = null; try { art = m.GetOrLoadImage(); } catch { }
            var pic = go.transform.Find("Picture/Pic").GetComponent<Image>();
            Kit.SetPicture(pic, art); Kit.FillFrame(pic, true);
            string name = Lookup.MapName(m);
            KitFitLabel.SetText(go.transform.Find("Name").GetComponent<Text>(), name);
            DateTime? last = null; bool won = false;
            foreach (var e in ServiceRecord.Entries)
            {
                if (e.Scene != m.sceneName && e.Map != name) continue;
                if (last == null) last = e.When;       // newest first
                if (e.Won) { won = true; break; }
            }
            KitFitLabel.SetText(go.transform.Find("Line").GetComponent<Text>(), MissionModel.Line(last, won && last != null, DateTime.Now));
            Selection.Mark(go, i == sel, Theme.Interactive, new Vector2(1, 0), new Vector2(-18, 26));
        }

        // ---------- content ----------
        public override void OnShown()
        {
            MatchScreen.EnsureLoaded();
            MatchScreen.EndLook();
            string want = MatchScreen.PendingMap ?? MatchScreen.CurrentMap; MatchScreen.PendingMap = null;
            scenes = Scenes();
            sel = MissionModel.First(scenes, want);
            Kit.Clear(TabRow);
            zoomed = false;
            cards.SetCount(scenes.Count);
            ShowMission();
            cards.Focus(sel);
        }

        void Pick(int i)
        {
            if (i < 0 || i == sel) return;
            sel = i; zoomed = false;
            cards.Refresh();
            ShowMission();
        }

        void ShowMission()
        {
            var m = Lookup.Map(Scene);
            startBtn.interactable = m != null;
            if (m == null) return;
            string name = Lookup.MapName(m);
            var info = MissionModel.Of(name);
            Sprite art = null; try { art = m.GetOrLoadImage(); } catch { }
            KitBackdrop.Show(art);
            Kit.SetPicture(picture, Drawn(info) ?? art);
            Zoom(false, new Vector2(0.5f, 0.5f));
            KitFitLabel.SetText(title, name.ToUpperInvariant());
            about.text = info != null ? info.About : "";

            float x = Tokens.Space.XL, y = about.text.Length == 0 ? 84f : 84f + Mathf.Max(28f, about.preferredHeight) + Tokens.Space.M;
            int n = info != null ? info.Goals.Length : 0;
            goalsCaption.gameObject.SetActive(n > 0);
            if (n > 0) { Under(goalsCaption, y, 28, x); y += 34; }
            while (goals.Count < n) goals.Add(MakeGoal());
            for (int i = 0; i < goals.Count; i++)
            {
                goals[i].SetActive(i < n);
                if (i >= n) continue;
                goals[i].transform.Find("Badge/Number").GetComponent<Text>().text = info.Goals[i].Place.ToString();
                goals[i].transform.Find("Text").GetComponent<Text>().text = info.Goals[i].Text;
                Under(goals[i].transform, y, GoalH, x); y += GoalH;
            }
            y += Tokens.Space.M;
            Under(choicesCaption, y, 28, x); y += 32;
            Kit.Fill(choices.Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, KitHousing.Pad), new Vector2(-KitHousing.Pad, -y));
            ShowChoices();
        }

        GameObject MakeGoal()
        {
            var go = Kit.Child("Goal", side);
            var b = Kit.Place(Kit.Child("Badge", go.transform), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -Badge / 2), new Vector2(Badge, Badge / 2));
            var i = b.AddComponent<Image>(); i.sprite = Kit.DotSprite(); i.color = Theme.Danger; i.raycastTarget = false;     // as on the drawn map
            Kit.Label(b.transform, "", TS.Secondary, FontStyle.Bold, Theme.Background, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).name = "Number";
            Kit.Label(go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Badge + Tokens.Space.M, 0), Vector2.zero).name = "Text";
            return go;
        }

        Sprite Drawn(MissionInfo info)
        {
            if (info == null || info.Map == null) return null;
            Sprite s;
            if (drawn.TryGetValue(info.Map, out s) && s != null) return s;
            var t = Glyphs.Once(info.Map);
            return drawn[info.Map] = t != null ? Kit.Sprite(t) : null;
        }

        void ShowChoices()
        {
            var s = MatchScreen.Current;
            if (s == null) return;
            Func<MapEntryData> map = () => Lookup.Map(Scene);
            var all = MatchScreen.MakeDefs(s, map, () => choices.Refresh(), ShowChoices, "", null, 1);
            var defs = new List<SettingDef>();
            foreach (var name in new[] { "Time of day", "Enemy faction", "Enemy color" }) { var d = all.FirstOrDefault(r => r.Label == name); if (d != null) defs.Add(d); }
            var rules = MatchScreen.MakeDefs(s, map, null, null, "", null, 2).Where(d => !d.Header).ToList();
            if (rules.Count > 0)
                defs.Add(new SettingDef
                {
                    Label = "Squad and support", RouteLabel = "Open",
                    Value = () => { int n = MatchScreen.MakeDefs(s, map, null, null, "", null, 2).Count(d => !d.Header && d.Differs != null && d.Differs()); return n == 0 ? "Standard" : n + " changed"; },
                    Activate = () => MoreMatchSettings.Show("", s, map, ShowChoices, "SQUAD AND SUPPORT"),
                });
            defs.Add(new SettingDef { Label = "Mutators", RouteLabel = "Open", Value = () => { int n = Mutators(); return n == 0 ? "None" : n + " on"; }, Activate = () => MutatorsScreen.Show(ShowChoices) });
            choices.Set(defs);
        }

        // ---------- actions ----------
        void Start() { if (Scene == null) return; Use(Scene); MatchScreen.StartMatch(); }

        // The game's and the Workshop's maps: the screens as they were, on a map that isn't ours.
        void OpenOther()
        {
            if (OwnMaps.Is(MatchScreen.CurrentMap) || Lookup.Map(MatchScreen.CurrentMap) == null)
            {
                string first = MatchScreen.Recent.FirstOrDefault(r => Lookup.Map(r) != null && !OwnMaps.Is(r)) ?? Lookup.Maps().Where(m => !OwnMaps.Is(m)).Select(m => m.sceneName).FirstOrDefault();
                if (first != null) MatchScreen.Look(first);   // a look only: going back without a choice keeps the mission
            }
            Kit.Swap(this, MatchScreen.Instance);
        }

        // ---------- the map: right stick click or a mouse click zooms, the stick or the mouse moves it ----------
        public override bool OwnsRightStick => true;

        // The picture is scaled round its pivot, and the pivot sits at the same share of the frame: 0..1 covers the whole map.
        void Zoom(bool on, Vector2 at)
        {
            zoomed = on;
            var rt = picture.rectTransform;
            rt.pivot = new Vector2(Mathf.Clamp01(at.x), Mathf.Clamp01(at.y));
            rt.localScale = Vector3.one * (on ? ZoomIn : 1f);
        }

        bool MouseOnMap(out Vector2 at)
        {
            at = Vector2.zero; Vector2 l;
            if (UiInput.UsingPad || !RectTransformUtility.RectangleContainsScreenPoint(pictureBox, Input.mousePosition, null)) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(pictureBox, Input.mousePosition, null, out l);
            var r = pictureBox.rect;
            at = new Vector2((l.x - r.xMin) / r.width, (l.y - r.yMin) / r.height);
            return true;
        }

        public override void Tick()
        {
            if (Kit.Top != this) return;
            Vector2 at;
            if (MouseOnMap(out at))
            {
                float wheel = Input.GetAxisRaw("Mouse ScrollWheel");
                bool on = wheel > 0f || (wheel == 0f && (Input.GetMouseButtonDown(0) ? !zoomed : zoomed));
                if (on || zoomed) Zoom(on, on ? at : new Vector2(0.5f, 0.5f));
            }
            // With the controller the highlighted mission is the one shown.
            if (UiInput.UsingPad) Pick(cards.IndexOf(MenuNav.CurrentFocus));
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.RStick)) { Zoom(!zoomed, new Vector2(0.5f, 0.5f)); return true; }
            var s = pad.RightStick;
            if (zoomed && s.sqrMagnitude > 0.01f) Zoom(true, picture.rectTransform.pivot + s * 0.9f * Time.unscaledDeltaTime);
            var d = choices.DefOf(focus);
            if (d != null && pad.Pressed(Btn.X) && d.Reset != null) { d.Reset(); ShowChoices(); Toast.Show(d.Label + " reset"); return true; }
            return false;
        }

        public override bool OnDirection(Vector2 d) => choices.Direction(MenuNav.CurrentFocus, d);

        // Enter starts what is highlighted, also when the arrow keys went there.
        public override bool OnPrimary() { int i = cards.IndexOf(MenuNav.CurrentFocus); if (i >= 0) Pick(i); Start(); return true; }

        // B: from the choices back to the missions, from there home.
        public override bool OnBack()
        {
            var f = MenuNav.CurrentFocus;
            if (f != null && f != other && cards.IndexOf(f) < 0 && f.transform.IsChildOf(Root.transform)) { cards.Focus(sel); return true; }
            MatchScreen.LeaveHub();
            return true;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var d = choices.DefOf(focus);
            bool start = focus == startBtn.gameObject, card = cards.IndexOf(focus) >= 0;
            if (d != null) { choices.AddPrompts(p, d); if (d.Reset != null) p.Add(new KeyValuePair<string, string>("X", "Reset")); }
            else p.Add(new KeyValuePair<string, string>("A", start ? "Start mission" : card ? "Choose" : "Open"));
            p.Add(new KeyValuePair<string, string>("R3", "Zoom map"));
            if (!start) p.Add(new KeyValuePair<string, string>("Start", "Start mission"));
            p.Add(new KeyValuePair<string, string>("B", card || focus == other ? "Back" : "Missions"));
        }
    }
}
