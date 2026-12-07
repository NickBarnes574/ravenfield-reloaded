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
            public SpawnPoint sp; public Button btn; public Image bg, dot; public Outline outline; public Text name;
            public List<Chip> chips = new List<Chip>();
            public Transform marker; public Image knob, contest; public SpawnFacts facts;
            public Image pillDot; public RectTransform chipRow;
        }
        static readonly List<SpawnRow> rows = new List<SpawnRow>();
        static readonly Dictionary<SpawnPoint, string> letters = new Dictionary<SpawnPoint, string>();
        static Dictionary<SpawnPoint, Button> rowsFor;
        static GameObject listPanel, selPanel, mapPanel, pill;
        static RectTransform listContent, pillDots, selChips;
        static Image ring;
        static Font deployFont;
        static bool deployBuilt;
        static float deployRefreshAt;
        static List<RectTransform> slotOrder = new List<RectTransform>();   // the visible slot buttons, top to bottom
        static List<RectTransform> allSlots = new List<RectTransform>();
        static string slotLayoutKey = "";
        static RectTransform loadoutCol, mapCol, loadoutCap, mapCap;
        static float colAspect = -1f;
        static Text pillLeft, pillRight, pillTime, selName, selStatus, selVehCap, zoomText, deployLbl;
        static RawImage zoomLT, zoomRT;
        static readonly List<Chip> selChipList = new List<Chip>();
        static Button deployBtn;
        static bool deployAlive, deployAliveKnown;
        static RawImage loadoutGlyph, spawnGlyph;
        static Canvas hiddenModeCanvas;

        const float Top = 150f, Bottom = 100f, Side = 48f;   // screen margins (reference pixels)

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
            if (hiddenModeCanvas != null) { hiddenModeCanvas.enabled = true; hiddenModeCanvas = null; }
            rows.Clear(); letters.Clear();
            rowsFor = null; listPanel = selPanel = mapPanel = pill = null; listContent = pillDots = selChips = null; ring = null;
            deployBuilt = false; slotOrder.Clear(); allSlots.Clear(); slotLayoutKey = "";
            loadoutCol = mapCol = loadoutCap = mapCap = null; colAspect = -1f;
            pillLeft = pillRight = pillTime = selName = selStatus = selVehCap = zoomText = deployLbl = null;
            zoomLT = zoomRT = null; selChipList.Clear();
            deployBtn = null; deployAliveKnown = false; loadoutGlyph = spawnGlyph = null;
        }

        static Sprite ringSprite;
        static Sprite Ring()
        {
            if (ringSprite != null) return ringSprite;
            const int n = 64; float c = (n - 1) / 2f;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(3.2f - Mathf.Abs(d - 27f))));
                }
            t.Apply();
            ringSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return ringSprite;
        }

        static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offMin; rt.offsetMax = offMax;
        }

        static Color Team(int owner) => ColorScheme.TeamColor(owner);

        // A rounded label that sizes to its text (for use inside a HorizontalLayoutGroup).
        static Chip MakeChip(Transform parent, int size)
        {
            var go = Make("Chip", parent, false);
            var bg = go.AddComponent<Image>(); bg.sprite = Skin.Round(); bg.type = Image.Type.Sliced; bg.color = Theme.InteractiveHi; bg.raycastTarget = false;
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(9, 9, 3, 3); hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var tg = Make("Text", go.transform, false);
            var t = AddText(tg, deployFont, "", size, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter);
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

        static void SetChips(List<Chip> pool, Transform parent, IList<KeyValuePair<string, bool>> items, int size)
        {
            while (pool.Count < items.Count) pool.Add(MakeChip(parent, size));
            for (int i = 0; i < pool.Count; i++)
            {
                bool on = i < items.Count;
                if (pool[i].go.activeSelf != on) pool[i].go.SetActive(on);
                if (!on) continue;
                pool[i].text.text = items[i].Key;
                pool[i].text.color = items[i].Value ? Skin.Accent : Theme.TextSecondary;
                pool[i].bg.color = items[i].Value ? Theme.Alpha(Skin.Accent, 0.16f) : Theme.InteractiveHi;
            }
        }

        static Image Dot(Transform parent, float size, Color c)
        {
            var go = Make("Dot", parent, false);
            var le = go.AddComponent<LayoutElement>(); le.minWidth = le.preferredWidth = size; le.minHeight = le.preferredHeight = size;
            var img = go.AddComponent<Image>(); img.sprite = Skin.Knob(); img.color = c; img.raycastTarget = false;
            return img;
        }

        static void DeployBuild(Canvas cv, Font font)
        {
            var lo = LoadoutUi.instance;
            if (lo == null || lo.overrideLoadout != null || lo.overrideMinimap != null || MinimapUi.instance == null) return;
            if (lo.loadoutParent == null || lo.minimapParent == null || lo.loadoutContainer == null) return;
            deployFont = font;
            deployBuilt = true;

            // Solid theme background: the level behind the screen only added noise.
            var back = Make("RF Deploy Backdrop", cv.transform);
            back.transform.SetAsFirstSibling();
            Stretch((RectTransform)back.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddImage(back, Theme.Background, false);

            // Header: DEPLOY, the match line under it, no accent bar.
            if (loadoutTitle != null)
            {
                loadoutTitle.text = "DEPLOY"; loadoutTitle.fontSize = 44;
                Place(loadoutTitle.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Side, -36), new Vector2(700, 56));
            }
            foreach (var h in header) if (h != null && h.name == "RF Loadout Accent") { var im = h.GetComponent<Image>(); if (im != null) im.enabled = false; }
            if (loadoutSub != null)
            {
                loadoutSub.text = "";
                Place(loadoutSub.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Side, -92), new Vector2(1100, 30));
            }

            // Score pill, top right: EAGLE 312  (A)(B)(C)(D)(E)  288 RAVEN   12:40
            pill = Make("RF Deploy Score", cv.transform);
            header.Add(pill);
            var prt = Place(pill, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-Side, -40), new Vector2(0, 52));
            AddImage(pill, Theme.Surface, true);
            var phl = pill.AddComponent<HorizontalLayoutGroup>();
            phl.padding = new RectOffset(20, 20, 10, 10); phl.spacing = 14; phl.childAlignment = TextAnchor.MiddleCenter;
            phl.childControlWidth = phl.childControlHeight = true; phl.childForceExpandWidth = phl.childForceExpandHeight = false;
            pill.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            pillLeft = AddText(Make("Left", pill.transform, false), font, "", 19, FontStyle.Bold, Team(0), TextAnchor.MiddleLeft);
            pillDots = Row(pill.transform, "Points", TextAnchor.MiddleCenter, 6);
            pillRight = AddText(Make("Right", pill.transform, false), font, "", 19, FontStyle.Bold, Team(1), TextAnchor.MiddleLeft);
            pillTime = AddText(Make("Time", pill.transform, false), font, "", 18, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            prt.sizeDelta = new Vector2(prt.sizeDelta.x, 52);

            // The game's BATTLE PLAN / DEPLOYMENT tabs: kept (LB/RB still switch), moved into the header.
            if (lo.tacticsButton != null && lo.deployButton != null)
            {
                var tabs = new[] { lo.deployButton.transform as RectTransform, lo.tacticsButton.transform as RectTransform };
                for (int i = 0; i < 2; i++)
                {
                    var t = tabs[i];
                    if (t == null) continue;
                    SaveParent(t); SaveRt(t);
                    t.SetParent(cv.transform, false);
                    Place(t.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(i == 0 ? 1 : 0, 1), new Vector2(i == 0 ? -4 : 4, -44), new Vector2(200, 40));
                    header.Add(t.gameObject);
                }
                LoadoutDiag.Log("deploy tabs moved from " + (tabs[0] != null ? tabs[0].name : "-"));
            }

            // Left: loadout column.
            SaveRt(lo.loadoutParent);
            loadoutCol = lo.loadoutParent;
            SaveRt(lo.loadoutContainer);
            var lfit = lo.loadoutContainer.GetComponent<AspectRatioFitter>();
            if (lfit != null) { SaveBeh(lfit); lfit.enabled = false; }
            Stretch(lo.loadoutContainer, Vector2.zero, Vector2.one, new Vector2(Side, Bottom), new Vector2(-12, -(Top + 40)));
            // All of the game's slot buttons, including the ones hidden right now: picking large gear swaps
            // gear 4 + 5 for one big button (and back), so the column is laid out again whenever that changes.
            allSlots = new[] { lo.primaryButton, lo.secondaryButton, lo.gear1Button, lo.gear2Button, lo.gear3Button, lo.largeGear2Button }
                .Where(r => r != null).ToList();
            // The mod's own grenade and binoculars slots, styled like a gear slot.
            var template = lo.gear1Button != null ? lo.gear1Button : allSlots.LastOrDefault();
            allSlots.AddRange(ExtraSlots.MakeButtons(template, created));
            foreach (var slot in allSlots) StyleSlot(slot);
            var bigCap = lo.largeGear2Button != null ? lo.largeGear2Button.Find("RF Caption")?.GetComponent<Text>() : null;
            if (bigCap != null) bigCap.text = "LARGE GEAR 4 + 5";
            slotLayoutKey = "";

            // Centre: the map on a panel, as big as fits.
            mapPanel = Make("RF Map Panel", lo.minimapParent.parent);
            mapPanel.transform.SetSiblingIndex(lo.minimapParent.GetSiblingIndex());
            AddImage(mapPanel, Theme.Surface, true);
            var legend = Row(mapPanel.transform, "Legend", TextAnchor.MiddleRight, 6);
            legend.anchorMin = legend.anchorMax = legend.pivot = new Vector2(1, 0);
            legend.anchoredPosition = new Vector2(-14, 8); legend.sizeDelta = new Vector2(0, 24);
            legend.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            foreach (var kv in new[] { new KeyValuePair<int, string>(0, TeamName(0)), new KeyValuePair<int, string>(-1, "Neutral"), new KeyValuePair<int, string>(1, TeamName(1)) })
            {
                Dot(legend, 10, Team(kv.Key));
                AddText(Make("Label", legend, false), font, kv.Value + "   ", 14, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            }
            SaveRt(lo.minimapParent);
            mapCol = lo.minimapParent;
            foreach (Transform ch in lo.minimapParent)
            {
                var f = ch.GetComponent<AspectRatioFitter>();
                if (f == null) continue;
                SaveFit(f); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = 1f;
            }

            // Column captions: YOUR LOADOUT [X], BATTLEFIELD with the zoom hint on the right.
            loadoutCap = Caption(lo.minimapParent.parent, "YOUR LOADOUT", out loadoutGlyph);
            mapCap = Caption(lo.minimapParent.parent, "BATTLEFIELD", out var noGlyph);
            if (noGlyph != null) Object.Destroy(noGlyph.gameObject);
            var zt = Make("Zoom", mapCap, false);
            Place(zt, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(160, 28));
            zoomText = AddText(zt, font, "Zoom", 15, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);
            var zr = Make("RT", mapCap, false);
            Place(zr, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-50, 0), new Vector2(28, 28));
            zoomRT = zr.AddComponent<RawImage>(); zoomRT.raycastTarget = false;
            var zl = Make("LT", mapCap, false);
            Place(zl, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-82, 0), new Vector2(28, 28));
            zoomLT = zl.AddComponent<RawImage>(); zoomLT.raycastTarget = false;

            // Right: deployment point list, then the selected-location panel.
            listPanel = Make("RF Spawn List", lo.minimapParent.parent);
            var head = Make("Header", listPanel.transform, false);
            Place(head, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(-20, 0), new Vector2(-40, 34));
            AddText(head, font, "DEPLOYMENT POINTS", 18, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            var hg = Make("Glyph", listPanel.transform, false);
            Place(hg, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -3), new Vector2(28, 28));
            spawnGlyph = hg.AddComponent<RawImage>(); spawnGlyph.raycastTarget = false;
            var vp = Make("Viewport", listPanel.transform, false);
            var vrt = (RectTransform)vp.transform;
            Stretch(vrt, Vector2.zero, Vector2.one, new Vector2(0, 200), new Vector2(0, -40));
            vp.AddComponent<RectMask2D>();
            var vimg = vp.AddComponent<Image>(); vimg.color = new Color(0, 0, 0, 0.001f); // catches the scroll wheel
            var content = Make("Content", vp.transform, false);
            listContent = (RectTransform)content.transform;
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1); listContent.pivot = new Vector2(0.5f, 1);
            listContent.anchoredPosition = Vector2.zero; listContent.sizeDelta = Vector2.zero;
            var vl = content.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 8; vl.padding = new RectOffset(2, 2, 2, 2);
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = listPanel.AddComponent<ScrollRect>();
            sr.viewport = vrt; sr.content = listContent; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;

            selPanel = Make("Selected", listPanel.transform, false);
            Stretch((RectTransform)selPanel.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 186));
            AddImage(selPanel, Theme.Surface, true);
            System.Func<string, float, float, int, FontStyle, Color, Text> line = (name, top, h, size, style, c) =>
            {
                var g = Make(name, selPanel.transform, false);
                Stretch((RectTransform)g.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -(top + h)), new Vector2(-18, -top));
                return AddText(g, font, "", size, style, c, TextAnchor.MiddleLeft);
            };
            line("Caption", 14, 20, 14, FontStyle.Bold, Theme.TextSecondary).text = "SELECTED LOCATION";
            selName = line("Name", 38, 34, 24, FontStyle.Bold, Theme.Text);
            selStatus = line("Status", 74, 24, 16, FontStyle.Normal, Theme.TextSecondary);
            selVehCap = line("VehCaption", 106, 20, 14, FontStyle.Bold, Theme.TextSecondary);
            selVehCap.text = "VEHICLES WAITING";
            selChips = Row(selPanel.transform, "Vehicles", TextAnchor.MiddleLeft, 6);
            Stretch(selChips, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -164), new Vector2(-18, -132));

            // Deploy button, bottom right: Start glyph + DEPLOY AT B · FARM (our label; the game's is hidden).
            // (LoadoutUi.deployButton is the DEPLOYMENT tab; the real button is "Deploy Button".)
            var deploy = FindDeep(cv.transform, "Deploy Button") as RectTransform;
            if (deploy != null)
            {
                deployBtn = deploy.GetComponent<Button>();
                SaveParent(deploy); SaveRt(deploy);
                deploy.SetParent(cv.transform, false);
                Place(deploy.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-Side, 22), new Vector2(460, 64));
                if (lo.deployText != null) { SaveText(lo.deployText); lo.deployText.enabled = false; }
                var dl = Make("RF Deploy Label", deploy);
                Stretch((RectTransform)dl.transform, Vector2.zero, Vector2.one, new Vector2(66, 0), new Vector2(-18, 0));
                deployLbl = AddText(dl, font, "DEPLOY", 22, FontStyle.Bold, Theme.OnAccent, TextAnchor.MiddleLeft);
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

        // Slot button as a wireframe row: thumbnail box on the left, caption and weapon name on the right.
        static void StyleSlot(RectTransform slot)
        {
            SaveRt(slot);
            var thumb = Make("RF Thumb", slot, true);
            thumb.transform.SetAsFirstSibling();
            Stretch((RectTransform)thumb.transform, new Vector2(0, 0), new Vector2(0.36f, 1), new Vector2(10, 10), new Vector2(-4, -10));
            AddImage(thumb, Theme.Alpha(Theme.Background, 0.7f), true);
            var img = slot.Find("Image") as RectTransform;
            if (img != null)
            {
                SaveRt(img);
                Stretch(img, new Vector2(0, 0), new Vector2(0.36f, 1), new Vector2(18, 16), new Vector2(-12, -16));
                var im = img.GetComponent<Image>(); if (im != null) im.preserveAspect = true;
            }
            var cap = slot.Find("RF Caption") as RectTransform;
            var ct = cap != null ? cap.GetComponent<Text>() : null;
            if (ct != null)
            {
                Stretch(cap, new Vector2(0.36f, 0.5f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-10, -10));
                ct.alignment = TextAnchor.LowerLeft; ct.fontSize = 14; ct.color = Theme.TextSecondary;
            }
            var txt = slot.Find("Text") as RectTransform;
            var t = txt != null ? txt.GetComponent<Text>() : null;
            if (t != null)
            {
                SaveRt(txt); SaveText(t);
                Stretch(txt, new Vector2(0.36f, 0), new Vector2(1, 0.5f), new Vector2(14, 8), new Vector2(-10, -2));
                t.alignment = TextAnchor.UpperLeft; t.resizeTextForBestFit = false; t.fontSize = 20; t.fontStyle = FontStyle.Bold;
                t.color = Theme.Text; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            }
        }

        // A column caption with an optional button glyph at its right end.
        static RectTransform Caption(Transform parent, string text, out RawImage glyph)
        {
            var go = Make("RF Caption " + text, parent);
            var rt = (RectTransform)go.transform;
            AddText(go, deployFont, text, 18, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            var g = Make("Glyph", go.transform, false);
            Place(g, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(28, 28));
            glyph = g.AddComponent<RawImage>(); glyph.raycastTarget = false;
            return rt;
        }

        // Column edges follow the screen shape (16:9, 16:10, 21:9...); applied again when it changes.
        static void ApplyColumns()
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            if (Mathf.Abs(aspect - colAspect) < 0.01f) return;
            colAspect = aspect;
            SpawnModel.Columns(aspect, out float l, out float r);
            const float capTop = Top, capH = 30f, body = Top + 40f;
            if (loadoutCol != null) Stretch(loadoutCol, new Vector2(0, 0), new Vector2(l, 1), Vector2.zero, Vector2.zero);
            if (mapCol != null) Stretch(mapCol, new Vector2(l, 0), new Vector2(r, 1), new Vector2(36, Bottom + 40), new Vector2(-36, -(body + 12)));
            if (mapPanel != null) Stretch((RectTransform)mapPanel.transform, new Vector2(l, 0), new Vector2(r, 1), new Vector2(24, Bottom), new Vector2(-24, -body));
            if (listPanel != null) Stretch((RectTransform)listPanel.transform, new Vector2(r, 0), new Vector2(1, 1), new Vector2(12, Bottom), new Vector2(-Side, -capTop));
            if (loadoutCap != null) Stretch(loadoutCap, new Vector2(0, 1), new Vector2(l, 1), new Vector2(Side, -(capTop + capH)), new Vector2(-12, -capTop));
            if (mapCap != null) Stretch(mapCap, new Vector2(l, 1), new Vector2(r, 1), new Vector2(24, -(capTop + capH)), new Vector2(-24, -capTop));
            slotLayoutKey = "";
        }

        static void DeployTick()
        {
            if (!deployBuilt || MinimapUi.instance == null || LoadoutUi.instance == null) return;
            var lo = LoadoutUi.instance;
            bool open = LoadoutUi.IsOpen();
            // The game mode's score banner draws over everything: hide it while this screen is up.
            var mc = GameModeBase.activeGameMode != null ? GameModeBase.activeGameMode.canvas : null;
            if (open && mc != null && mc.enabled) { mc.enabled = false; hiddenModeCanvas = mc; }
            else if (!open && hiddenModeCanvas != null) { hiddenModeCanvas.enabled = true; hiddenModeCanvas = null; }

            // Hidden while a weapon picker is up (the game hides the map then).
            bool mapShown = lo.minimapContainer == null || lo.minimapContainer.localScale.x > 0.5f;
            bool show = mapShown && !pickerOpen;
            if (listPanel != null && listPanel.activeSelf != show) listPanel.SetActive(show);
            if (mapCap != null && mapCap.gameObject.activeSelf != show) mapCap.gameObject.SetActive(show);
            if (mapPanel != null && mapPanel.activeSelf != show) mapPanel.SetActive(show);
            if (loadoutCap != null && loadoutCap.gameObject.activeSelf != !pickerOpen) loadoutCap.gameObject.SetActive(!pickerOpen);
            ApplyColumns();
            UpdateDeployButton();

            var dict = MinimapUi.instance.minimapSpawnPointButton;
            if (dict == null) return;
            ExtraSlots.UpdateButtons();
            LayoutSlots();
            if (rowsFor != dict || rows.Count != dict.Count) BuildRows(dict);
            ZoomTick(show && open, dict);
            if (Time.unscaledTime < deployRefreshAt) { UpdateSelection(dict); return; }
            deployRefreshAt = Time.unscaledTime + 0.25f;

            bool pad = UiInput.UsingPad;
            if (loadoutGlyph != null) { loadoutGlyph.texture = pad ? Glyphs.Get("X") : null; loadoutGlyph.enabled = loadoutGlyph.texture != null; }
            if (spawnGlyph != null) { spawnGlyph.texture = pad ? Glyphs.Get("Y") : null; spawnGlyph.enabled = spawnGlyph.texture != null; }
            if (zoomLT != null) { zoomLT.texture = pad ? Glyphs.Get("LT") : null; zoomLT.enabled = zoomLT.texture != null; }
            if (zoomRT != null) { zoomRT.texture = pad ? Glyphs.Get("RT") : null; zoomRT.enabled = zoomRT.texture != null; }
            if (zoomText != null) zoomText.text = pad ? "Zoom" : "Q / E or wheel   Zoom";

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
                r.dot.color = Team(r.sp.owner);
                if (r.knob != null) r.knob.color = Team(r.sp.owner);
                if (r.pillDot != null) r.pillDot.color = Team(r.sp.owner);
                if (r.contest != null && r.contest.enabled != r.facts.Contested) r.contest.enabled = r.facts.Contested;
                SetChips(r.chips, r.chipRow, SpawnModel.RowChips(r.facts), 14);
            }
            UpdateSelection(dict);
        }

        // DEPLOY (dead) stays accent; RESPAWN (alive: it kills you first) turns red and asks first.
        static void UpdateDeployButton()
        {
            var a = LocalPlayer.actor;
            bool alive = a != null && !a.dead;
            if (deployAliveKnown && alive == deployAlive) return;
            deployAliveKnown = true; deployAlive = alive;
            if (deployBtn != null)
            {
                var c = alive ? Theme.Destructive : Skin.Accent;
                var cb = deployBtn.colors;
                cb.normalColor = c;
                cb.highlightedColor = Color.Lerp(c, Color.white, 0.25f);
                cb.selectedColor = cb.highlightedColor;
                cb.pressedColor = Color.Lerp(c, Color.black, 0.25f);
                deployBtn.colors = cb;
            }
            if (deployLbl != null) deployLbl.color = alive ? Theme.Text : Theme.OnAccent;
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

        static readonly List<KeyValuePair<string, bool>> vehChips = new List<KeyValuePair<string, bool>>();
        static void UpdateSelection(Dictionary<SpawnPoint, Button> dict)
        {
            var sel = Target();
            float t = Time.unscaledTime;
            foreach (var r in rows)
            {
                bool on = r.sp == sel;
                bool can = r.btn.interactable;
                r.bg.color = on ? Theme.InteractiveHi : can ? Theme.Interactive : Theme.Alpha(Theme.Interactive, 0.45f);
                if (r.outline.enabled != on) r.outline.enabled = on;
                r.name.color = can || on ? Theme.Text : Theme.TextDim;
                // Markers keep their size on screen while the map is zoomed; contested ones pulse.
                if (r.marker != null) { float m = 1f / Mathf.Max(1f, zoomCur); r.marker.localScale = new Vector3(m, m, 1f); }
                if (r.contest != null && r.contest.enabled)
                {
                    float p = 1f + 0.25f * Mathf.Abs(Mathf.Sin(t * 3f));
                    r.contest.transform.localScale = new Vector3(p, p, 1f);
                }
            }
            if (ring != null)
            {
                if (sel != null && dict.TryGetValue(sel, out var b) && b != null && b.gameObject.activeInHierarchy)
                {
                    if (ring.transform.parent != b.transform) { ring.transform.SetParent(b.transform, false); ring.transform.SetAsFirstSibling(); }
                    if (!ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
                    float pulse = 1f + 0.06f * Mathf.Sin(t * 5f);
                    ring.transform.localScale = new Vector3(pulse, pulse, 1);
                }
                else if (ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
            }
            if (deployLbl != null)
                deployLbl.text = SpawnModel.Label(sel != null && letters.TryGetValue(sel, out var l) ? l : null, sel != null ? sel.shortName : null, deployAlive);

            // Selected-location panel: the highlighted point, else the one you'd deploy at.
            if (selName == null) return;
            var shown = Focused(dict) ?? sel;
            var row = shown != null ? rows.FirstOrDefault(r => r.sp == shown) : null;
            vehChips.Clear();
            if (row == null || row.facts == null)
            {
                selName.text = "No deployment point"; selStatus.text = "";
            }
            else
            {
                selName.text = letters[shown] + "  ·  " + shown.shortName;
                selStatus.text = SpawnModel.Status(row.facts);
                selStatus.color = row.facts.Contested ? Skin.Accent : Theme.TextSecondary;
                foreach (var v in SpawnModel.VehicleGroups(row.facts.Vehicles)) vehChips.Add(new KeyValuePair<string, bool>(v, false));
            }
            bool anyVeh = vehChips.Count > 0;
            if (selVehCap.gameObject.activeSelf != anyVeh) selVehCap.gameObject.SetActive(anyVeh);
            SetChips(selChipList, selChips, vehChips, 15);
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
                var go = Make("RF Spawn " + letters[sp], listContent, false);
                var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = 50;
                var bg = go.AddComponent<Image>(); bg.sprite = Skin.Round(); bg.type = Image.Type.Sliced; bg.color = Theme.Interactive;
                var outline = go.AddComponent<Outline>(); outline.effectColor = Skin.Accent; outline.effectDistance = new Vector2(2, -2); outline.enabled = false;
                var btn = go.AddComponent<Button>(); btn.targetGraphic = bg;
                var cb = Theme.Block(btn.colors, false); cb.disabledColor = Color.white; btn.colors = cb;
                var target = sp;
                btn.onClick.AddListener(() => { if (MinimapUi.instance != null && MinimapUi.instance.playerCanSelectSpawnPoint && target.owner == GameManager.PlayerTeam()) MinimapUi.SelectSpawnPoint(target); });

                var dotGo = Make("Owner", go.transform, false);
                Place(dotGo, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(10, 10));
                var dot = dotGo.AddComponent<Image>(); dot.sprite = Skin.Knob(); dot.raycastTarget = false; dot.color = Team(sp.owner);
                var nameGo = Make("Name", go.transform, false);
                Stretch((RectTransform)nameGo.transform, new Vector2(0, 0), new Vector2(0.6f, 1), new Vector2(34, 0), new Vector2(0, 0));
                var name = AddText(nameGo, deployFont, "<b>" + letters[sp] + "</b>  ·  " + sp.shortName, 19, FontStyle.Normal, Theme.Text, TextAnchor.MiddleLeft);
                name.supportRichText = true; name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Truncate;
                var chipRow = Row(go.transform, "Chips", TextAnchor.MiddleRight, 6);
                Stretch(chipRow, new Vector2(0.35f, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-10, 0));
                var row = new SpawnRow { sp = sp, btn = btn, bg = bg, dot = dot, outline = outline, name = name, chipRow = chipRow };
                rows.Add(row);

                // Score pill dot, in letter order.
                if (pillDots != null)
                {
                    var pd = Dot(pillDots, 26, Team(sp.owner));
                    AddText(Make("Letter", pd.transform, false), deployFont, letters[sp], 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                    Stretch((RectTransform)pd.transform.GetChild(0), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    row.pillDot = pd;
                }

                // Themed map marker: the game's sprite is made invisible (it still takes the clicks) and a
                // team-coloured knob with the letter inside is drawn on it.
                var mb = dict[sp];
                if (mb != null)
                {
                    row.marker = mb.transform;
                    if (!scaled.Contains(mb.transform)) scaled.Add(mb.transform);
                    if (mb.image != null) { SaveGfx(mb.image); mb.image.color = new Color(1, 1, 1, 0f); }
                    var cg = new GameObject("RF Contested", typeof(RectTransform));
                    cg.transform.SetParent(mb.transform, false);
                    ((RectTransform)cg.transform).sizeDelta = new Vector2(46, 46);
                    row.contest = cg.AddComponent<Image>(); row.contest.sprite = Ring(); row.contest.color = Theme.Alpha(Skin.Accent, 0.7f);
                    row.contest.raycastTarget = false; row.contest.enabled = false;
                    var kg = new GameObject("RF Knob", typeof(RectTransform));
                    kg.transform.SetParent(mb.transform, false);
                    ((RectTransform)kg.transform).sizeDelta = new Vector2(28, 28);
                    row.knob = kg.AddComponent<Image>(); row.knob.sprite = Skin.Knob(); row.knob.color = Team(sp.owner); row.knob.raycastTarget = false;
                    var kl = Make("Letter", kg.transform, false);
                    Stretch((RectTransform)kl.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    AddText(kl, deployFont, letters[sp], 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                    kl.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);
                }
            }

            // Accent ring on the selected marker.
            var rg = new GameObject("RF Ring", typeof(RectTransform));
            created.Add(rg);
            ring = rg.AddComponent<Image>(); ring.sprite = Ring(); ring.color = Skin.Accent; ring.raycastTarget = false;
            ((RectTransform)rg.transform).sizeDelta = new Vector2(44, 44);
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
            if (!Kit.AnyOpen)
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
            var sel = MinimapUi.instance != null ? Target() : null;
            foreach (var r in rows) if (r.sp == sel && r.btn.interactable) return r.btn.gameObject;
            foreach (var r in rows) if (r.btn != null && r.btn.interactable && r.btn.gameObject.activeInHierarchy) return r.btn.gameObject;
            return null;
        }
        public static bool DeployActive => deployBuilt && listPanel != null && listPanel.activeInHierarchy;
    }

    // RESPAWN (while alive) kills the player first, so it asks; the minimap zoom is undone before the
    // game moves the minimap to the in-game corner or the strategy screen.
    [HarmonyLib.HarmonyPatch]
    internal static class DeployPatches
    {
        static bool confirmed;

        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.OnDeployClick))]
        [HarmonyLib.HarmonyPrefix]
        static bool Deploy(LoadoutUi __instance)
        {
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

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.PinToIngameScreen))]
        [HarmonyLib.HarmonyPrefix]
        static void ToIngame() => Screens.ZoomReset();

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.PinToStrategyScreen))]
        [HarmonyLib.HarmonyPrefix]
        static void ToStrategy() => Screens.ZoomReset();
    }
}
