// Service Record (0.85.20.79): remembers every finished match and shows them (Nick 27 Dec 2026: replaces the Campaign
// card on PLAY). Matches come from the same capture as the After Action Report, also when the report itself is off;
// kills per weapon from the game's own kill counter. Matches left before the end have no result and don't count.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class ServiceRecord
    {
        internal static string FileName => Path.Combine(Reloaded.Folder, "service-record.txt");
        static List<ServiceEntry> entries;

        // Newest first.
        public static List<ServiceEntry> Entries
        {
            get
            {
                if (entries != null) return entries;
                try { entries = File.Exists(FileName) ? ServiceModel.Read(File.ReadAllLines(FileName)) : new List<ServiceEntry>(); }
                catch (Exception e) { Plugin.Log.LogWarning("[Record] read: " + e.Message); return new List<ServiceEntry>(); }   // not kept: read again next time
                return entries;
            }
        }

        // Called once per match with what the After Action Report captured.
        public static void Add(MatchRecord r)
        {
            try
            {
                var gm = GameManager.instance;
                string scene = gm != null && gm.lastMapEntry != null ? gm.lastMapEntry.sceneName : "";
                bool night = false; try { night = GameManager.GameParameters().nightMode; } catch { }
                var e = ServiceModel.From(r, scene, night, CoopBridge.Active, DateTime.Now, weapons);
                Directory.CreateDirectory(Reloaded.Folder);
                string line = ServiceModel.Line(e) + "\n";
                File.AppendAllText(FileName, File.Exists(FileName) ? line : ServiceModel.Header + "\n" + line);
                entries = null;
                Plugin.Log.LogInfo("[Record] saved: " + e.Map + ", " + e.Mode + ", " + e.Outcome + ", " + e.Kills + " kills, " + e.Weapons.Sum(w => w.Value) + " with a known weapon");
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[Record] save: " + ex.Message); }
        }

        // Rewrites the file without some matches; the file as it was stays beside it.
        public static bool Keep(Func<ServiceEntry, bool> keep)
        {
            try
            {
                if (!File.Exists(FileName)) return true;
                var lines = File.ReadAllLines(FileName);
                var left = ServiceModel.Read(lines).Where(keep).Reverse().Select(ServiceModel.Line);
                string tmp = FileName + ".new";
                File.WriteAllLines(tmp, new[] { ServiceModel.Header }.Concat(left).ToArray());
                File.Copy(FileName, FileName + ".bak", true);
                File.Copy(tmp, FileName, true);
                File.Delete(tmp);
                entries = null;
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Record] rewrite: " + e.Message); return false; }
        }

        // ---------- kills per weapon in the running match ----------
        static readonly Dictionary<string, int> weapons = new Dictionary<string, int>();

        internal static class Patches
        {
            [HarmonyPostfix, HarmonyPatch(typeof(GameResultsTracker), "Reset")]
            static void Reset() => weapons.Clear();

            // The game counts the kill here and looks at the same weapon. None for fire support, mines and some vehicle guns.
            [HarmonyPostfix, HarmonyPatch(typeof(GameResultsTracker), "AddPlayerKill")]
            static void Kill(DamageInfo info)
            {
                try
                {
                    var w = info.sourceWeaponEntry;
                    if (w == null || string.IsNullOrEmpty(w.name)) return;
                    int n; weapons.TryGetValue(w.name, out n); weapons[w.name] = n + 1;
                }
                catch (Exception e) { Plugin.Log.LogWarning("[Record] kill: " + e.Message); }
            }
        }

        // ---------- pictures ----------
        internal static Sprite MapArt(string scene)
        {
            try { var m = Lookup.Map(scene); return m != null ? m.GetOrLoadImage() : null; } catch { return null; }
        }

        internal static Sprite WeaponArt(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            try { return WeaponPicker.SpriteOf(WeaponManager.instance.allWeapons.FirstOrDefault(w => w != null && w.name == name)); } catch { return null; }
        }

        // ---------- pieces the card and the screen share ----------
        internal static Color ColorOf(ServiceEntry e) => e.Won ? Theme.Success : e.Lost ? Theme.Danger : Theme.TextSecondary;
        internal static string IconOf(ServiceEntry e) => e.Won ? IconId.Check : e.Lost ? IconId.X : IconId.Minus;

        internal static Image Art(Transform parent)
        {
            var img = Kit.Child("Weapon", parent).AddComponent<Image>();
            img.preserveAspect = true; img.raycastTarget = false;
            return img;
        }
        internal static void SetArt(Image img, Sprite s) { img.sprite = s; img.enabled = s != null; }

        // The last results as a row of marks, newest first.
        internal static void Form(RectTransform row, List<ServiceEntry> list)
        {
            Kit.Clear(row);
            for (int i = 0; i < ServiceModel.FormLength; i++)
            {
                var cell = Kit.Child("Result", row);
                var e = i < list.Count ? list[i] : null;
                Kit.Img(cell, e != null ? Theme.Alpha(ColorOf(e), 0.13f) : Theme.Alpha(Theme.TextSecondary, 0.06f), false);   // a tint of the result's own color, no new color
                Kit.Round(cell.GetComponent<Image>(), Kit.Radius.Control);
                if (e != null) Icons.Place(cell.transform, IconOf(e), new Vector2(0.5f, 0.5f), Vector2.zero, Tokens.Metrics.IconSize * 0.75f, ColorOf(e));
            }
        }
        internal static RectTransform FormRow(Transform parent)
        {
            return Frontend.Row(parent, "Form", Tokens.Space.S * 0.75f);
        }

        // A big number with its name under it.
        internal static Text Number(Transform parent, string label, Color c, Vector2 anchor, float x, float bottom, float w, TextAnchor side = TextAnchor.LowerLeft)
        {
            Kit.Label(parent, label, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, side, anchor, anchor, new Vector2(x, bottom), new Vector2(x + w, bottom + 24)).name = "Name";
            return Kit.Label(parent, "", TS.Display, FontStyle.Bold, c, side, anchor, anchor, new Vector2(x, bottom + 22), new Vector2(x + w, bottom + 74));
        }
    }

    // The card's contents on PLAY. Laid out from the bottom up, so a lower card (the "no controller" bar is up) only loses picture.
    internal class ServiceCard
    {
        const float Edge = 13f, X = 28f + Edge;    // the metal's width; text inset as the Instant Action card
        readonly GameObject full, empty;
        readonly Image map, gun;
        readonly Text mapName, mapCount, gunName, gunCount, gunLabel, won, lost, kills, played, note;
        readonly RectTransform form;

        public ServiceCard(GameObject card)
        {
            var bottom = Kit.Child("Text", card.transform);
            Kit.Fill(bottom, Vector2.zero, new Vector2(1, 0), new Vector2(Edge, Edge), new Vector2(-Edge, 217));
            note = PlayTab.CardText(bottom.transform, "SERVICE RECORD", "Your matches, kills and favorites.", "");

            full = Kit.Place(Kit.Child("Record", card.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var t = full.transform; Vector2 bl = Vector2.zero, br = new Vector2(1, 0);
            form = ServiceRecord.FormRow(t);
            Kit.Fill(form.gameObject, bl, br, new Vector2(X, 226), new Vector2(-X, 254));
            string[] names = { "Won", "Lost", "Kills", "Played" };
            float[] at = { 0f, 0.18f, 0.365f, 0.62f };       // kills and time are the wide ones
            var n = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var col = Kit.Place(Kit.Child(names[i], t), new Vector2(at[i], 0), new Vector2(at[i], 0), new Vector2(X, 268), new Vector2(X + 160, 342));
                n[i] = ServiceRecord.Number(col.transform, names[i], i == 0 ? Theme.Success : i == 1 ? Theme.Danger : Theme.TextPrimary, bl, 0, 0, 160);
            }
            won = n[0]; lost = n[1]; kills = n[2]; played = n[3];
            Kit.Img(Kit.Place(Kit.Child("Line", t), bl, br, new Vector2(X, 354), new Vector2(-X, 355)), Theme.Divider, false);
            var w = Kit.Place(Kit.Child("Weapon Row", t), bl, br, new Vector2(X, 364), new Vector2(-X, 454));
            gun = ServiceRecord.Art(w.transform);
            Kit.Fill(gun.gameObject, Vector2.zero, new Vector2(0.44f, 1), new Vector2(0, 4), new Vector2(0, -4));
            gunLabel = Kit.Label(w.transform, "Favorite weapon", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0.48f, 0.5f), Vector2.one, new Vector2(0, 4), Vector2.zero);
            gunName = Kit.Label(w.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0.48f, 0), new Vector2(1, 0.5f), Vector2.zero, new Vector2(-104, 0));
            gunCount = Kit.Label(w.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperRight, new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(-100, 0), new Vector2(0, -3));
            map = Kit.Picture(t, new Vector2(Edge, 462), new Vector2(-Edge, -Edge), Vector2.zero, Vector2.one);
            var strip = Kit.Place(Kit.Child("Shade", t), bl, br, new Vector2(Edge, 462), new Vector2(-Edge, 530));
            Kit.Img(strip, Theme.Alpha(Theme.Background, 0.9f), false);     // as the picture cards' shade
            float sx = X - Edge;
            Kit.Label(strip.transform, "Most played map", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(sx, 4), Vector2.zero);
            mapName = Kit.Label(strip.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(sx, 0), new Vector2(-sx - 124, 0));
            mapCount = Kit.Label(strip.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperRight, new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(-sx - 120, 0), new Vector2(-sx, -3));
            KitFitLabel.Attach(gunName); KitFitLabel.Attach(mapName);

            empty = Kit.Place(Kit.Child("Empty", card.transform), Vector2.zero, Vector2.one, new Vector2(Edge, 217), new Vector2(-Edge, -Edge));
            var none = KitControls.EmptyState(empty.transform, EmptyKind.Empty, "No matches yet", "Finish a match and it shows up here.", picture: IconId.Shield);
            Kit.Fill(none, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public void Refresh()
        {
            var list = ServiceRecord.Entries;
            var s = ServiceModel.Totals(list);
            full.SetActive(list.Count > 0); empty.SetActive(list.Count == 0);
            note.text = list.Count > 0 ? ServiceModel.Since(s, DateTime.Now) : "Counts from now on";
            if (list.Count == 0) return;
            won.text = s.Won.ToString(); lost.text = s.Lost.ToString(); kills.text = s.Kills.ToString(); played.text = ServiceModel.PlayedShort(s.Seconds);
            ServiceRecord.Form(form, list);
            Kit.SetPicture(map, ServiceRecord.MapArt(s.MapScene));
            KitFitLabel.SetText(mapName, s.MapName); mapCount.text = ServiceModel.Count(s.MapMatches, "match");
            bool any = s.Weapon.Length > 0;
            ServiceRecord.SetArt(gun, ServiceRecord.WeaponArt(s.Weapon));
            KitFitLabel.SetText(gunName, any ? s.Weapon : "None yet"); gunCount.text = any ? ServiceModel.Count(s.WeaponKills, "kill") : "";
        }
    }

    internal class ServiceScreen : KitScreen
    {
        public static readonly ServiceScreen Instance = new ServiceScreen();
        const float SideW = 432f, TotalsH = 462f, PicH = 220f, RowH = 63f;   // approved picture (27 Dec)

        KitList rows;
        List<ServiceEntry> shown = new List<ServiceEntry>();
        List<string> modes = new List<string>();
        string mode;                       // null = all
        ServiceEntry detail;
        GameObject columns, empty, favorites, gunBox;
        Text won, lost, rate, title, about, result, gunName, gunCount, usedName, usedCount, mapName, mapCount;
        Image picture, mapPic, gunPic, usedPic, resultIcon;
        RectTransform form;
        KitFacts totals, facts;

        protected override void Build()
        {
            TitleText.text = "SERVICE RECORD";
            float pad = Tokens.Space.XL, gap = Tokens.Metrics.ColumnGap;
            columns = Kit.Place(Kit.Child("Columns", Body), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var c = columns.transform;
            Vector2 tl = new Vector2(0, 1), tr = Vector2.one;

            // ---------- left: totals, favorites ----------
            var left = Kit.Place(Kit.Child("Totals", c), tl, tl, new Vector2(0, -TotalsH), new Vector2(SideW, 0));
            KitHousing.Round(left, "TOTALS");
            won = ServiceRecord.Number(left.transform, "Won", Theme.Success, tl, pad, -96, 110);
            lost = ServiceRecord.Number(left.transform, "Lost", Theme.Danger, tl, pad + 126, -96, 110);
            rate = ServiceRecord.Number(left.transform, "Won overall", Theme.TextPrimary, tr, -pad - 130, -96, 130, TextAnchor.LowerRight);
            rate.fontSize = TS.Heading;
            Kit.Label(left.transform, "Last 10, newest first", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, tl, tr, new Vector2(pad, -134), new Vector2(-pad, -110));
            form = ServiceRecord.FormRow(left.transform);
            Kit.Fill(form.gameObject, tl, tr, new Vector2(pad, -166), new Vector2(-pad, -138));
            totals = KitControls.FactRows(left.transform, 50f);
            Kit.Fill(totals.Root.gameObject, Vector2.zero, tr, new Vector2(pad, 0), new Vector2(-pad, -178));

            float below = TotalsH + gap + HudFrameModel.Top(HousingKind.Housing) - HudFrameModel.Bottom(HousingKind.Housing);   // the band of the panel under it is taller
            favorites = Kit.Place(Kit.Child("Favorites", c), Vector2.zero, tl, Vector2.zero, new Vector2(SideW, -below));
            KitHousing.Round(favorites, "FAVORITES");
            var top = Kit.Place(Kit.Child("Weapon", favorites.transform), new Vector2(0, 0.5f), tr, new Vector2(pad, 0), new Vector2(-pad, 0));
            gunPic = ServiceRecord.Art(top.transform);
            Kit.Fill(gunPic.gameObject, Vector2.zero, new Vector2(0, 1), new Vector2(0, 16), new Vector2(150, -16));
            gunName = Lines(top.transform, "Favorite weapon", out gunCount);
            Kit.Img(Kit.Place(Kit.Child("Line", favorites.transform), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(pad, -1), new Vector2(-pad, 0)), Theme.Divider, false);
            var low = Kit.Place(Kit.Child("Map", favorites.transform), Vector2.zero, new Vector2(1, 0.5f), new Vector2(pad, 0), new Vector2(-pad, 0));
            mapPic = Kit.Picture(low.transform, new Vector2(0, 14), new Vector2(150, -14), Vector2.zero, new Vector2(0, 1));
            mapName = Lines(low.transform, "Most played map", out mapCount);

            // ---------- middle: one line per match (Nick 27 Dec: minimal) ----------
            var mid = Kit.Place(Kit.Child("Matches", c), Vector2.zero, tr, new Vector2(SideW + gap, 0), new Vector2(-SideW - gap, 0));
            KitHousing.Round(mid, "MATCHES");
            rows = new KitList(mid.transform, "Rows", 0f, CreateRow, BindRow);
            Kit.Fill(rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(KitHousing.Pad, KitHousing.Pad), new Vector2(-KitHousing.Pad, -KitHousing.Pad));

            // ---------- right: the highlighted match ----------
            var right = Kit.Place(Kit.Child("Match", c), new Vector2(1, 0), tr, new Vector2(-SideW, 0), Vector2.zero);
            KitHousing.Round(right, "THIS MATCH");
            var r = right.transform;
            picture = Kit.Picture(r, new Vector2(0, -PicH), Vector2.zero, tl, tr);
            Kit.ShowWhole(picture);
            title = Kit.Label(r, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, tl, tr, new Vector2(pad, -PicH - 54), new Vector2(-pad, -PicH - 12));
            about = Kit.Label(r, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, tl, tr, new Vector2(pad, -PicH - 80), new Vector2(-pad, -PicH - 54));
            resultIcon = Icons.Place(r, IconId.Check, tl, new Vector2(pad, -PicH - 92), Tokens.Metrics.IconSize, Theme.Success);
            result = Kit.Label(r, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, tl, tr, new Vector2(pad + Tokens.Metrics.IconSize + Tokens.Space.S, -PicH - 92 - Tokens.Metrics.IconSize), new Vector2(-pad, -PicH - 92));
            KitFitLabel.Attach(title); KitFitLabel.Attach(about);
            facts = KitControls.FactRows(r, 44f);
            Kit.Fill(facts.Root.gameObject, new Vector2(0, 0), tr, new Vector2(pad, 100), new Vector2(-pad, -PicH - 128));
            gunBox = Kit.Place(Kit.Child("Weapon", r), Vector2.zero, new Vector2(1, 0), new Vector2(pad, 12), new Vector2(-pad, 104));
            usedPic = ServiceRecord.Art(gunBox.transform);
            Kit.Fill(usedPic.gameObject, new Vector2(1, 0), Vector2.one, new Vector2(-180, 8), new Vector2(0, -8));
            usedName = Lines(gunBox.transform, "Most used weapon", out usedCount, 0f, 190f);

            empty = Kit.Place(Kit.Child("Empty", Body), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            KitHousing.Round(empty);
            var none = KitControls.EmptyState(empty.transform, EmptyKind.Empty, "No matches yet", "Finish a match and it shows up here.", picture: IconId.Shield);
            Kit.Fill(none, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        // Three lines, centered in the box: what it is, its name, the count.
        static Text Lines(Transform p, string caption, out Text count, float x = 172f, float right = 0f)
        {
            Vector2 a = new Vector2(0, 0.5f), b = new Vector2(1, 0.5f);
            Kit.Label(p, caption, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, a, b, new Vector2(x, 13), new Vector2(-right, 37));
            var n = Kit.Label(p, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, a, b, new Vector2(x, -13), new Vector2(-right, 13));
            count = Kit.Label(p, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, a, b, new Vector2(x, -37), new Vector2(-right, -13));
            KitFitLabel.Attach(n);
            return n;
        }

        public override void OnShown() { mode = null; Reload(0); }

        void Reload(int focus)
        {
            var all = ServiceRecord.Entries;
            modes = ServiceModel.Modes(all);
            if (mode != null && !modes.Contains(mode)) mode = null;
            shown = ServiceModel.Of(all, mode);
            bool any = shown.Count > 0;
            columns.SetActive(any); empty.SetActive(!any);
            var s = ServiceModel.Totals(shown);
            SubText.text = any ? ServiceModel.Since(s, DateTime.Now) : "";
            BuildTabs();
            detail = null;
            if (!any) return;
            won.text = s.Won.ToString(); lost.text = s.Lost.ToString(); rate.text = s.Rate;
            ServiceRecord.Form(form, shown);
            totals.Set(ServiceModel.Facts(s));
            bool gun = s.Weapon.Length > 0;
            KitFitLabel.SetText(gunName, gun ? s.Weapon : "None yet"); gunCount.text = gun ? ServiceModel.Count(s.WeaponKills, "kill") : "";
            ServiceRecord.SetArt(gunPic, ServiceRecord.WeaponArt(s.Weapon));
            KitFitLabel.SetText(mapName, s.MapName); mapCount.text = ServiceModel.Count(s.MapMatches, "match") + ", " + s.MapWon + " won";
            Kit.SetPicture(mapPic, ServiceRecord.MapArt(s.MapScene));
            rows.SetCount(shown.Count);
            int i = Mathf.Clamp(focus, 0, shown.Count - 1);
            rows.Focus(i);
            Show(shown[i]);
        }

        void BuildTabs()
        {
            Kit.Clear(TabRow);
            if (modes.Count == 0) return;
            Kit.Glyph(TabRow, "LB");
            foreach (var m in modes) { var to = m; Kit.Tab(TabRow, m == null ? "ALL" : m.ToUpperInvariant(), m == mode, m == mode ? (Action)null : () => SetMode(to)); }
            Kit.Glyph(TabRow, "RB");
        }
        void SetMode(string m) { mode = m; Reload(0); UpdatePrompts(); }

        public override bool OnTab(int dir)
        {
            if (modes.Count == 0) return false;
            SetMode(modes[(modes.IndexOf(mode) + dir + modes.Count) % modes.Count]);
            return true;
        }

        GameObject CreateRow(RectTransform parent)
        {
            var go = Kit.Child("RF Match", parent);
            go.AddComponent<LayoutElement>().preferredHeight = RowH;
            var b = Kit.MakeCard(go, Theme.Interactive);
            go.GetComponent<KitDepth>().NoLine = true;      // approved picture: no lines in this list
            Icons.Place(go.transform, IconId.Check, new Vector2(0, 0.5f), new Vector2(Tokens.Space.L, 0), Tokens.Metrics.IconSize * 0.75f, Theme.Success).name = "Mark";
            var n = Kit.Label(go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.46f, 1), new Vector2(60, 0), new Vector2(-Tokens.Space.M, 0));
            n.name = "Map"; KitFitLabel.Attach(n);
            var m = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0.46f, 0), new Vector2(0.76f, 1), Vector2.zero, new Vector2(-Tokens.Space.M, 0));
            m.name = "Mode"; KitFitLabel.Attach(m);
            Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.76f, 0), Vector2.one, Vector2.zero, new Vector2(-Tokens.Space.XL, 0)).name = "When";
            b.onClick.AddListener(() => { int i = rows.IndexOf(go); if (i >= 0) Show(shown[i]); });
            go.AddComponent<KitRightClick>().action = () => { int i = rows.IndexOf(go); if (i >= 0) More(shown[i]); };
            return go;
        }

        void BindRow(GameObject go, int i)
        {
            var e = shown[i];
            var mark = go.transform.Find("Mark").GetComponent<Image>();
            mark.sprite = Icons.Get(ServiceRecord.IconOf(e)); mark.color = ServiceRecord.ColorOf(e);
            KitFitLabel.SetText(go.transform.Find("Map").GetComponent<Text>(), e.Map);
            KitFitLabel.SetText(go.transform.Find("Mode").GetComponent<Text>(), e.Mode);
            go.transform.Find("When").GetComponent<Text>().text = ServiceModel.WhenShort(e.When, DateTime.Now);
        }

        void Show(ServiceEntry e)
        {
            detail = e;
            Kit.SetPicture(picture, ServiceRecord.MapArt(e.Scene));
            KitFitLabel.SetText(title, e.Map.ToUpperInvariant());
            KitFitLabel.SetText(about, ServiceModel.About(e, DateTime.Now));
            resultIcon.sprite = Icons.Get(ServiceRecord.IconOf(e)); resultIcon.color = result.color = ServiceRecord.ColorOf(e);
            result.text = AarModel.Phrase(e.Outcome);
            facts.Set(ServiceModel.Facts(e));
            bool gun = e.Weapons.Count > 0;
            gunBox.SetActive(gun);
            if (!gun) return;
            KitFitLabel.SetText(usedName, e.Weapons[0].Key); usedCount.text = ServiceModel.Count(e.Weapons[0].Value, "kill");
            ServiceRecord.SetArt(usedPic, ServiceRecord.WeaponArt(e.Weapons[0].Key));
        }

        ServiceEntry Focused() { int i = rows.IndexOf(MenuNav.CurrentFocus); return i >= 0 && i < shown.Count ? shown[i] : null; }

        public override void Tick()
        {
            if (Kit.Top != this) return;
            var f = Focused();
            if (f != null && f != detail) Show(f);
        }

        // View / right-click: take one match out (a test run), or start over.
        void More(ServiceEntry e)
        {
            if (e == null) return;
            ActionMenu.Show("Service record", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Remove this match...", () => ActionMenu.Show("Remove this match?", e.Map + ", " + ServiceModel.WhenLong(e.When, DateTime.Now) + ". It no longer counts in your totals.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Cancel", null),
                    new KeyValuePair<string, Action>("Remove match", () => { int at = shown.IndexOf(e); string line = ServiceModel.Line(e); Done(ServiceRecord.Keep(x => ServiceModel.Line(x) != line), "Match removed", at); }),
                })),
                new KeyValuePair<string, Action>("Start over...", () => ActionMenu.Show("Remove all matches?", "Your record starts again from zero.", new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Cancel", null),
                    new KeyValuePair<string, Action>("Remove all matches", () => Done(ServiceRecord.Keep(x => false), "Service record cleared", 0)),
                })),
            });
        }

        void Done(bool ok, string text, int focus)
        {
            Toast.Show(ok ? text : "The record could not be changed", 3f);
            Reload(focus);
            PlayTab.Instance.RefreshRecord();
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Back)) More(Focused() ?? detail);
            return false;
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (modes.Count > 0) p.Add(new KeyValuePair<string, string>("LB RB", "Mode"));
            if (shown.Count > 0) p.Add(new KeyValuePair<string, string>("View", "More"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
