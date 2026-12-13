// Rebuilt deploy screen (part of Screens), laid out like the v0.44 wireframe: a solid theme background,
// DEPLOY with mode/map/map list under it, a score pill top right (team scores, one dot per point in its
// owner's colour, time), YOUR LOADOUT on the left (thumbnail rows, large gear taller, grenade and
// binoculars side by side), the BATTLEFIELD map in the centre with themed lettered markers (zoom with
// LT/RT, Q/E or the mouse wheel), DEPLOYMENT POINTS on the right with a selected-location panel, and a
// DEPLOY AT <point> button bottom right. RESPAWN (while alive) is red and asks first.
// Uses the game's own objects and calls (MinimapUi.SelectSpawnPoint, the slot buttons, the Deploy
// button), so team rules and the loadout fixes stay with the game. Text and layout math: SpawnModel.cs.
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using Tac = RavenfieldController.Theme.Tactical;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        internal static ConfigEntry<bool> deployLayout;

        public static void BindDeploy(ConfigFile c)
        {
            deployLayout = c.Bind("Interface", "DeployMapLayout", true, "Deploy screen with a big map, lettered spawn points and a spawn list (needs Rebuilt Screens). Off keeps the game's layout.");
            deployLayout.SettingChanged += (s, e) => RestoreAll();
        }

        class Chip { public GameObject go; public Image bg; public Text text; }
        class SpawnRow
        {
            public SpawnPoint sp; public Button btn; public Image bg; public Text name;
            public List<Chip> chips = new List<Chip>();
            public Transform marker; public Image knob, contest; public Text markerNote; public SpawnFacts facts;
            public Image pillDot; public RectTransform chipRow;
        }
        static readonly List<SpawnRow> rows = new List<SpawnRow>();
        static readonly Dictionary<SpawnPoint, string> letters = new Dictionary<SpawnPoint, string>();
        static Dictionary<SpawnPoint, Button> rowsFor;
        static GameObject listPanel, selPanel, mapPanel, pill;
        static RectTransform listContent, pillDots, selChips, selChips2, spawnCap, listBox;
        static LayoutElement listLE, selLE;
        static Image ring;
        static Font deployFont;
        static bool deployBuilt;
        static readonly RectTransform[] tabViews = new RectTransform[2];
        static float deployRefreshAt;
        static List<RectTransform> slotOrder = new List<RectTransform>();   // the visible slot buttons, top to bottom
        static List<RectTransform> allSlots = new List<RectTransform>();
        static string slotLayoutKey = "";
        static RectTransform loadoutCol, mapCol, loadoutCap, mapCap;
        static float colAspect = -1f;
        static Text pillLeft, pillRight, pillTime, selName, selStatus, selVehCap, zoomText, deployLbl;
        static RawImage zoomLT, zoomRT;
        static readonly List<Chip> selChipList = new List<Chip>(), selChipList2 = new List<Chip>();
        static readonly List<KeyValuePair<string, bool>> vehChips2 = new List<KeyValuePair<string, bool>>();
        static Button deployBtn;
        static GameObject deployKey;
        static Text deployKeyText;
        static Image deployKeyBg;
        static int deployPromptFor = -1;

        // The deploy button's prompt follows the device: Menu glyph on a controller, Enter keycap on keyboard.
        // The label starts after whichever is shown, and the button is sized to fit (R06).
        static void DeployPrompt()
        {
            if (deployBtn == null || deployLbl == null || deployKey == null) return;
            int dev = (int)Glyphs.Device;
            if (dev == deployPromptFor) return;
            deployPromptFor = dev;
            bool kb = Glyphs.Device == PromptDevice.Keyboard;
            deployKey.SetActive(kb);
            float left = kb ? 16 + 60 + 12 : 58;
            var lrt = deployLbl.rectTransform;   // the label itself (its parent is the button)
            lrt.offsetMin = new Vector2(left, lrt.offsetMin.y);
            ((RectTransform)deployBtn.transform).sizeDelta = new Vector2(left + deployLbl.preferredWidth + 32, Tokens.Metrics.PrimaryButtonHeight);
        }
        static bool deployAlive, deployAliveKnown;
        static RawImage loadoutGlyph, spawnGlyph;

        const float Top = 150f, Bottom = 96f, Side = SpawnModel.Margin;   // screen margins (reference pixels, 1080 high)
        const float CapH = 30f, Body = Top + CapH + 10f;                    // column captions, then the columns
        const float MapPad = 12f, LegendH = 34f;   // map frame padding and the legend row, as on the tactical map

        static Sprite flatSprite;
        static Sprite Flat()
        {
            // A named sprite so Skin leaves the image alone (it restyles plain sprite-less panels).
            if (flatSprite == null) { flatSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f)); flatSprite.name = "RF Flat"; }
            return flatSprite;
        }

        // v0.44.2 still showed a blue gradient (Nick's screenshot): the game draws full-screen images in the
        // loadout canvas above our backdrop. Hide every full-screen graphic that isn't ours (restored on exit)
        // and log what was hidden once, so the next screenshot can be checked against the log.
        static void HideGameBackdrops(Canvas cv, LoadoutUi lo)
        {
            var root = (RectTransform)cv.transform;
            Vector2 full = root.rect.size;
            foreach (var g in cv.GetComponentsInChildren<Graphic>(true))
            {
                if (g == null || !g.enabled || Ours(g.transform, cv.transform)) continue;
                if (lo.minimapParent != null && g.transform.IsChildOf(lo.minimapParent)) continue;
                var rt = g.rectTransform;
                Vector3 sc = rt.lossyScale, rs = root.lossyScale;
                float w = rt.rect.width * sc.x / Mathf.Max(1e-5f, rs.x), h = rt.rect.height * sc.y / Mathf.Max(1e-5f, rs.y);
                if (w < full.x * 0.8f || h < full.y * 0.8f) continue;
                SaveBeh(g); g.enabled = false;
                Plugin.Log.LogInfo("[Deploy] hid game backdrop " + PathOf(g.transform, cv.transform) + " (" + g.GetType().Name + ")");
            }
        }

        static bool Ours(Transform t, Transform stop)
        {
            for (; t != null && t != stop; t = t.parent) if (t.name.StartsWith("RF ")) return true;
            return false;
        }

        static string PathOf(Transform t, Transform stop)
        {
            string p = t.name;
            for (t = t.parent; t != null && t != stop; t = t.parent) p = t.name + "/" + p;
            return p;
        }

        internal static Color TeamColorOf(int owner) => Team(owner);

        // Objective letters exactly as the deploy screen shows them (left to right across the minimap),
        // for the HUD bar, which can show before the deploy screen was ever built. null = unknown.
        static Dictionary<SpawnPoint, Button> lettersFrom;
        static int lettersCount;
        static readonly Dictionary<SpawnPoint, string> sharedLetters = new Dictionary<SpawnPoint, string>();
        internal static string LetterOf(SpawnPoint sp)
        {
            var dict = MinimapUi.instance != null ? MinimapUi.instance.minimapSpawnPointButton : null;
            if (dict == null || sp == null) return null;
            if (dict != lettersFrom || dict.Count != lettersCount)
            {
                lettersFrom = dict; lettersCount = dict.Count; sharedLetters.Clear();
                var cam = MinimapCameraPositions(dict);
                var keys = dict.Keys.Where(k => k != null).ToList();
                var ls = SpawnModel.Letters(keys.Select(k => cam[k].x).ToList(), keys.Select(k => cam[k].y).ToList());
                for (int i = 0; i < keys.Count; i++) sharedLetters[keys[i]] = ls[i];
            }
            string l; return sharedLetters.TryGetValue(sp, out l) ? l : null;
        }

        static Color Team(int owner)
        {
            Color builtIn = Color.gray;
            try { if (owner >= 0 && owner < TeamConfig.builtInColors.Count) builtIn = TeamConfig.builtInColors[owner]; } catch { }
            return Tac.TeamColor(owner, ColorScheme.TeamColor(owner), builtIn);
        }

        // Lays out the visible slot buttons in the left column (again whenever the visible set or the column height changes).
        static void LayoutSlots()
        {
            var lo = LoadoutUi.instance;
            if (lo == null || lo.loadoutContainer == null) return;
            float avail = lo.loadoutContainer.rect.height;
            var vis = allSlots.Where(r => r != null && r.gameObject.activeSelf).ToList();
            string key = string.Join(",", vis.Select(r => r.GetInstanceID().ToString()).ToArray()) + "|" + Mathf.RoundToInt(avail);
            if (key == slotLayoutKey) return;
            slotLayoutKey = key;
            slotOrder = vis;
            var kinds = vis.Select(r => r == lo.largeGear2Button ? SpawnModel.Slot.Large : r.name.StartsWith("RF ") ? SpawnModel.Slot.Half : SpawnModel.Slot.Normal).ToList();
            var rects = SpawnModel.SlotLayout(kinds);
            float used = rects.Count > 0 ? rects.Max(r => r.Top + r.Height) : 0f;
            float k = avail > 1f && used > avail ? avail / used : 1f;   // short screens: shrink to fit
            for (int i = 0; i < vis.Count; i++)
            {
                var r = rects[i];
                float gapL = r.X0 > 0f ? SpawnModel.Gap / 2f : 0f, gapR = r.X1 < 1f ? -SpawnModel.Gap / 2f : 0f;
                Stretch(vis[i], new Vector2(r.X0, 1), new Vector2(r.X1, 1), new Vector2(gapL, -(r.Top + r.Height) * k), new Vector2(gapR, -r.Top * k));
            }
            LoadoutDiag.Log("deploy column: " + string.Join(", ", vis.Select(r => r.name).ToArray()));
        }

        static void DeployReset()
        {
            ZoomReset();
            ModeBanner.Hide("deploy", false);
            rows.Clear(); letters.Clear();
            rowsFor = null; listPanel = selPanel = mapPanel = pill = null; listContent = pillDots = selChips = selChips2 = spawnCap = listBox = null; ring = null;
            listLE = selLE = null; selectedNote = null;
            deployBuilt = false; slotOrder.Clear(); allSlots.Clear(); slotLayoutKey = "";
            loadoutCol = mapCol = loadoutCap = mapCap = null; colAspect = -1f;
            pillLeft = pillRight = pillTime = selName = selStatus = selVehCap = zoomText = deployLbl = null;
            zoomLT = zoomRT = null; selChipList.Clear(); selChipList2.Clear();
            deployBtn = null; deployKey = null; deployKeyText = null; deployKeyBg = null; deployPromptFor = -1; deployAliveKnown = false; loadoutGlyph = spawnGlyph = null;
            BriefReset();
        }


        static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }


        // A small label that sizes to its text (inside a HorizontalLayoutGroup): a pill, or plain text.
        static Chip MakeChip(Transform parent, int size)
        {
            var go = Make("Chip", parent, false);
            var bg = go.AddComponent<Image>(); Kit.Round(bg, Kit.Radius.Control); bg.color = Tac.CardSelected; bg.raycastTarget = false;
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(10, 10, 0, 0); hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            var cle = go.AddComponent<LayoutElement>(); cle.minHeight = cle.preferredHeight = size + 14; cle.flexibleHeight = 0;
            var tg = Make("Text", go.transform, false);
            var t = AddText(tg, deployFont, "", size, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleCenter);
            return new Chip { go = go, bg = bg, text = t };
        }

        static RectTransform Row(Transform parent, string name, TextAnchor align, float spacing)
        {
            var go = Make(name, parent, false);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = align; hl.spacing = spacing;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            return (RectTransform)go.transform;
        }

        // items: text + "highlighted" (contested: accent text, no pill). pillColor null = plain muted text (unavailable rows).
        static void SetChips(List<Chip> pool, Transform parent, IList<KeyValuePair<string, bool>> items, int size, Color? pillColor)
        {
            while (pool.Count < items.Count) pool.Add(MakeChip(parent, size));
            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < items.Count;
                if (pool[i].go.activeSelf != on) pool[i].go.SetActive(on);
                if (!on) continue;
                bool hi = items[i].Value;
                pool[i].text.text = items[i].Key;
                pool[i].text.color = hi ? Tac.Warning : pillColor.HasValue ? Tac.TextSecondary : Tac.TextDisabled;
                bool pillOn = pillColor.HasValue && !hi;
                if (pillOn) pool[i].bg.color = pillColor.Value;
                if (pool[i].bg.enabled != pillOn) pool[i].bg.enabled = pillOn;
            }
        }

        // Width of a one-line label in canvas units (the deploy font, normal style).
        static float TextWidth(Font f, int size, string s)
        {
            if (f == null || string.IsNullOrEmpty(s)) return 0f;
            f.RequestCharactersInTexture(s, size, FontStyle.Normal);
            float w = 0f;
            foreach (char ch in s) if (f.GetCharacterInfo(ch, out CharacterInfo ci, size, FontStyle.Normal)) w += ci.advance;
            return w;
        }

        static Image Dot(Transform parent, float size, Color c)
        {
            var go = Make("Dot", parent, false);
            var le = go.AddComponent<LayoutElement>(); le.minWidth = le.preferredWidth = size; le.minHeight = le.preferredHeight = size;
            var img = go.AddComponent<Image>(); img.sprite = Skin.Knob(); img.color = c; img.raycastTarget = false;
            return img;
        }

        // Objective marker: a flat team-coloured disc with a dark letter. Used on the map and in the score pill.
        static Image Marker(Transform parent, float size, string letter, int owner, bool layout)
        {
            var img = layout ? Dot(parent, size, Team(owner)) : null;
            if (img == null)
            {
                var go = new GameObject("RF Knob", typeof(RectTransform));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
                ((RectTransform)go.transform).sizeDelta = new Vector2(size, size);
                img = go.AddComponent<Image>(); img.sprite = Skin.Knob(); img.color = Team(owner); img.raycastTarget = false;
            }
            var lt = Make("Letter", img.transform, false);
            Stretch((RectTransform)lt.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddText(lt, deployFont, letter, Mathf.RoundToInt(size * 0.5f), FontStyle.Bold, Tac.OnColor, TextAnchor.MiddleCenter);
            return img;
        }

        static Text Label(Transform parent, string name, string text, int size, FontStyle style, Color c, TextAnchor align)
        {
            return AddText(Make(name, parent, false), deployFont, text, size, style, c, align);
        }

        static void DeployBuild(Canvas cv, Font font)
        {
            var lo = LoadoutUi.instance;
            if (lo == null || lo.overrideLoadout != null || lo.overrideMinimap != null || MinimapUi.instance == null) return;
            if (lo.loadoutParent == null || lo.minimapParent == null || lo.loadoutContainer == null) return;
            deployFont = font;
            deployBuilt = true;

            // Flat charcoal background: no level, no gradient.
            var back = Make("RF Deploy Backdrop", cv.transform);
            back.transform.SetAsFirstSibling();
            Stretch((RectTransform)back.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var bimg = back.AddComponent<Image>(); bimg.sprite = Flat(); bimg.color = Tac.Screen; bimg.raycastTarget = false;
            HideGameBackdrops(cv, lo);

            // Header: DEPLOY, then the match line in secondary text. No accent bar.
            if (loadoutTitle != null)
            {
                loadoutTitle.text = "DEPLOY"; loadoutTitle.fontSize = TS.Display; loadoutTitle.color = Tac.Text;
                Place(loadoutTitle.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Side, -32), new Vector2(700, 56));
            }
            foreach (var h in header) if (h != null && h.name == "RF Loadout Accent") { var im = h.GetComponent<Image>(); if (im != null) im.enabled = false; }
            if (loadoutSub != null)
            {
                loadoutSub.text = ""; loadoutSub.fontSize = TS.Body; loadoutSub.color = Tac.TextSecondary;
                Place(loadoutSub.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Side, -90), new Vector2(1100, 28));
            }

            // Match status, top right: EAGLE 312  (A)(B)(C)(D)(E)  288 RAVEN   12:40
            pill = Make("RF Deploy Score", cv.transform);
            header.Add(pill);
            var prt = Place(pill, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-Side, -34), new Vector2(0, 62));
            AddImage(pill, Tac.Panel, true);
            var phl = pill.AddComponent<HorizontalLayoutGroup>();
            phl.padding = new RectOffset(24, 24, 11, 11); phl.spacing = 16;   // spec spacing scale (24 / 16) phl.childAlignment = TextAnchor.MiddleCenter;
            phl.childControlWidth = phl.childControlHeight = true; phl.childForceExpandWidth = phl.childForceExpandHeight = false;
            pill.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            pillLeft = Label(pill.transform, "Left", "", TS.ItemTitle, FontStyle.Bold, Team(0), TextAnchor.MiddleLeft);
            pillDots = Row(pill.transform, "Points", TextAnchor.MiddleCenter, 8);
            pillRight = Label(pill.transform, "Right", "", TS.ItemTitle, FontStyle.Bold, Team(1), TextAnchor.MiddleLeft);
            pillTime = Label(pill.transform, "Time", "", TS.Body, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleLeft);
            prt.sizeDelta = new Vector2(prt.sizeDelta.x, 62);

            // The game's DEPLOYMENT / BATTLE PLAN tabs: kept (click, LB/RB), moved into the header and restyled flat.
            if (lo.tacticsButton != null && lo.deployButton != null)
            {
                var tabs = new[] { lo.deployButton.transform as RectTransform, lo.tacticsButton.transform as RectTransform };
                for (int i = 0; i < 2; i++)
                {
                    var t = tabs[i];
                    if (t == null) continue;
                    SaveParent(t); SaveRt(t);
                    t.SetParent(cv.transform, false);
                    Place(t.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(i == 0 ? 1 : 0, 1), new Vector2(i == 0 ? -4 : 4, -36), new Vector2(200, 44));
                    // Standard tab pattern (Kit.Tab, spec 6.2): no card, TextSecondary label, selected = TextPrimary
                    // on InteractiveSelected with the Accent underline. The game drops the buttons' targetGraphic and
                    // dims the inactive tab with CrossFadeAlpha; TabsTick sets the look, the patch cancels the dimming.
                    var ti = t.GetComponent<Image>();
                    if (ti != null) { SaveGfx(ti); Kit.Round(ti, Kit.Radius.Control); ti.color = Theme.Clear; ti.raycastTarget = true; }
                    foreach (var tt in t.GetComponentsInChildren<Text>(true)) { SaveText(tt); tt.fontSize = TS.ItemTitle; tt.fontStyle = FontStyle.Bold; tt.color = Theme.TextSecondary; tt.resizeTextForBestFit = false; }
                    var u = Make("RF Tab Underline", t);
                    Stretch((RectTransform)u.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 0), new Vector2(-16, 4));
                    AddImage(u, Kit.CurrentMark, false);   // UX-01: current tab = neutral mark
                    tabViews[i] = t;
                    header.Add(t.gameObject);
                }
            }

            // Left: loadout column.
            SaveRt(lo.loadoutParent);
            loadoutCol = lo.loadoutParent;
            SaveRt(lo.loadoutContainer);
            var lfit = lo.loadoutContainer.GetComponent<AspectRatioFitter>();
            if (lfit != null) { SaveBeh(lfit); lfit.enabled = false; }
            Stretch(lo.loadoutContainer, Vector2.zero, Vector2.one, new Vector2(Side, Bottom), new Vector2(-12, -Body));
            // All of the game's slot buttons, including the ones hidden right now: picking large gear swaps
            // gear 4 + 5 for one big button (and back), so the column is laid out again whenever that changes.
            allSlots = new[] { lo.primaryButton, lo.secondaryButton, lo.gear1Button, lo.gear2Button, lo.gear3Button, lo.largeGear2Button }
                .Where(r => r != null).ToList();
            // The mod's own grenade and binoculars slots, styled like a gear slot.
            var template = lo.gear1Button != null ? lo.gear1Button : allSlots.LastOrDefault();
            allSlots.AddRange(ExtraSlots.MakeButtons(template, created));
            foreach (var slot in allSlots) StyleSlot(slot, slot == lo.largeGear2Button, slot.name.StartsWith("RF "));
            slotLayoutKey = "";

            // Centre: the map on a panel, as big as fits, with a legend.
            mapPanel = Make("RF Map Panel", lo.minimapParent.parent);
            mapPanel.transform.SetSiblingIndex(lo.minimapParent.GetSiblingIndex());
            AddImage(mapPanel, Tac.Panel, true);
            var legend = Row(mapPanel.transform, "Legend", TextAnchor.MiddleRight, 6);
            // Above the frame, right-aligned (like the tactical map), so the frame padding stays uniform.
            legend.anchorMin = legend.anchorMax = new Vector2(1, 1); legend.pivot = new Vector2(1, 0);
            legend.anchoredPosition = new Vector2(0, 6); legend.sizeDelta = new Vector2(0, 22);
            legend.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var kv in new[] { new KeyValuePair<int, string>(0, TeamName(0)), new KeyValuePair<int, string>(-1, "Neutral"), new KeyValuePair<int, string>(1, TeamName(1)) })
            {
                Dot(legend, 9, Team(kv.Key));
                Label(legend, "Label", kv.Value + "  ", TS.SmallStatus - 1, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleLeft);
            }
            SaveRt(lo.minimapParent);
            mapCol = lo.minimapParent;
            foreach (Transform ch in lo.minimapParent)
            {
                var f = ch.GetComponent<AspectRatioFitter>();
                if (f == null) continue;
                SaveFit(f); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = 1f;
            }

            // Column captions: YOUR LOADOUT [X], BATTLEFIELD [LT][RT] Zoom, DEPLOYMENT POINTS [Y].
            loadoutCap = Caption(lo.minimapParent.parent, "YOUR LOADOUT", out loadoutGlyph);
            // Loadout presets (v0.50): View on the pad, M on the keyboard, or click the LOADOUT PRESETS card at the
            // bottom of the loadout column (moved there in v0.62.0, Nick 2026-12-08).
            BuildPresetsButton(lo.minimapParent.parent, font);
            mapCap = Caption(lo.minimapParent.parent, "BATTLEFIELD", out var noGlyph);
            if (noGlyph != null) Object.Destroy(noGlyph.gameObject);
            spawnCap = Caption(lo.minimapParent.parent, "DEPLOYMENT POINTS", out spawnGlyph);
            var zt = Make("Zoom", mapCap, false);
            Place(zt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(200, 26));
            zoomText = AddText(zt, font, "Zoom", TS.SectionLabel, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleRight);
            var zr = Make("RT", mapCap, false);
            Place(zr, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-50, 0), new Vector2(24, 26));
            zoomRT = zr.AddComponent<RawImage>(); zoomRT.raycastTarget = false;
            var zl = Make("LT", mapCap, false);
            Place(zl, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-78, 0), new Vector2(24, 26));
            zoomLT = zl.AddComponent<RawImage>(); zoomLT.raycastTarget = false;

            // Right: the deployment point list (only as tall as its rows) and the selected-location panel right under it.
            listPanel = Make("RF Spawn List", lo.minimapParent.parent);
            var col = listPanel.AddComponent<VerticalLayoutGroup>();
            col.spacing = 12; col.childAlignment = TextAnchor.UpperCenter;
            col.childControlWidth = col.childControlHeight = true; col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            var box = Make("List", listPanel.transform, false);
            listBox = (RectTransform)box.transform;
            listLE = box.AddComponent<LayoutElement>();
            var vp = Make("Viewport", box.transform, false);
            var vrt = (RectTransform)vp.transform;
            Stretch(vrt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vp.AddComponent<RectMask2D>();
            var vimg = vp.AddComponent<Image>(); vimg.sprite = Flat(); vimg.color = Theme.RaycastOnly; // catches the scroll wheel
            var content = Make("Content", vp.transform, false);
            listContent = (RectTransform)content.transform;
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1); listContent.pivot = new Vector2(0.5f, 1);
            listContent.anchoredPosition = Vector2.zero; listContent.sizeDelta = Vector2.zero;
            var vl = content.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 8; vl.padding = new RectOffset(2, 2, 2, 2);
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = box.AddComponent<ScrollRect>();
            sr.viewport = vrt; sr.content = listContent; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;

            selPanel = Make("Selected", listPanel.transform, false);
            selLE = selPanel.AddComponent<LayoutElement>();
            AddImage(selPanel, Tac.Panel, true);
            System.Func<string, float, float, int, FontStyle, Color, Text> line = (name, top, h, size, style, c) =>
            {
                var g = Make(name, selPanel.transform, false);
                Stretch((RectTransform)g.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -(top + h)), new Vector2(-18, -top));
                return AddText(g, font, "", size, style, c, TextAnchor.MiddleLeft);
            };
            line("Caption", 14, 20, TS.SectionLabel - 2, FontStyle.Bold, Tac.TextSecondary).text = "SELECTED LOCATION";
            selName = line("Name", 38, 32, TS.ItemTitle + 2, FontStyle.Bold, Tac.Text);
            selStatus = line("Status", 72, 22, TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary);
            selVehCap = line("VehCaption", 104, 20, TS.SectionLabel - 2, FontStyle.Bold, Tac.TextSecondary);
            selVehCap.text = "VEHICLES WAITING";
            selChips = Row(selPanel.transform, "Vehicles", TextAnchor.MiddleLeft, 6);
            Stretch(selChips, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -162), new Vector2(-18, -130));
            // Second line for long vehicle lists (they wrap instead of running past the panel).
            selChips2 = Row(selPanel.transform, "Vehicles2", TextAnchor.MiddleLeft, 6);
            Stretch(selChips2, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -200), new Vector2(-18, -168));
            BuildBriefing(font);   // Spec Ops briefing (v0.62.0): shown in place of the list in Spec Ops only

            // Deploy button, bottom right, sized to its label: [Menu glyph] DEPLOY AT B. (LoadoutUi.deployButton is
            // the DEPLOYMENT tab; the real button is "Deploy Button".) The game's own label is hidden for ours.
            var deploy = FindDeep(cv.transform, "Deploy Button") as RectTransform;
            if (deploy != null)
            {
                deployBtn = deploy.GetComponent<Button>();
                SaveParent(deploy); SaveRt(deploy);
                deploy.SetParent(cv.transform, false);
                Place(deploy.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-Side, 20), new Vector2(260, Tokens.Metrics.PrimaryButtonHeight));
                if (deployBtn != null && deployBtn.targetGraphic is Image di) { SaveGfx(di); Kit.Round(di, Kit.Radius.Control); di.color = Color.white; }
                if (lo.deployText != null) { SaveText(lo.deployText); lo.deployText.enabled = false; }
                var g = deploy.Find("RF Start Glyph") as RectTransform;
                if (g != null) Place(g.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(Tokens.Metrics.GlyphVisibleHeight, Tokens.Metrics.GlyphVisibleHeight));
                var dl = Make("RF Deploy Label", deploy);
                Stretch((RectTransform)dl.transform, Vector2.zero, Vector2.one, new Vector2(58, 0), new Vector2(-20, 0));
                deployLbl = AddText(dl, font, "DEPLOY", TS.Body, FontStyle.Bold, Tac.OnColor, TextAnchor.MiddleLeft);
                // Keyboard prompt on the button: an "Enter" keycap in place of the Menu glyph.
                deployKey = Make("RF Deploy Key", deploy);
                Place(deployKey, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(60, Tokens.Metrics.GlyphVisibleHeight));
                deployKeyBg = AddImage(deployKey, Theme.Alpha(Theme.OnAccent, 0.16f), true);
                var kt = Make("Text", deployKey.transform, false);
                Stretch((RectTransform)kt.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                deployKeyText = AddText(kt, font, PromptModel.KeyboardLabel("Start"), Tokens.TypeScale.SmallStatus - 1, FontStyle.Bold, Tac.OnColor, TextAnchor.MiddleCenter);
                deployKey.SetActive(false);
            }
            colAspect = -1f;
            ApplyColumns();
            deployRefreshAt = 0f;
            DeployTick();
        }

        static string TeamName(int t)
        {
            try { var n = GameManager.instance.GetTeamName(t); if (!string.IsNullOrEmpty(n)) return n; } catch { }
            return t == 0 ? "Eagle" : "Raven";
        }

        // Slot button as a compact card: thumbnail box on the left, slot label above the item name.
        static void StyleSlot(RectTransform slot, bool large, bool half)
        {
            SaveRt(slot);
            float tw = half ? 64f : 112f;
            var thumb = Make("RF Thumb", slot, true);
            thumb.transform.SetAsFirstSibling();
            Stretch((RectTransform)thumb.transform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(10, 10), new Vector2(10 + tw, -10));
            AddImage(thumb, Tac.Thumb, true);
            var img = slot.Find("Image") as RectTransform;
            if (img != null)
            {
                SaveRt(img);
                Stretch(img, new Vector2(0, 0), new Vector2(0, 1), new Vector2(16, 14), new Vector2(4 + tw, -14));
                var im = img.GetComponent<Image>(); if (im != null) im.preserveAspect = true;
            }
            float tx = 10 + tw + 14;
            var cap = slot.Find("RF Caption") as RectTransform;
            var ct = cap != null ? cap.GetComponent<Text>() : null;
            if (ct != null)
            {
                Stretch(cap, new Vector2(0, large ? 0.58f : 0.5f), new Vector2(1, 1), new Vector2(tx, 1), new Vector2(-10, large ? -18 : -10));
                ct.alignment = TextAnchor.LowerLeft; ct.fontSize = TS.SectionLabel - 2; ct.fontStyle = FontStyle.Bold; ct.color = Tac.TextSecondary;
                ct.text = ct.text.Replace("   ", " ");
                if (large) ct.text = "LARGE GEAR 4 + 5";
            }
            var txt = slot.Find("Text") as RectTransform;
            var t = txt != null ? txt.GetComponent<Text>() : null;
            if (t != null)
            {
                SaveRt(txt); SaveText(t);
                // Large card: the name gets its own band (0.3 to 0.58, ~33 px at 1080p). At 0.3 to 0.5 the band was ~21 px,
                // shorter than one ItemTitle line, so Truncate drew nothing (v0.61.4).
                Stretch(txt, new Vector2(0, large ? 0.3f : 0f), new Vector2(1, large ? 0.58f : 0.5f), new Vector2(tx, large ? 0 : 6), new Vector2(-10, -3));
                t.alignment = TextAnchor.UpperLeft; t.resizeTextForBestFit = false; t.fontSize = half ? TS.Body : TS.ItemTitle; t.fontStyle = FontStyle.Bold;
                t.color = Tac.Text; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = large ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;
            }
            if (large)
            {
                var sub = Make("RF Large Note", slot);
                Stretch((RectTransform)sub.transform, new Vector2(0, 0), new Vector2(1, 0.3f), new Vector2(tx, 10), new Vector2(-10, 0));
                AddText(sub, deployFont, "Takes both gear slots", TS.SmallStatus - 1, FontStyle.Normal, Tac.TextSecondary, TextAnchor.LowerLeft);
                var ol = slot.gameObject.AddComponent<Outline>(); added.Add(ol);
                ol.effectColor = Tac.Thumb; ol.effectDistance = new Vector2(1, -1);
            }
            SlotColors(slot);
        }

        // Card colours on the game's slot buttons (re-applied, in case the menu skin styles them later).
        static void SlotColors(RectTransform slot)
        {
            var sel = slot != null ? slot.GetComponent<Selectable>() : null;
            if (sel == null || sel.colors.normalColor == Tac.Card) return;
            SaveSel(sel);
            if (sel.targetGraphic is Image im) { SaveGfx(im); Kit.Round(im, Kit.Radius.Control); im.color = Color.white; }
            var cb = sel.colors;
            cb.normalColor = Tac.Card; cb.highlightedColor = Tac.CardSelected; cb.selectedColor = Tac.CardSelected;
            cb.pressedColor = Tac.Thumb; cb.disabledColor = Tac.CardUnavailable; cb.colorMultiplier = 1f; cb.fadeDuration = 0.08f;
            sel.colors = cb;
        }

        // A column caption (small, uppercase, secondary) with an optional button glyph at its right end.
        static RectTransform Caption(Transform parent, string text, out RawImage glyph)
        {
            var go = Make("RF Caption " + text, parent);
            var rt = (RectTransform)go.transform;
            AddText(go, deployFont, text, TS.SectionLabel, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleLeft);
            var g = Make("Glyph", go.transform, false);
            Place(g, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(26, 26));
            glyph = g.AddComponent<RawImage>(); glyph.raycastTarget = false;
            return rt;
        }

        // Columns follow the screen shape: 25% / 48% / 27% of the content width, with gutters.
        static void ApplyColumns()
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            if (Mathf.Abs(aspect - colAspect) < 0.01f) return;
            colAspect = aspect;
            SpawnModel.Columns(aspect, out float l, out float r);
            const float g = 12f;   // half gutter
            if (loadoutCol != null) Stretch(loadoutCol, new Vector2(0, 0), new Vector2(l, 1), Vector2.zero, new Vector2(-g + 12, 0));
            if (mapPanel != null) Stretch((RectTransform)mapPanel.transform, new Vector2(l, 0), new Vector2(r, 1), new Vector2(g, Bottom), new Vector2(-g, -Body));
            // The map's area: the column minus the legend row on top and the frame padding (v0.61.3); FitMapFrame
            // then hugs the square map with MapPad on every side.
            if (mapCol != null) Stretch(mapCol, new Vector2(l, 0), new Vector2(r, 1), new Vector2(g + MapPad, Bottom + MapPad), new Vector2(-g - MapPad, -(Body + LegendH + MapPad)));
            if (listPanel != null) Stretch((RectTransform)listPanel.transform, new Vector2(r, 0), new Vector2(1, 1), new Vector2(g, Bottom), new Vector2(-Side, -Body));
            if (loadoutCap != null) Stretch(loadoutCap, new Vector2(0, 1), new Vector2(l, 1), new Vector2(Side, -(Top + CapH)), new Vector2(-g, -Top));
            if (mapCap != null) Stretch(mapCap, new Vector2(l, 1), new Vector2(r, 1), new Vector2(g, -(Top + CapH)), new Vector2(-g, -Top));
            if (spawnCap != null) Stretch(spawnCap, new Vector2(r, 1), new Vector2(1, 1), new Vector2(g, -(Top + CapH)), new Vector2(-Side, -Top));
            PlacePresetsButton(l, g);
            slotLayoutKey = "";
        }

        // Map frame = the square minimap (FitInParent in mapCol, centred) + MapPad on every side.
        static void FitMapFrame()
        {
            if (mapPanel == null || mapCol == null) return;
            var pr = mapPanel.transform.parent as RectTransform;
            if (pr == null) return;
            var cr = mapCol.rect;
            float side = Mathf.Max(0f, Mathf.Min(cr.width, cr.height)) + 2f * MapPad;
            Vector2 centre = (Vector2)mapCol.localPosition + cr.center;
            var rt = (RectTransform)mapPanel.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(side, side);
            rt.anchoredPosition = centre - pr.rect.center;
        }

        // Deployment / Battle Plan tab look from the game's state (tactics panel open = Battle Plan selected).
        internal static void TabsTick()
        {
            if (!deployBuilt || BattlePlanUi.instance == null || BattlePlanUi.instance.tacticsPanel == null) return;
            bool plan = BattlePlanUi.instance.tacticsPanel.gameObject.activeSelf;
            for (int i = 0; i < 2; i++)
            {
                var t = tabViews[i];
                if (t == null) continue;
                bool on = (i == 1) == plan;
                var img = t.GetComponent<Image>();
                if (img != null) img.color = on ? Theme.InteractiveSelected : Theme.Clear;
                foreach (var tt in t.GetComponentsInChildren<Text>(true)) tt.color = on ? Theme.TextPrimary : Theme.TextSecondary;
                var u = t.Find("RF Tab Underline");
                if (u != null) { var ui = u.GetComponent<Image>(); if (ui != null) ui.enabled = on; }
            }
        }

        // Cancels the game's tab dimming (CrossFadeAlpha 0.3) on the restyled tabs.
        internal static void UndimTabs()
        {
            if (!deployBuilt) return;
            foreach (var t in tabViews)
                if (t != null) foreach (var g in t.GetComponentsInChildren<Graphic>(true)) g.CrossFadeAlpha(1f, 0f, true);
            TabsTick();
        }

        static void DeployTick()
        {
            TabsTick();
            if (!deployBuilt || MinimapUi.instance == null || LoadoutUi.instance == null) return;
            var lo = LoadoutUi.instance;
            bool open = LoadoutUi.IsOpen();
            // The game mode's score banner draws over everything: hide it while this screen is up.
            ModeBanner.Hide("deploy", open);

            // Keyboard: Enter deploys (the controller's Start; UiRules maps Start to Enter everywhere).
            if (open && !pickerOpen && !Kit.AnyOpen && deployBtn != null && deployBtn.interactable && deployBtn.gameObject.activeInHierarchy
                && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen())
                && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                deployBtn.onClick.Invoke();
            DeployPrompt();

            // Hidden while a weapon picker is up (the game hides the map then).
            bool mapShown = lo.minimapContainer == null || lo.minimapContainer.localScale.x > 0.5f;
            bool show = mapShown && !pickerOpen;
            if (listPanel != null && listPanel.activeSelf != show) listPanel.SetActive(show);
            if (mapCap != null && mapCap.gameObject.activeSelf != show) mapCap.gameObject.SetActive(show);
            if (spawnCap != null && spawnCap.gameObject.activeSelf != show) spawnCap.gameObject.SetActive(show);
            if (mapPanel != null && mapPanel.activeSelf != show) mapPanel.SetActive(show);
            if (loadoutCap != null && loadoutCap.gameObject.activeSelf != !pickerOpen) loadoutCap.gameObject.SetActive(!pickerOpen);
            ApplyColumns();
            FitMapFrame();
            BriefTick(show && open);
            UpdateDeployButton();

            var dict = MinimapUi.instance.minimapSpawnPointButton;
            if (dict == null) return;
            ExtraSlots.UpdateButtons();
            LayoutSlots();
            if (rowsFor != dict || rows.Count != dict.Count) BuildRows(dict);
            ZoomTick(show && open, dict);
            if (Time.unscaledTime < deployRefreshAt) { UpdateSelection(dict); return; }
            deployRefreshAt = Time.unscaledTime + 0.25f;

            foreach (var s in allSlots) SlotColors(s);
            bool pad = UiInput.UsingPad;
            if (loadoutGlyph != null) { loadoutGlyph.texture = pad ? Glyphs.Get("X") : null; loadoutGlyph.enabled = loadoutGlyph.texture != null; }
            if (spawnGlyph != null) { spawnGlyph.texture = pad ? Glyphs.Get("Y") : null; spawnGlyph.enabled = spawnGlyph.texture != null; }
            if (zoomLT != null) { zoomLT.texture = pad ? Glyphs.Get("LT") : null; zoomLT.enabled = zoomLT.texture != null; }
            if (zoomRT != null) { zoomRT.texture = pad ? Glyphs.Get("RT") : null; zoomRT.enabled = zoomRT.texture != null; }
            if (zoomText != null) zoomText.text = pad ? "Zoom" : "Q / E   Zoom";

            var pf = ReadFacts();
            if (loadoutSub != null) loadoutSub.text = SpawnModel.Subtitle(pf);
            if (pillLeft != null)
            {
                pillLeft.text = SpawnModel.PillLeft(pf); pillLeft.color = Team(0);
                pillRight.text = SpawnModel.PillRight(pf); pillRight.color = Team(1);
                pillTime.text = PauseModel.Time(pf.Seconds) ?? "";
            }

            int team = GameManager.PlayerTeam();
            bool canPick = MinimapUi.instance.playerCanSelectSpawnPoint;
            foreach (var r in rows)
            {
                if (r.sp == null) continue;
                bool active = r.sp.isActiveAndEnabled;
                if (r.btn.gameObject.activeSelf != active) r.btn.gameObject.SetActive(active);
                if (r.pillDot != null && r.pillDot.gameObject.activeSelf != active) r.pillDot.gameObject.SetActive(active);
                r.facts = Facts(r.sp, team);
                bool can = SpawnModel.CanDeploy(r.facts);
                r.btn.interactable = canPick && can;
                // The game's map marker too (it only refreshes on its own events and ignores our restrictions),
                // so an unavailable point is never a focus target on the map either.
                if (r.marker != null) { var mk = r.marker.GetComponent<Button>(); if (mk != null && mk.interactable != r.btn.interactable) mk.interactable = r.btn.interactable; }
                if (r.knob != null) r.knob.color = Team(r.sp.owner);
                if (r.pillDot != null) r.pillDot.color = Team(r.sp.owner);
                if (r.contest != null && r.contest.enabled != r.facts.Contested) r.contest.enabled = r.facts.Contested;
                SetChips(r.chips, r.chipRow, SpawnModel.RowChips(r.facts), TS.SmallStatus - 1, can ? (Color?)Tac.CardSelected : null);
            }

            // The list is only as tall as its rows (scrolls past what fits); the selected panel sits right under it.
            if (listLE != null && listPanel != null)
            {
                float avail = ((RectTransform)listPanel.transform).rect.height - (selLE != null ? selLE.preferredHeight : 0f) - 12f;
                float want = LayoutUtility.GetPreferredHeight(listContent);
                listLE.preferredHeight = Mathf.Max(60f, Mathf.Min(want, avail));
            }
            UpdateSelection(dict);
        }

        // DEPLOY (dead) is the accent; RESPAWN (alive: it kills you first) is red and asks first.
        static void UpdateDeployButton()
        {
            var a = LocalPlayer.actor;
            bool alive = a != null && !a.dead;
            if (deployAliveKnown && alive == deployAlive) return;
            deployAliveKnown = true; deployAlive = alive;
            if (deployBtn != null)
            {
                // Alive, the button respawns you (losing this life): a neutral button with a Danger label
                // (spec 6.1), not a red fill. Otherwise the one Accent primary action.
                var cb = deployBtn.colors;
                if (alive)
                {
                    cb.normalColor = Theme.InteractiveSelected;
                    cb.highlightedColor = cb.selectedColor = Theme.Thumbnail;
                    cb.pressedColor = Theme.Interactive;
                }
                else
                {
                    cb.normalColor = cb.highlightedColor = cb.selectedColor = Tac.Accent;
                    cb.pressedColor = Color.Lerp(Tac.Accent, Theme.OnAccent, 0.15f);
                }
                cb.colorMultiplier = 1f;
                deployBtn.colors = cb;
                if (deployLbl != null) deployLbl.color = alive ? Theme.Danger : Tac.OnColor;
                if (deployKeyText != null) deployKeyText.color = alive ? Theme.TextPrimary : Tac.OnColor;
                if (deployKeyBg != null) deployKeyBg.color = alive ? Theme.Thumbnail : Theme.Alpha(Theme.OnAccent, 0.16f);
            }
        }

        internal static bool DeployConfirmRespawn => deployBuilt;

        static SpawnFacts Facts(SpawnPoint sp, int team)
        {
            var f = new SpawnFacts { Name = sp.shortName, Owner = sp.owner, PlayerTeam = team };
            try { if (sp.owner >= 0) f.OwnerName = GameManager.instance.gameInfo.team[sp.owner].teamName; } catch { }
            f.Contested = sp is CapturePoint cp && cp.isContested;
            try { f.FrontLine = sp.IsFrontLine(); } catch { }
            if (sp.vehicleSpawners != null)
                foreach (var vs in sp.vehicleSpawners)
                    if (vs != null && vs.lastSpawnedVehicle != null && !vs.lastSpawnedVehicle.dead && !vs.lastSpawnedVehicleHasBeenUsed)
                        f.Vehicles.Add(vs.typeToSpawn.ToString());
            return f;
        }

        // The spawn point under the highlight (a list row or a map marker), if any.
        static SpawnPoint Focused(Dictionary<SpawnPoint, Button> dict)
        {
            var f = MenuNav.CurrentFocus;
            if (f == null) return null;
            foreach (var r in rows) if (r.btn != null && r.btn.gameObject == f) return r.sp;
            foreach (var kv in dict) if (kv.Value != null && kv.Value.gameObject == f) return kv.Key;
            return null;
        }

        static Text selectedNote;
        static readonly List<KeyValuePair<string, bool>> vehChips = new List<KeyValuePair<string, bool>>();
        static void UpdateSelection(Dictionary<SpawnPoint, Button> dict)
        {
            var sel = Target();
            var foc = Focused(dict);
            foreach (var r in rows)
            {
                bool on = r.sp == sel;
                bool can = r.btn.interactable;
                // Selected (the point you'd deploy at): green fill, outline and check (spec 6.1.1). Focused only:
                // InteractiveSelected. Both: green fill + check, MenuNav's Accent ring.
                Color off = r.sp == foc && can ? Tac.CardSelected : can ? Tac.Card : Tac.CardUnavailable;
                Selection.Mark(r.btn.gameObject, on, off, new Vector2(0, 0.5f), new Vector2(14, 0));   // check before the letter
                Color nc = can || on ? Tac.Text : Tac.TextDisabled;
                if (r.name.color != nc) r.name.color = nc;
                if (on) foreach (var c in r.chips) if (c.bg.enabled) c.bg.color = Tac.Thumb;
                // Markers keep their size on screen while the map is zoomed; contested ones pulse softly.
                // Spec Ops: flags are hidden on the map (nobody deploys at them there; v0.62.0 briefing).
                if (r.marker != null) { float m = SpecOpsDeploy ? 0f : 1f / Mathf.Max(1f, zoomCur); r.marker.localScale = new Vector3(m, m, 1f); }
                if (r.markerNote != null)
                {
                    // Only contested points get a note; the orange ring already marks the selected one.
                    string note = r.facts != null && r.facts.Contested ? "Contested" : "";
                    if (r.markerNote.text != note) r.markerNote.text = note;
                }
            }
            if (ring != null)
            {
                if (sel != null && dict.TryGetValue(sel, out var b) && b != null && b.gameObject.activeInHierarchy)
                {
                    if (ring.transform.parent != b.transform) { ring.transform.SetParent(b.transform, false); ring.transform.SetAsLastSibling(); }
                    if (!ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
                }
                else if (ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
            }
            if (deployLbl != null)
            {
                string lbl = SpecOpsDeploy ? (CoopInsert.Active ? CoopInsertModel.DeployLabel(CoopInsert.Facts()) : BriefingModel.DeployLabel(deployAlive)) : SpawnModel.Label(sel != null && letters.TryGetValue(sel, out var l) ? l : null, deployAlive);
                if (deployLbl.text != lbl) { deployLbl.text = lbl; deployPromptFor = -1; }
            }

            // Selected-location panel: always the point you'd deploy at. Moving the highlight doesn't change
            // it (focus is not selection); only choosing a point (A / click) does.
            if (selName == null) return;
            var shown = sel;
            var row = shown != null ? rows.FirstOrDefault(r => r.sp == shown) : null;
            vehChips.Clear();
            if (row == null || row.facts == null)
            {
                // Spec Ops has no deployment points: the squad inserts at the mode's insertion point (arrow blip).
                bool specOps = GameModeBase.activeGameMode is SpecOpsMode;
                selName.text = specOps ? "Insertion point" : "No deployment point";
                selStatus.text = specOps ? "Your squad inserts at the arrow on the map" : "";
                selStatus.color = Tac.TextSecondary;
            }
            else
            {
                selName.text = letters[shown] + "  ·  " + SpawnModel.TitleCase(shown.shortName);
                selStatus.text = SpawnModel.Status(row.facts);
                selStatus.color = row.facts.Contested ? Tac.Warning : Tac.TextSecondary;
                foreach (var v in SpawnModel.VehicleGroups(row.facts.Vehicles)) vehChips.Add(new KeyValuePair<string, bool>(v, false));
            }
            bool anyVeh = vehChips.Count > 0;
            if (selVehCap.gameObject.activeSelf != anyVeh) selVehCap.gameObject.SetActive(anyVeh);
            // Wrap: chip width = text + its 10 + 10 padding; anything past the first line goes on the second.
            int csz = TS.SmallStatus - 1;
            var widths = vehChips.Select(v => TextWidth(deployFont, csz, v.Key) + 20f).ToList();
            var lines = SpawnModel.ChipLines(widths, selChips.rect.width, 6f);
            vehChips2.Clear();
            for (int i = vehChips.Count - 1; i >= 0; i--)
                if (lines[i] > 0) { if (lines[i] == 1) vehChips2.Insert(0, vehChips[i]); vehChips.RemoveAt(i); }
            SetChips(selChipList, selChips, vehChips, csz, Tac.Card);
            SetChips(selChipList2, selChips2, vehChips2, csz, Tac.Card);
            if (selLE != null) selLE.preferredHeight = !anyVeh ? 112f : vehChips2.Count > 0 ? 216f : 178f;
        }

        // The spawn point the player will deploy at: the chosen one, else the game's default (a front-line point of ours).
        static SpawnPoint Target()
        {
            var mm = MinimapUi.instance;
            if (mm.selectedSpawnPoint != null && mm.selectedSpawnPoint.owner == GameManager.PlayerTeam()) return mm.selectedSpawnPoint;
            if (ActorManager.instance == null || ActorManager.instance.spawnPoints == null) return null;
            foreach (var sp in ActorManager.instance.spawnPoints)
                if (sp != null && sp.owner == GameManager.PlayerTeam() && sp.IsFrontLine()) return sp;
            return null;
        }

        static void BuildRows(Dictionary<SpawnPoint, Button> dict)
        {
            rowsFor = dict;
            foreach (var r in rows)
            {
                if (r.btn != null) Object.Destroy(r.btn.gameObject);
                if (r.pillDot != null) Object.Destroy(r.pillDot.gameObject);
                if (r.knob != null) Object.Destroy(r.knob.gameObject);
                if (r.contest != null) Object.Destroy(r.contest.gameObject);
                if (r.markerNote != null) Object.Destroy(r.markerNote.gameObject);
            }
            rows.Clear(); letters.Clear();
            if (listContent == null) return;

            // Letters left to right across the map (ties: top first).
            var cam = MinimapCameraPositions(dict);
            var keys = dict.Keys.Where(k => k != null).ToList();
            var ls = SpawnModel.Letters(keys.Select(k => cam[k].x).ToList(), keys.Select(k => cam[k].y).ToList());
            for (int i = 0; i < keys.Count; i++) letters[keys[i]] = ls[i];
            var ordered = keys.OrderBy(k => letters[k].Length).ThenBy(k => letters[k]).ToList();

            foreach (var sp in ordered)
            {
                // List row: "B · Farm" on the left, small status pills on the right.
                var go = Make("RF Spawn " + letters[sp], listContent, false);
                var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = Tokens.Metrics.SettingsRowHeight;   // spec: deployment rows 58 to 64
                var bg = go.AddComponent<Image>(); Kit.Round(bg, Kit.Radius.Control); bg.color = Tac.Card;
                var btn = go.AddComponent<Button>(); btn.targetGraphic = bg;
                var cb = btn.colors;
                cb.normalColor = Color.white; cb.selectedColor = Color.white; cb.highlightedColor = Color.white;   // hover/focus = InteractiveSelected, set each tick
                cb.pressedColor = Color.white; cb.disabledColor = Color.white; cb.colorMultiplier = 1f; btn.colors = cb;
                var target = sp;
                btn.onClick.AddListener(() => { if (MinimapUi.instance != null && MinimapUi.instance.playerCanSelectSpawnPoint && target.owner == GameManager.PlayerTeam()) MinimapUi.SelectSpawnPoint(target); });

                var nameGo = Make("Name", go.transform, false);
                // Names start after the check's place (14 + check + 10) so they don't move when a row is selected.
                Stretch((RectTransform)nameGo.transform, new Vector2(0, 0), new Vector2(0.62f, 1), new Vector2(24 + Tokens.Metrics.CheckIndicator, 0), new Vector2(0, 0));
                var name = AddText(nameGo, deployFont, "<b>" + letters[sp] + "</b>  ·  " + SpawnModel.TitleCase(sp.shortName), TS.Body, FontStyle.Normal, Tac.Text, TextAnchor.MiddleLeft);
                name.supportRichText = true; name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Truncate;
                var chipRow = Row(go.transform, "Chips", TextAnchor.MiddleRight, 6);
                Stretch(chipRow, new Vector2(0.38f, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-12, 0));
                var row = new SpawnRow { sp = sp, btn = btn, bg = bg, name = name, chipRow = chipRow };
                rows.Add(row);

                // Match status pill: one marker per point, in letter order.
                if (pillDots != null) row.pillDot = Marker(pillDots, 32, letters[sp], sp.owner, true);

                // Map marker: the game's sprite is made invisible (it still takes the clicks) and our flat
                // marker is drawn on it, with a soft ring when contested and a note beside it.
                var mb = dict[sp];
                if (mb != null)
                {
                    row.marker = mb.transform;
                    if (!scaled.Contains(mb.transform)) scaled.Add(mb.transform);
                    if (mb.image != null) { SaveGfx(mb.image); mb.image.color = Theme.Clear; }
                    var cg = new GameObject("RF Contested", typeof(RectTransform));
                    cg.transform.SetParent(mb.transform, false);
                    ((RectTransform)cg.transform).sizeDelta = new Vector2(Tokens.Metrics.MapMarkerDiameter + 16, Tokens.Metrics.MapMarkerDiameter + 16);
                    row.contest = cg.AddComponent<Image>(); row.contest.sprite = Skin.Knob(); row.contest.color = Theme.Alpha(Tac.Warning, 0.35f);
                    row.contest.raycastTarget = false; row.contest.enabled = false;
                    row.knob = Marker(mb.transform, Tokens.Metrics.MapMarkerDiameter, letters[sp], sp.owner, false);
                    var note = new GameObject("RF Note", typeof(RectTransform));
                    note.transform.SetParent(mb.transform, false);
                    var nrt = (RectTransform)note.transform;
                    nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f); nrt.pivot = new Vector2(0, 0.5f);
                    nrt.anchoredPosition = new Vector2(Tokens.Metrics.MapMarkerDiameter / 2 + 8, 0); nrt.sizeDelta = new Vector2(140, 22);
                    row.markerNote = AddText(note, deployFont, "", TS.SmallStatus - 1, FontStyle.Normal, Tac.Text, TextAnchor.MiddleLeft);
                    note.AddComponent<Shadow>().effectColor = Theme.Shadow();
                }
            }

            // Confirmed deployment point on the map (spec 6.1.1): the marker keeps its ownership colour and gets a
            // small green check badge at its top right. Focus is MenuNav's Accent ring around the marker.
            var rg = new GameObject("RF Selected Badge", typeof(RectTransform));
            created.Add(rg);
            ring = rg.AddComponent<Image>(); ring.sprite = Skin.Knob(); ring.color = Theme.Surface; ring.raycastTarget = false;
            float bd = Tokens.Metrics.CheckIndicator + 4, off = Tokens.Metrics.MapMarkerDiameter / 2f - 4f;
            var brt = (RectTransform)rg.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f); brt.sizeDelta = new Vector2(bd, bd); brt.anchoredPosition = new Vector2(off, off);
            var ck = new GameObject("Check", typeof(RectTransform));
            ck.transform.SetParent(rg.transform, false);
            ((RectTransform)ck.transform).sizeDelta = new Vector2(bd - 6, bd - 6);
            var cki = ck.AddComponent<Image>(); cki.sprite = Skin.Check(); cki.color = Theme.SelectedOutline; cki.raycastTarget = false;
            rg.SetActive(false);
        }

        static Dictionary<SpawnPoint, Vector2> MinimapCameraPositions(Dictionary<SpawnPoint, Button> dict)
        {
            var d = new Dictionary<SpawnPoint, Vector2>();
            foreach (var kv in dict)
            {
                if (kv.Key == null) continue;
                var rt = kv.Value != null ? kv.Value.transform as RectTransform : null;
                d[kv.Key] = rt != null ? rt.anchorMin : new Vector2(kv.Key.transform.position.x, kv.Key.transform.position.z);
            }
            return d;
        }

        // ---------- map zoom ----------
        // The minimap image is scaled around its pivot and shifted so the highlighted (or chosen) point
        // sits in the middle; a RectMask2D on its loadout parent clips it. Always undone before the game
        // moves the minimap back to the in-game corner (DeployPatches) or when the screen closes.
        static float zoom = 1f, zoomCur = 1f;
        static Vector2 focusCur = new Vector2(0.5f, 0.5f), zoomBase;
        static RectTransform zoomed;
        static bool prevLT, prevRT, zoomLogged;

        static void ZoomTick(bool open, Dictionary<SpawnPoint, Button> dict)
        {
            var mm = MinimapUi.instance;
            var map = mm.minimap != null ? mm.minimap.rectTransform : null;
            if (map == null || !open || map.parent != mm.loadoutParent) { if (zoomed != null || zoom != 1f) ZoomReset(); prevLT = prevRT = false; return; }

            var pad = Plugin.Pad;
            bool lt = pad != null && pad.LTHeld, rt = pad != null && pad.RTHeld;
            int dir = 0;
            if (rt && !prevRT) dir = 1;
            if (lt && !prevLT) dir = -1;
            prevLT = lt; prevRT = rt;
            if (InputScope.DeployOwnsInput)   // not while paused or under a Reloaded screen (v0.61.1)
            {
                if (Input.GetKeyDown(KeyCode.E)) dir = 1;
                if (Input.GetKeyDown(KeyCode.Q)) dir = -1;
                float wheel = Input.mouseScrollDelta.y;
                if (wheel != 0f && RectTransformUtility.RectangleContainsScreenPoint(map, Input.mousePosition, null)) dir = wheel > 0f ? 1 : -1;
            }
            else dir = 0;
            if (dir != 0) zoom = SpawnModel.ZoomStep(zoom, dir);

            if (zoomed == null)
            {
                if (zoom <= 1f) return;
                zoomed = map; zoomBase = map.anchoredPosition;
                var parent = (RectTransform)map.parent;
                if (parent.GetComponent<RectMask2D>() == null) added.Add(parent.gameObject.AddComponent<RectMask2D>());
                if (!zoomLogged)
                {
                    zoomLogged = true;
                    Plugin.Log.LogInfo("[Deploy] map zoom: minimap rect " + map.rect + " pivot " + map.pivot + " anchors " + map.anchorMin + "-" + map.anchorMax
                        + ", clipped by " + parent.name + " " + parent.rect + " (in " + (parent.parent != null ? parent.parent.name : "-") + ")");
                }
            }

            Vector2 p = focusCur;
            var sp = Focused(dict) ?? Target();
            if (sp != null && dict.TryGetValue(sp, out var b) && b != null)
            {
                var brt = (RectTransform)b.transform;
                p = (brt.anchorMin + brt.anchorMax) * 0.5f;
            }
            float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            zoomCur = Mathf.Lerp(zoomCur, zoom, k);
            if (Mathf.Abs(zoomCur - zoom) < 0.002f) zoomCur = zoom;
            focusCur = Vector2.Lerp(focusCur, p, k);
            var shift = new Vector2(SpawnModel.Shift(focusCur.x, zoomCur, map.pivot.x), SpawnModel.Shift(focusCur.y, zoomCur, map.pivot.y));
            map.localScale = new Vector3(zoomCur, zoomCur, 1f);
            map.anchoredPosition = zoomBase + Vector2.Scale(shift, map.rect.size);
            if (zoom <= 1f && zoomCur <= 1f) ZoomReset();
        }

        internal static void ZoomReset()
        {
            if (zoomed != null) { zoomed.localScale = Vector3.one; zoomed.anchoredPosition = zoomBase; }
            zoomed = null; zoom = zoomCur = 1f; focusCur = new Vector2(0.5f, 0.5f);
            foreach (var r in rows) if (r.marker != null) r.marker.localScale = Vector3.one;
        }

        // Controller shortcuts on the deploy screen (X = loadout, Y = spawn list).
        public static GameObject DeployLoadoutFocus() => deployBuilt && slotOrder.Count > 0 && slotOrder[0] != null ? slotOrder[0].gameObject : null;
        public static GameObject DeploySpawnFocus()
        {
            if (!deployBuilt) return null;
            if (SpecOpsDeploy) return BriefFocus();
            var sel = MinimapUi.instance != null ? Target() : null;
            foreach (var r in rows) if (r.sp == sel && r.btn.interactable) return r.btn.gameObject;
            foreach (var r in rows) if (r.btn != null && r.btn.interactable && r.btn.gameObject.activeInHierarchy) return r.btn.gameObject;
            return null;
        }
        public static float FooterLeft => Side;
        public static bool DeployActive => deployBuilt && listPanel != null && listPanel.activeInHierarchy;
    }

    // RESPAWN (while alive) kills the player first, so it asks; the minimap zoom is undone before the
    // game moves the minimap to the in-game corner or the strategy screen.
    [HarmonyLib.HarmonyPatch]
    internal static class DeployPatches
    {
        static bool confirmed;

        // The game writes the item name into the slot's first Text in hierarchy order. On the large gear 4 + 5
        // button that is the (hidden) slot number, so the name never showed. Write it into "Text" ourselves.
        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.ShowDeploymentTab))]
        [HarmonyLib.HarmonyPostfix]
        static void DeployTab() => Screens.UndimTabs();

        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.ShowTacticsTab))]
        [HarmonyLib.HarmonyPostfix]
        static void PlanTab() => Screens.UndimTabs();

        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), "UpdateLoadoutButton")]
        [HarmonyLib.HarmonyPostfix]
        static void SlotName(RectTransform button, WeaponManager.WeaponEntry entry)
        {
            var t = button != null ? button.Find("Text")?.GetComponent<Text>() : null;
            if (t != null) t.text = entry != null ? entry.name : "Nothing";
        }

        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.OnDeployClick))]
        [HarmonyLib.HarmonyPrefix]
        static bool Deploy(LoadoutUi __instance)
        {
            if (DeployTour.Refuse("deploy")) return false;   // UX-04 B0: the capture tour never deploys
            // COOP-04a: the first deploy waits for the other player's level (RavenM holds it); say so instead of nothing.
            if (CoopLoad.Blocking) { Toast.Show(CoopLoadWait.Heading(CoopBridge.IsHost, CoopBridge.PeerName), 3f); return false; }
            if (confirmed || !Screens.DeployConfirmRespawn) return true;
            var a = LocalPlayer.actor;
            if (a == null || a.dead) return true;
            var items = new List<KeyValuePair<string, System.Action>>
            {
                new KeyValuePair<string, System.Action>("Keep playing", null),
                new KeyValuePair<string, System.Action>("Respawn (lose this life)", () =>
                {
                    confirmed = true;
                    try { __instance.OnDeployClick(); } finally { confirmed = false; }
                }),
            };
            ActionMenu.Show("Respawn now?", items);
            return false;
        }

        // UX-04 journey counts: the deploy click that went through, and each confirmed spawn choice.
        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.OnDeployClick))]
        [HarmonyLib.HarmonyPostfix]
        static void Deployed()
        {
            var sp = MinimapUi.instance != null ? MinimapUi.instance.selectedSpawnPoint : null;
            UxJourney.Note("DEPLOY", "deploy screen" + (sp != null ? " at " + (Screens.LetterOf(sp) ?? sp.shortName) : " at default"));
        }

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.SelectSpawnPoint))]
        [HarmonyLib.HarmonyPostfix]
        static void Chosen(SpawnPoint __0) { if (__0 != null) UxJourney.Note("SPAWN", Screens.LetterOf(__0) ?? __0.shortName); }

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.PinToIngameScreen))]
        [HarmonyLib.HarmonyPrefix]
        static void ToIngame() => Screens.ZoomReset();

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.PinToStrategyScreen))]
        [HarmonyLib.HarmonyPrefix]
        static void ToStrategy() => Screens.ZoomReset();
    }
}
