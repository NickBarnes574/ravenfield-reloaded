// Rebuilt deploy screen (part of Screens). UX-04 B2 (0.82.2, Nick's controller-first proposal rev 2, visuals
// 01/02): DEPLOYMENT with the match line, Deploy / Battle Plan tabs centred, the score top right; the BATTLEFIELD
// map as the large panel on the left (lettered markers, white map-only focus ring and selected check, D2); the
// SPAWN POINTS list on the right with the selected-spawn summary; YOUR LOADOUT as a compact strip of slot cards
// below; one footer and the DEPLOY AT <point> button bottom right. Controller (D1): the list has focus on every
// entry, LT/RT (Q/E) cycle List / Loadout / Map, the D-pad stays inside the region, the right stick zooms while
// the map is active (mouse wheel and +/- too), Y = loadout, View = presets, Menu/Start deploys in one press (D4).
// RESPAWN (while alive) is neutral with a red label and asks first. Rules: DeployModel.cs.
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
            spawnPreview = c.Bind("Interface", "DeploySpawnPreview", true, "Deploy screen: a wide picture of the selected spawn point (each point photographed once when the match starts). Off shows a placeholder.");
        }

        class Chip { public GameObject go; public Image bg; public Text text; }
        class SpawnRow
        {
            public SpawnPoint sp; public Button btn; public Image bg; public Text name;
            public List<Chip> chips = new List<Chip>();
            public Transform marker; public Image knob, contest; public Text markerNote; public SpawnFacts facts;
            public Image pillDot; public RectTransform chipRow;
            public Text status, selLabel; public Image disc; public GameObject mapFocus; public bool listed; public string id;   // UX-04 B2
            public Image check;   // deployment refinement: neutral check on the selected row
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
        static Text pillLeft, pillRight, pillTime, selName, selStatus, selVehCap, zoomText, deployLbl, teamLbl;
        static readonly Image[] scoreFill = new Image[2];
        static readonly RectTransform[] scoreTrack = new RectTransform[2];
        static readonly int[] scoreBest = new int[2];
        static object scoreFor;
        static RawImage mapAmbient;
        static GameObject mapOverlay;
        static Image mapFrame;
        static RenderTexture ambientBlur; static Texture ambientSrc;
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
            var lrt = deployLbl.rectTransform;   // the label itself (its parent is the button), centred between the prompts
            lrt.offsetMin = new Vector2(left, lrt.offsetMin.y); lrt.offsetMax = new Vector2(-left, lrt.offsetMax.y);
        }
        static bool deployAlive, deployAliveKnown;
        // UX-04 B2: panels, regions (D1) and the summary's hint line.
        static GameObject stripPanel;
        static NavRegion listRegion, loadoutRegion, mapRegion;
        static Text spawnCount, selHint;

        static NavRegion Region(GameObject go, string title)
        {
            var r = go.GetComponent<NavRegion>() ?? go.AddComponent<NavRegion>();
            if (!added.Contains(r)) added.Add(r);
            r.Title = title;
            return r;
        }
        static RawImage loadoutGlyph, spawnGlyph;

        // 0.82.5 (Nick's hybrid concept): the bottom band holds only the prompt bar; the deploy button lives in the
        // spawn panel; the strip is preset selector + slot cards.
        const float Bottom = 80f, Side = SpawnModel.Margin;   // screen margins (reference pixels, 1080 high): footer band, sides
        const float Body = 124f;                               // panels start under the header (title + match line)
        // Deployment refinement (13 Dec proposal: strip ~170-185, cards ~145-155 with label, picture and name).
        const float StripH = 188f, StripGap = 12f;             // loadout strip height above the footer, gap to the panels above
        const float StripCardH = 140f;                         // preset card and slot cards
        const float PanelPad = 16f, CapRowH = 34f;             // padding inside the map / list / strip panels, caption row
        const float MapPad = 12f;                              // map frame padding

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

        // Lays out the visible slot buttons side by side in the loadout strip (again whenever the visible set or the
        // strip width changes). Large gear is one card for gear 4 + 5; the extra grenade/binocular slots are cards too.
        static void LayoutSlots()
        {
            var lo = LoadoutUi.instance;
            if (lo == null || lo.loadoutContainer == null) return;
            float avail = lo.loadoutContainer.rect.width;
            var vis = allSlots.Where(r => r != null && r.gameObject.activeSelf).ToList();
            string key = string.Join(",", vis.Select(r => r.GetInstanceID().ToString()).ToArray()) + "|" + Mathf.RoundToInt(avail);
            if (key == slotLayoutKey) return;
            slotLayoutKey = key;
            slotOrder = vis;
            int n = Mathf.Max(1, vis.Count);
            const float gap = SpawnModel.Gap;
            for (int i = 0; i < vis.Count; i++)
            {
                float x0 = (float)i / n, x1 = (float)(i + 1) / n;
                Stretch(vis[i], new Vector2(x0, 0), new Vector2(x1, 1), new Vector2(i > 0 ? gap / 2f : 0f, 0), new Vector2(i < n - 1 ? -gap / 2f : 0f, 0));
            }
            LoadoutDiag.Log("deploy strip: " + string.Join(", ", vis.Select(r => r.name).ToArray()));
        }

        // 0.82.9 (Nick's 1280x800 tour shots): the game's loadout canvas draws at a constant pixel size, so at 800 high our
        // 1080-high layout overflowed (selected spawn under the strip). While the Reloaded deploy layout is up, the canvas
        // scales with the screen height like every Kit screen (1920 x 1080 reference, match height); 1080p is unchanged.
        static CanvasScaler deployScaler; static CanvasScaler.ScaleMode scalerMode; static Vector2 scalerRef; static float scalerMatch, scalerFactor; static bool scalerAdded;
        static void DeployScale(Canvas cv)
        {
            var sc = cv.GetComponent<CanvasScaler>();
            scalerAdded = sc == null;
            if (sc == null) { sc = cv.gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; sc.scaleFactor = 1f; }
            deployScaler = sc;
            scalerMode = sc.uiScaleMode; scalerRef = sc.referenceResolution; scalerMatch = sc.matchWidthOrHeight; scalerFactor = sc.scaleFactor;
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; sc.matchWidthOrHeight = 1f;
            Plugin.Log.LogInfo("[Deploy] loadout canvas scaler " + scalerMode + " ref " + scalerRef + " match " + scalerMatch + " factor " + scalerFactor + (scalerAdded ? " (none: added)" : "") + " -> scale with screen height");
        }
        // 0.82.22 (1280x800 tour): the game keeps the map / strip containers inside 16:9 aspect fitters ("Screen
        // Fitter"), so at 16:10 they sat letterboxed while the deploy button (on the canvas) did not: the button ran
        // into the strip and the panels left bands above and below. While the layout is up the fitters are off and
        // their rects fill the canvas; both are restored on reset (SaveBeh / SaveRt).
        static void DeployUnfit(Transform from, Transform canvasRoot)
        {
            for (var t = from != null ? from.parent : null; t != null && t != canvasRoot; t = t.parent)
            {
                var f = t.GetComponent<AspectRatioFitter>();
                if (f == null || !f.enabled) continue;
                var rt = (RectTransform)t;
                SaveBeh(f); SaveRt(rt);
                f.enabled = false;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;
                Plugin.Log.LogInfo("[Deploy] aspect fitter off while deploying: " + t.name + " (" + f.aspectMode + " " + f.aspectRatio + ")");
            }
        }

        static void DeployUnscale()
        {
            if (deployScaler != null)
            {
                if (scalerAdded) Object.Destroy(deployScaler);
                else { deployScaler.uiScaleMode = scalerMode; deployScaler.referenceResolution = scalerRef; deployScaler.matchWidthOrHeight = scalerMatch; deployScaler.scaleFactor = scalerFactor; }
            }
            deployScaler = null;
        }

        static void DeployReset()
        {
            DeployUnscale();
            ZoomReset();
            ModeBanner.Hide("deploy", false);
            rows.Clear(); letters.Clear();
            rowsFor = null; listPanel = selPanel = mapPanel = pill = stripPanel = null; listRegion = loadoutRegion = mapRegion = null; spawnCount = selHint = null; focusOnOpen = true; deployOpenWas = false; listContent = pillDots = selChips = selChips2 = spawnCap = listBox = null; ring = null;
            listLE = selLE = null; selectedNote = null; SpawnBlocksReset(); PreviewTeardown();
            deployBuilt = false; slotOrder.Clear(); allSlots.Clear(); slotLayoutKey = "";
            loadoutCol = mapCol = loadoutCap = mapCap = null; colAspect = -1f;
            pillLeft = pillRight = pillTime = selName = selStatus = selVehCap = zoomText = deployLbl = teamLbl = null;
            scoreFill[0] = scoreFill[1] = null; scoreTrack[0] = scoreTrack[1] = null; mapAmbient = null; mapOverlay = null; mapFrame = null;
            if (ambientBlur != null) { ambientBlur.Release(); Object.Destroy(ambientBlur); } ambientBlur = null; ambientSrc = null;
            zoomLT = zoomRT = null; selChipList.Clear(); selChipList2.Clear();
            deployBtn = null; deployKey = null; deployKeyText = null; deployKeyBg = null; deployPromptFor = -1; deployAliveKnown = false; deployTeamShown = -2; loadoutGlyph = spawnGlyph = null;
            BriefReset();
            PresetSelectorReset(); regionRings.Clear();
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

        // A dark chip over the map's top corner (x 0 = left, 1 = right) that hugs its children: BATTLEFIELD and the legend.
        // Height and inset are shared so the two line up (0.82.13).
        const float MapChipH = 30f, MapChipInset = 8f, MapChipTop = 10f, MapChipPadX = 10f;
        static RectTransform MapChip(string name, float x)
        {
            var go = Make(name, mapOverlay.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(x, 1);
            rt.anchoredPosition = new Vector2(x == 0f ? MapChipInset : -MapChipInset, -MapChipTop);
            rt.sizeDelta = new Vector2(0, MapChipH);
            Kit.Round(AddImage(go, Theme.Alpha(Theme.Background, 0.85f), true), Kit.Radius.Control);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.spacing = 6;
            hl.padding = new RectOffset((int)MapChipPadX, (int)MapChipPadX, 0, 0);
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            go.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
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
            DeployScale(cv);
            DeployUnfit(lo.minimapParent, cv.transform);
            DeployUnfit(lo.loadoutParent, cv.transform);

            // Flat charcoal background: no level, no gradient.
            var back = Make("RF Deploy Backdrop", cv.transform);
            back.transform.SetAsFirstSibling();
            Stretch((RectTransform)back.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var bimg = back.AddComponent<Image>(); bimg.sprite = Flat(); bimg.color = Tac.Screen; bimg.raycastTarget = false;
            HideGameBackdrops(cv, lo);

            // Header: DEPLOYMENT, then the match line in secondary text. No accent bar.
            if (loadoutTitle != null)
            {
                loadoutTitle.text = "DEPLOYMENT"; loadoutTitle.fontSize = TS.Display; loadoutTitle.color = Tac.Text;
                Place(loadoutTitle.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Side, -28), new Vector2(700, 56));
            }
            foreach (var h in header) if (h != null && h.name == "RF Loadout Accent") { var im = h.GetComponent<Image>(); if (im != null) im.enabled = false; }
            if (loadoutSub != null)
            {
                loadoutSub.text = ""; loadoutSub.fontSize = TS.Body; loadoutSub.color = Tac.TextSecondary;
                Place(loadoutSub.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(Side, -84), new Vector2(760, 28));
            }

            // Score, top right (visual 01): "EAGLE 240   186 RAVEN" in team colours, time remaining under it. The
            // per-point dots are gone from the header (the map and the list show the points); pillDots stays for
            // code that toggles it, empty and hidden.
            // 0.82.5 (Nick's concept): score centred in the header: a bar per team (team colours) with its number under
            // it and the match time between; the player's team at the top right.
            pill = Make("RF Deploy Score", cv.transform);
            header.Add(pill);
            Place(pill, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(560, 64));
            for (int t = 0; t < 2; t++)
            {
                float x0 = t == 0 ? 0f : 0.5f, x1 = t == 0 ? 0.5f : 1f;
                var track = Make("Track" + t, pill.transform, false);
                Stretch((RectTransform)track.transform, new Vector2(x0, 1), new Vector2(x1, 1), new Vector2(t == 0 ? 0f : 46f, -8), new Vector2(t == 0 ? -46f : 0f, 0));
                AddImage(track, Theme.Interactive, false);
                var fill = Make("Fill", track.transform, false);
                // The fill shrinks away from the centre: anchored at the inner end.
                var frt = (RectTransform)fill.transform;
                frt.anchorMin = new Vector2(t == 0 ? 0f : 0f, 0); frt.anchorMax = new Vector2(1, 1); frt.pivot = new Vector2(t == 0 ? 1f : 0f, 0.5f);
                frt.offsetMin = frt.offsetMax = Vector2.zero;
                scoreFill[t] = AddImage(fill, Team(t), false);
                scoreTrack[t] = (RectTransform)track.transform;
            }
            pillLeft = Label(pill.transform, "Left", "", TS.ItemTitle, FontStyle.Bold, Team(0), TextAnchor.UpperCenter);
            Stretch(pillLeft.rectTransform, new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(-46, -16));
            pillRight = Label(pill.transform, "Right", "", TS.ItemTitle, FontStyle.Bold, Team(1), TextAnchor.UpperCenter);
            Stretch(pillRight.rectTransform, new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(46, 0), new Vector2(0, -16));
            pillTime = Label(pill.transform, "Time", "", TS.ItemTitle, FontStyle.Bold, Tac.Text, TextAnchor.UpperCenter);
            Stretch(pillTime.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(-46, 0), new Vector2(46, -16));
            pillDots = Row(pill.transform, "Points", TextAnchor.MiddleCenter, 8);
            pillDots.gameObject.SetActive(false);
            var tgo = Make("RF Deploy Team", cv.transform);
            header.Add(tgo);
            Place(tgo, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-Side, -34), new Vector2(420, 30));
            teamLbl = AddText(tgo, font, "", TS.SectionLabel, FontStyle.Bold, Tac.TextSecondary, TextAnchor.MiddleRight);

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
                    Place(t.gameObject, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(i == 0 ? 1 : 0, 1), new Vector2(i == 0 ? -4 : 4, -30), new Vector2(200, 44));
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
                    // 0.82.3 (Nick chose on the decision card): no Battle Plan on the deploy screen. Both tab buttons are
                    // hidden (one tab alone is no tab row); removed with the other added components on reset.
                    if (!BattlePlanAllowed)
                    {
                        var cg = t.gameObject.GetComponent<CanvasGroup>() ?? t.gameObject.AddComponent<CanvasGroup>();
                        cg.alpha = 0f; cg.interactable = false; cg.blocksRaycasts = false;
                        added.Add(cg);
                    }
                    header.Add(t.gameObject);
                }
            }

            // Bottom: YOUR LOADOUT strip. The game's loadout column becomes a panel under the map and the list; its
            // slot buttons are laid out side by side (LayoutSlots) as compact cards (StyleSlot).
            SaveRt(lo.loadoutParent);
            loadoutCol = lo.loadoutParent;
            stripPanel = Make("RF Strip Panel", lo.loadoutParent);
            stripPanel.transform.SetAsFirstSibling();
            Stretch((RectTransform)stripPanel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            AddImage(stripPanel, Tac.Panel, true);
            Kit.Round(stripPanel.GetComponent<Image>(), Kit.Radius.Panel);
            SaveRt(lo.loadoutContainer);
            var lfit = lo.loadoutContainer.GetComponent<AspectRatioFitter>();
            if (lfit != null) { SaveBeh(lfit); lfit.enabled = false; }
            // 0.82.5: slot cards right of the LOADOUT PRESET selector, on the selector's row (under the caption).
            Stretch(lo.loadoutContainer, Vector2.zero, Vector2.one, new Vector2(PanelPad + PresetBlockW + 16, StripH - CapRowH - StripCardH), new Vector2(-PanelPad, -CapRowH));
            loadoutRegion = Region(lo.loadoutContainer.gameObject, "YOUR LOADOUT");
            // All of the game's slot buttons, including the ones hidden right now: picking large gear swaps
            // gear 4 + 5 for one big button (and back), so the strip is laid out again whenever that changes.
            allSlots = new[] { lo.primaryButton, lo.secondaryButton, lo.gear1Button, lo.gear2Button, lo.gear3Button, lo.largeGear2Button }
                .Where(r => r != null).ToList();
            // The mod's own grenade and binoculars slots, styled like a gear slot.
            var template = lo.gear1Button != null ? lo.gear1Button : allSlots.LastOrDefault();
            allSlots.AddRange(ExtraSlots.MakeButtons(template, created));
            foreach (var slot in allSlots) StyleSlot(slot, slot == lo.largeGear2Button, slot.name.StartsWith("RF "));
            slotLayoutKey = "";
            loadoutCap = Caption(stripPanel.transform, "LOADOUT PRESET", out loadoutGlyph);
            Stretch(loadoutCap, new Vector2(0, 1), new Vector2(1, 1), new Vector2(PanelPad, -CapRowH - 2), new Vector2(-PanelPad, -2));
            loadoutRegion.Caption = loadoutCap.GetComponent<Text>();
            ActiveRing(stripPanel, loadoutRegion);
            // LOADOUT PRESET selector (DeployPresets.cs): LB / RB switch presets; the card opens the manager.
            BuildPresetSelector(stripPanel.transform, font, CapRowH, StripCardH);
            if (presetCard != null) loadoutRegion.Also.Add(presetCard.transform);

            // Left: the map on a panel. The minimap is square (the game's map texture): it sits centred in the
            // panel at the largest size that fits; the panel keeps the visual's wide shape (technically necessary).
            mapPanel = Make("RF Map Panel", lo.minimapParent.parent);
            mapPanel.transform.SetSiblingIndex(lo.minimapParent.GetSiblingIndex());
            AddImage(mapPanel, Tac.Panel, true);
            Kit.Round(mapPanel.GetComponent<Image>(), Kit.Radius.Panel);
            // 0.82.11 (Nick: the BATTLEFIELD chip got covered by the zoomed map): the chip, caption and legend live on an
            // overlay drawn after the map (same rect as the panel, never takes clicks).
            mapOverlay = Make("RF Map Overlay", lo.minimapParent.parent);
            mapOverlay.transform.SetSiblingIndex(lo.minimapParent.GetSiblingIndex() + 1);
            var ocg = mapOverlay.AddComponent<CanvasGroup>(); ocg.blocksRaycasts = false; ocg.interactable = false;
            // 0.82.13 (Nick): the legend gets the same dark chip as BATTLEFIELD, same height and top edge, all caps.
            var legend = MapChip("RF Map Legend", 1f);
            foreach (var kv in new[] { new KeyValuePair<int, string>(0, TeamName(0)), new KeyValuePair<int, string>(-1, "Neutral"), new KeyValuePair<int, string>(1, TeamName(1)) })
            {
                Dot(legend, 9, Team(kv.Key));
                Label(legend, "Label", kv.Value.ToUpperInvariant() + (kv.Key == 1 ? "" : "  "), TS.SectionLabel - 2, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleLeft);
            }
            SaveRt(lo.minimapParent);
            mapCol = lo.minimapParent;
            foreach (Transform ch in lo.minimapParent)
            {
                var f = ch.GetComponent<AspectRatioFitter>();
                if (f == null) continue;
                SaveFit(f); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = 1f;
            }
            mapRegion = Region(lo.minimapParent.gameObject, "BATTLEFIELD");
            mapCap = Caption(mapOverlay.transform, "BATTLEFIELD", out var noGlyph);
            if (noGlyph != null) Object.Destroy(noGlyph.gameObject);
            Stretch(mapCap, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(PanelPad, -CapRowH - 2), new Vector2(0, -2));
            mapRegion.Caption = mapCap.GetComponent<Text>();
            // 0.82.5 (Nick: no blank space beside the square map): the map's own picture, scaled to cover the whole
            // panel and dimmed, behind the real map. Zoomed in, the real map grows over the panel (clipped to it).
            var amb = Make("RF Map Ambient", mapPanel.transform, false);
            amb.transform.SetSiblingIndex(0);
            Stretch((RectTransform)amb.transform, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            mapAmbient = amb.AddComponent<RawImage>(); mapAmbient.raycastTarget = false;
            mapAmbient.color = Theme.Alpha(Theme.TextSecondary, 0.3f);   // a faint echo of the map (alpha: technically necessary)
            // Caption as a chip over the map (the map takes the whole panel). 0.82.13: the chip hugs the text, centred.
            var chip = MapChip("RF Map Chip", 0f);
            mapCap.SetParent(chip, false);
            mapCap.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            // Zoom hint, bottom left inside the map panel: [RS] Zoom on the pad, "+ / -  Zoom" on the keyboard.
            var zt = Make("Zoom", mapPanel.transform, false);
            Place(zt, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(PanelPad + 30, 8), new Vector2(260, 26));
            zoomText = AddText(zt, font, "Zoom", TS.SectionLabel, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleLeft);
            var zr = Make("RS", mapPanel.transform, false);
            Place(zr, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(PanelPad, 8), new Vector2(24, 26));
            zoomRT = zr.AddComponent<RawImage>(); zoomRT.raycastTarget = false;
            zoomLT = null;
            zt.SetActive(false); zr.SetActive(false);   // 0.82.5: the footer says RS Zoom map

            // Right: SPAWN POINTS (caption + count), the list (only as tall as its rows, scrolls past what fits),
            // a divider and the selected-spawn summary, all on one panel.
            listPanel = Make("RF Spawn List", lo.minimapParent.parent);
            AddImage(listPanel, Tac.Panel, true);
            Kit.Round(listPanel.GetComponent<Image>(), Kit.Radius.Panel);
            var col = listPanel.AddComponent<VerticalLayoutGroup>();
            // 0.82.5: room at the bottom for the deploy button (placed over it in ApplyColumns).
            col.spacing = 10; col.childAlignment = TextAnchor.UpperCenter; col.padding = new RectOffset((int)PanelPad, (int)PanelPad, 10, (int)(PanelPad * 2 + Tokens.Metrics.PrimaryButtonHeight));
            col.childControlWidth = col.childControlHeight = true; col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            listRegion = Region(listPanel, "SPAWN POINTS");
            var capRow = Make("CaptionRow", listPanel.transform, false);
            capRow.AddComponent<LayoutElement>().preferredHeight = CapRowH - 8;
            spawnCap = Caption(capRow.transform, "SPAWN POINTS", out spawnGlyph);
            Stretch(spawnCap, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            listRegion.Caption = spawnCap.GetComponent<Text>();
            ActiveRing(listPanel, listRegion);
            var cnt = Make("Count", capRow.transform, false);
            Stretch((RectTransform)cnt.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            spawnCount = AddText(cnt, font, "", TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary, TextAnchor.MiddleRight);
            BuildSpawnBlocks(font);   // DeploySpawnPanel.cs: fixed 3-row list, selected spawn, preview, vehicles
            BuildBriefing(font);   // Spec Ops briefing (v0.62.0): shown in place of the list in Spec Ops only

            // Deploy button, bottom right, sized to its label: [Menu glyph] DEPLOY AT B. (LoadoutUi.deployButton is
            // the DEPLOYMENT tab; the real button is "Deploy Button".) The game's own label is hidden for ours.
            var deploy = FindDeep(cv.transform, "Deploy Button") as RectTransform;
            if (deploy != null)
            {
                deployBtn = deploy.GetComponent<Button>();
                SaveParent(deploy); SaveRt(deploy);
                deploy.SetParent(cv.transform, false);
                // 0.82.5: inside the spawn panel, full width, at its bottom (ApplyColumns places it).
                if (deployBtn != null && deployBtn.targetGraphic is Image di) { SaveGfx(di); Kit.Round(di, Kit.Radius.Control); di.color = Color.white; }
                if (lo.deployText != null) { SaveText(lo.deployText); lo.deployText.enabled = false; }
                var g = deploy.Find("RF Start Glyph") as RectTransform;
                if (g != null) Place(g.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(Tokens.Metrics.GlyphVisibleHeight, Tokens.Metrics.GlyphVisibleHeight));
                var dl = Make("RF Deploy Label", deploy);
                Stretch((RectTransform)dl.transform, Vector2.zero, Vector2.one, new Vector2(58, 0), new Vector2(-58, 0));
                deployLbl = AddText(dl, font, "DEPLOY", TS.Body, FontStyle.Bold, Tac.OnColor, TextAnchor.MiddleCenter);
                deployLbl.horizontalOverflow = HorizontalWrapMode.Wrap; deployLbl.resizeTextForBestFit = true;   // long labels (NO SPAWN AVAILABLE) shrink, never under the keycap
                deployLbl.resizeTextMinSize = TS.SmallStatus - 2; deployLbl.resizeTextMaxSize = TS.Body;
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

        // Slot button as a strip card. Deployment refinement (13 Dec proposal, visual 01): slot label at the top of the
        // card, the item's picture (aspect-fit) in the middle, its name under it (two lines, then an ellipsis; the
        // game writes the name, KitFitLabel fits it). Empty slots read EMPTY (SlotTextTick).
        // large = the game's gear 4 + 5 button; half = Reloaded's grenade / binocular slots (same card here).
        // 0.82.15 (Nick: a subtle border around the preset card and the slots): a 1.5 px Divider ring on the card's edge.
        internal static void SubtleBorder(GameObject card)
        {
            if (card == null || card.transform.Find("RF Border") != null) return;
            var go = Make("RF Border", card.transform);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            Stretch((RectTransform)go.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // 0.82.18 (Nick): 3 px in the light border color (the map / preview borders went dark instead).
            var img = go.AddComponent<Image>(); img.sprite = Kit.RingFor(card, 3f); img.type = Image.Type.Sliced;
            img.color = Theme.TextSecondary; img.raycastTarget = false;
        }

        static void StyleSlot(RectTransform slot, bool large, bool half)
        {
            SaveRt(slot);
            if (slot.GetComponent<WhiteNavRing>() == null) added.Add(slot.gameObject.AddComponent<WhiteNavRing>());
            var img = slot.Find("Image") as RectTransform;
            if (img != null)
            {
                SaveRt(img);
                Stretch(img, Vector2.zero, Vector2.one, new Vector2(14, 56), new Vector2(-14, -32));
                var im = img.GetComponent<Image>(); if (im != null) im.preserveAspect = true;
            }
            var cap = slot.Find("RF Caption") as RectTransform;
            var ct = cap != null ? cap.GetComponent<Text>() : null;
            if (ct != null)
            {
                Stretch(cap, new Vector2(0, 1), new Vector2(1, 1), new Vector2(6, -30), new Vector2(-6, -8));
                ct.alignment = TextAnchor.MiddleCenter; ct.fontSize = TS.SectionLabel - 3; ct.fontStyle = FontStyle.Bold; ct.color = Tac.TextSecondary;
                ct.text = ct.text.Replace("   ", " ");
                if (large) ct.text = "GEAR 4 + 5";
            }
            var txt = slot.Find("Text") as RectTransform;
            var t = txt != null ? txt.GetComponent<Text>() : null;
            if (t != null)
            {
                SaveRt(txt); SaveText(t);
                Stretch(txt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 6), new Vector2(-8, 52));
                t.alignment = TextAnchor.MiddleCenter; t.resizeTextForBestFit = false; t.fontSize = TS.Secondary; t.fontStyle = FontStyle.Bold;
                t.color = Tac.Text; t.lineSpacing = 0.9f;
                if (t.GetComponent<KitFitLabel>() == null) added.Add(KitFitLabel.Attach(t));
            }
            SlotColors(slot);
        }

        // The game writes "Nothing" into an empty slot (LoadoutUi.UpdateLoadoutButton); the card says EMPTY, dimmed.
        static void SlotTextTick()
        {
            foreach (var slot in allSlots)
            {
                if (slot == null || !slot.gameObject.activeInHierarchy) continue;
                var t = (slot.Find("Text") as RectTransform)?.GetComponent<Text>();
                if (t == null) continue;
                bool empty = t.text == "Nothing" || t.text == "EMPTY" || t.text.Length == 0;
                if (empty && t.text != "EMPTY") t.text = "EMPTY";
                var c = empty ? Tac.TextDisabled : Tac.Text;
                if (t.color != c) t.color = c;
                var im = (slot.Find("Image") as RectTransform)?.GetComponent<Image>();
                if (im != null && im.enabled == empty) im.enabled = !empty;
            }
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

        // Panels follow the screen shape: the map takes the left, the spawn list the right (SpawnModel.ListShare),
        // the loadout strip runs full width above the footer.
        static void ApplyColumns()
        {
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
            if (Mathf.Abs(aspect - colAspect) < 0.01f) return;
            colAspect = aspect;
            // 0.82.3: PRESETS | BATTLEFIELD | SPAWN POINTS across (Nick's review), YOUR LOADOUT below.
            float r = 1f - SpawnModel.ListShare(aspect);
            float l = 0f;   // 0.82.5: no presets column (the selector is in the strip)
            const float g = 8f;   // half gutter
            float panelsBottom = Bottom + StripH + StripGap;
            float mapLeft = l > 0f ? g : Side;
            if (loadoutCol != null) Stretch(loadoutCol, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Side, Bottom), new Vector2(-Side, Bottom + StripH));
            if (mapPanel != null) Stretch((RectTransform)mapPanel.transform, new Vector2(l, 0), new Vector2(r, 1), new Vector2(mapLeft, panelsBottom), new Vector2(-g, -Body));
            if (mapOverlay != null) Stretch((RectTransform)mapOverlay.transform, new Vector2(l, 0), new Vector2(r, 1), new Vector2(mapLeft, panelsBottom), new Vector2(-g, -Body));
            // The map's area inside its panel: under the caption row, MapPad from the other edges.
            if (mapCol != null) Stretch(mapCol, new Vector2(l, 0), new Vector2(r, 1), new Vector2(mapLeft + MapPad, panelsBottom + MapPad), new Vector2(-g - MapPad, -(Body + MapPad)));
            if (listPanel != null) Stretch((RectTransform)listPanel.transform, new Vector2(r, 0), new Vector2(1, 1), new Vector2(g, panelsBottom), new Vector2(-Side, -Body));
            if (deployBtn != null)
                Stretch((RectTransform)deployBtn.transform, new Vector2(r, 0), new Vector2(1, 0), new Vector2(g + PanelPad, panelsBottom + PanelPad), new Vector2(-Side - PanelPad, panelsBottom + PanelPad + Tokens.Metrics.PrimaryButtonHeight));
            slotLayoutKey = "";
        }

        // The map panel keeps its own shape (ApplyColumns); nothing to fit. Kept for the tick's call order.
        static void FitMapFrame() { }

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

        static bool deployOpenWas, focusOnOpen = true;

        static void DeployTick()
        {
            TabsTick();
            if (!deployBuilt || MinimapUi.instance == null || LoadoutUi.instance == null) return;
            var lo = LoadoutUi.instance;
            bool open = LoadoutUi.IsOpen();
            // The game mode's score banner draws over everything: hide it while this screen is up.
            ModeBanner.Hide("deploy", open);
            // Ordinary deployment opens on the spawn list (D1, AC 1): every time the screen opens, after death too,
            // and when coming back from the Battle Plan tab. Not after a picker (WeaponPicker restores the slot).
            if (open && !BattlePlanAllowed && BattlePlanTab && !DeployTour.Active) lo.ShowDeploymentTab();
            bool plan = BattlePlanTab;
            if (open && (!deployOpenWas || (planWas && !plan))) focusOnOpen = true;
            deployOpenWas = open; planWas = plan;

            // Keyboard: Enter deploys (the controller's Menu/Start does the same through MenuNav, DeployStart).
            if (open && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) DeployStart(false);
            DeployPrompt();

            // Hidden while a weapon picker is up (the game hides the map then).
            bool mapShown = lo.minimapContainer == null || lo.minimapContainer.localScale.x > 0.5f;
            bool show = mapShown && !pickerOpen;
            if (listPanel != null && listPanel.activeSelf != show) listPanel.SetActive(show);
            if (mapPanel != null && mapPanel.activeSelf != show) mapPanel.SetActive(show);
            PresetSelectorTick();
            ApplyColumns();
            MapAmbientTick();
            RegionRingsTick();
            SlotTextTick();
            BriefTick(show && open);
            UpdateDeployButton();

            var dict = MinimapUi.instance.minimapSpawnPointButton;
            if (dict == null) return;
            ExtraSlots.UpdateButtons();
            LayoutSlots();
            if (rowsFor != dict || rows.Count != dict.Count) BuildRows(dict);
            ZoomTick(show && open, dict);
            // A focused row that left the list (its point was lost) or vanished: back to the list's default row,
            // never MenuNav's generic top-left pick.
            var cf = MenuNav.CurrentFocus;
            if (open && show && !Kit.AnyOpen && !BattlePlanTab && (cf == null || !cf.activeInHierarchy)) focusOnOpen = true;
            if (focusOnOpen && open && show && rows.Count > 0 && !Kit.AnyOpen)
            {
                var first = DeploySpawnFocus();
                if (first != null) { MenuNav.RequestFocus(first); focusOnOpen = false; }
            }
            // 0.82.5 (Nick's concept, D-pad "Select spawn"): with the pad, moving through the spawn list picks the point
            // (the game's SelectSpawnPoint only stores it; nothing deploys until A / Start). Mouse hover never does.
            if (open && show && UiInput.UsingPad && !Kit.AnyOpen && !SpecOpsDeploy && MinimapUi.instance.playerCanSelectSpawnPoint)
            {
                var fr = rows.FirstOrDefault(x => x.listed && x.btn != null && x.btn.gameObject == cf);
                if (fr != null && fr.btn.interactable && fr.sp != null && fr.sp.owner == GameManager.PlayerTeam() && MinimapUi.instance.selectedSpawnPoint != fr.sp)
                    MinimapUi.SelectSpawnPoint(fr.sp);
            }
            if (Time.unscaledTime < deployRefreshAt) { UpdateSelection(dict); return; }
            deployRefreshAt = Time.unscaledTime + 0.25f;

            foreach (var s in allSlots) SlotColors(s);
            bool pad = Glyphs.Device != PromptDevice.Keyboard;   // follows the tour's forced prompt family too
            if (loadoutGlyph != null) { loadoutGlyph.texture = pad ? Glyphs.Get("Y") : null; loadoutGlyph.enabled = loadoutGlyph.texture != null; }
            if (spawnGlyph != null) spawnGlyph.enabled = false;
            if (zoomRT != null) { zoomRT.texture = pad ? Glyphs.Get("RS") : null; zoomRT.enabled = zoomRT.texture != null; }
            if (zoomText != null) zoomText.text = pad ? "Zoom (map region)" : "Mouse wheel / + -  Zoom";

            var pf = ReadFacts();
            if (loadoutSub != null) loadoutSub.text = SpawnModel.Subtitle(pf);
            if (pillLeft != null)
            {
                // 0.82.5: numbers under the bars; PauseFacts.Seconds is the time PLAYED (the old "remaining" was wrong).
                var mode = GameModeBase.activeGameMode;
                if (!ReferenceEquals(mode, scoreFor)) { scoreFor = mode; scoreBest[0] = scoreBest[1] = 0; }
                int[] cur = null;
                if (pf.Short != null && pf.Short.Length == 2 && int.TryParse(pf.Short[0], out int s0) && int.TryParse(pf.Short[1], out int s1)) cur = new[] { s0, s1 };
                pillLeft.text = pf.Short != null ? pf.Short[0] : ""; pillLeft.color = Team(0);
                pillRight.text = pf.Short != null ? pf.Short[1] : ""; pillRight.color = Team(1);
                // Battle has no time limit to count down: the match time played, labelled honestly (proposal shows REMAINING).
                var pt0 = PauseModel.Time(pf.Seconds);
                pillTime.text = pt0 != null ? pt0 + "\n<size=" + (TS.SmallStatus - 4) + ">ELAPSED</size>" : "";
                bool down = mode is BattleMode;
                for (int t = 0; t < 2; t++)
                {
                    if (scoreTrack[t] == null) continue;
                    float f = SpawnModel.ScoreBar(cur, scoreBest, t, down);
                    if (scoreTrack[t].gameObject.activeSelf != (f >= 0f)) scoreTrack[t].gameObject.SetActive(f >= 0f);
                    if (f < 0f) continue;
                    var frt = scoreFill[t].rectTransform;
                    frt.anchorMin = new Vector2(t == 0 ? 1f - f : 0f, 0); frt.anchorMax = new Vector2(t == 0 ? 1f : f, 1);
                    scoreFill[t].color = Team(t);
                }
                if (teamLbl != null) { int pt = GameManager.PlayerTeam(); teamLbl.text = pt >= 0 && pt <= 1 ? TeamName(pt).ToUpperInvariant() + " TEAM" : ""; }
            }

            int team = GameManager.PlayerTeam();
            bool canPick = MinimapUi.instance.playerCanSelectSpawnPoint;
            int friendly = 0;
            foreach (var r in rows)
            {
                if (r.sp == null) continue;
                bool active = r.sp.isActiveAndEnabled;
                r.facts = Facts(r.sp, team);
                bool own = SpawnModel.CanDeploy(r.facts);
                // The list holds friendly points only (D3); enemy and neutral ones stay on the map as non-actions.
                r.listed = active && own && TourFixture != "empty";
                if (r.listed) friendly++;
                if (r.btn.gameObject.activeSelf != r.listed) r.btn.gameObject.SetActive(r.listed);
                if (r.pillDot != null && r.pillDot.gameObject.activeSelf != active) r.pillDot.gameObject.SetActive(active);
                r.btn.interactable = canPick && own;
                // The game's map marker too (it only refreshes on its own events and ignores our restrictions),
                // so an unavailable point is never a focus target on the map either.
                if (r.marker != null) { var mk = r.marker.GetComponent<Button>(); if (mk != null && mk.interactable != r.btn.interactable) mk.interactable = r.btn.interactable; }
                if (r.knob != null) r.knob.color = Team(r.sp.owner);
                if (r.disc != null) r.disc.color = Team(r.sp.owner);
                if (r.pillDot != null) r.pillDot.color = Team(r.sp.owner);
                if (r.contest != null && r.contest.enabled != r.facts.Contested) r.contest.enabled = r.facts.Contested;
                string st = DeployModel.RowStatus(r.facts);
                if (r.status != null && r.status.text != st) r.status.text = st;
                if (r.status != null) r.status.color = r.facts.Contested ? Tac.Warning : Tac.TextSecondary;
            }
            if (spawnCount != null) spawnCount.text = friendly == 1 ? "1 friendly" : friendly + " friendly";

            UpdateSelection(dict);
        }

        static bool planWas;
        internal static bool BattlePlanTab => BattlePlanUi.instance != null && BattlePlanUi.instance.tacticsPanel != null && BattlePlanUi.instance.tacticsPanel.gameObject.activeSelf;

        // DEPLOY (dead) is the accent; RESPAWN (alive: it kills you first) is red and asks first.
        static bool deployBlocked, deployBlockedShown;
        static void DeployBlockedLook(bool blocked) { deployBlocked = blocked; UpdateDeployButton(); }

        static int deployTeamShown = -2;
        static void UpdateDeployButton()
        {
            var a = LocalPlayer.actor;
            bool alive = a != null && !a.dead;
            int team = TourFixture == "raven" ? 1 : TourFixture == "eagle" ? 0 : GameManager.PlayerTeam();
            if (deployAliveKnown && alive == deployAlive && deployBlocked == deployBlockedShown && team == deployTeamShown) return;
            deployAliveKnown = true; deployAlive = alive; deployBlockedShown = deployBlocked; deployTeamShown = team;
            if (deployBtn != null)
            {
                // Deployment refinement (proposal 2): the deploy action in the player's team colour (Eagle / Raven
                // tokens) with a dark label and glyph; RESPAWN while alive is the same button (its label says so and
                // it still asks first). No valid destination = the disabled look, and it says why.
                var cb = deployBtn.colors;
                Color fill = team == 1 ? Theme.TeamRaven : Theme.TeamEagle;
                if (deployBlocked)
                {
                    cb.normalColor = cb.highlightedColor = cb.selectedColor = Theme.InteractiveDisabled;
                    cb.pressedColor = Theme.InteractiveDisabled;
                }
                else
                {
                    cb.normalColor = cb.highlightedColor = cb.selectedColor = fill;
                    cb.pressedColor = Color.Lerp(fill, Theme.OnMarker, 0.15f);
                }
                cb.colorMultiplier = 1f;
                deployBtn.colors = cb;
                Color ink = deployBlocked ? Theme.TextDisabled : Theme.OnMarker;
                if (deployLbl != null) deployLbl.color = ink;
                if (deployKeyText != null) deployKeyText.color = ink;
                if (deployKeyBg != null) deployKeyBg.color = deployBlocked ? Theme.Thumbnail : Theme.Alpha(Theme.OnMarker, 0.16f);
                // Nick (0.82.8): a dark glyph on the team colour was unreadable; the glyph stays white (its letter shows the fill).
                if (deployGlyph != null) deployGlyph.color = deployBlocked ? Theme.TextDisabled : Theme.TextPrimary;
                if (deployBtn.GetComponent<WhiteNavRing>() == null) added.Add(deployBtn.gameObject.AddComponent<WhiteNavRing>());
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

        // DeployModel's view of the list (stable ids, facts) and of the player's choice.
        static List<DeployPoint> ModelPoints()
        {
            var l = new List<DeployPoint>();
            foreach (var r in rows)
                if (r.sp != null && r.facts != null)
                    l.Add(new DeployPoint { Id = r.id, Letter = letters.TryGetValue(r.sp, out var lt) ? lt : "", Name = r.sp.shortName, Facts = r.facts, Active = r.sp.isActiveAndEnabled, X = r.sp.transform.position.x, Z = r.sp.transform.position.z });
            return DeployModel.ListPoints(l);
        }

        static string IdOf(SpawnPoint sp) { if (sp == null) return null; foreach (var r in rows) if (r.sp == sp) return r.id; return null; }

        static DeployFacts ModelFacts()
        {
            var mm = MinimapUi.instance;
            var a = LocalPlayer.actor;
            var f = new DeployFacts
            {
                CanPick = mm != null && mm.playerCanSelectSpawnPoint,
                Alive = a != null && !a.dead,
                SpecOps = SpecOpsDeploy,
                CoopBlocking = CoopLoad.Blocking,
                PickerOpen = pickerOpen || WeaponPicker.Active,
                ModalOpen = Kit.AnyOpen,
                Paused = IngameMenuUi.instance != null && IngameMenuUi.IsOpen(),
                BattlePlanTab = BattlePlanTab,
                Typing = UiInput.Typing || RenameBox.IsTyping,
            };
            f.ConfirmedId = mm != null ? IdOf(mm.selectedSpawnPoint) : null;
            f.DefaultId = IdOf(NativeDefault());
            var last = DeployPatches.LastDeployed;   // Unity null once the match that owned it is gone
            if (last != null)
            {
                f.PreferredId = IdOf(last);
                f.ConfirmedFresh = mm != null && mm.selectedSpawnPoint != null && mm.selectedSpawnPoint == DeployPatches.ChoiceSinceDeploy;
                f.HasPreferredPos = true; f.PreferredX = last.transform.position.x; f.PreferredZ = last.transform.position.z;
            }
            return f;
        }

        static void UpdateSelection(Dictionary<SpawnPoint, Button> dict)
        {
            var pts = ModelPoints();
            if (TourFixture == "empty") pts = new List<DeployPoint>();   // capture tour: the no-spawn state, display only
            var mf = ModelFacts();
            bool lost;
            string destId = DeployModel.Destination(pts, mf, out lost);
            var foc = Focused(dict);
            string focId = IdOf(foc);
            SpawnRow dest = destId != null ? rows.FirstOrDefault(r => r.id == destId) : null;
            foreach (var r in rows)
            {
                if (r.facts == null) continue;
                var p = new DeployPoint { Id = r.id, Facts = r.facts, Active = r.sp != null && r.sp.isActiveAndEnabled };
                var look = DeployModel.Look(p, focId, destId, mf.CanPick);
                bool can = r.btn.interactable;
                // Deployment refinement (Nick 13 Dec, deploy only): focus = MenuNav's white outline (WhiteNavRing);
                // selected = the tinted surface + a neutral check at the right. No green outline, no "Selected" label.
                Color off = look.Selected && can ? Tac.CardSelected : can ? Tac.Card : Tac.CardUnavailable;
                if (r.bg != null && r.bg.color != off) r.bg.color = off;
                if (r.check != null && r.check.enabled != look.Selected) r.check.enabled = look.Selected;
                if (r.selLabel != null && r.selLabel.enabled) r.selLabel.enabled = false;
                Color nc = can || look.Selected ? Tac.Text : Tac.TextDisabled;
                if (r.name.color != nc) r.name.color = nc;
                // Map marker (D2 white ring): on the point you'd deploy at and on a marker under the mouse; its name
                // only on the selected point (proposal 7). No check badge on the map (the ring says it).
                bool ringOn = look.Selected || (look.Focused && !UiInput.UsingPad);
                if (r.mapFocus != null && r.mapFocus.activeSelf != ringOn) r.mapFocus.SetActive(ringOn);
                // Markers keep their size on screen while the map is zoomed.
                // Spec Ops: flags are hidden on the map (nobody deploys at them there; v0.62.0 briefing).
                if (r.marker != null) { float m = SpecOpsDeploy ? 0f : 1f / Mathf.Max(1f, zoomCur); r.marker.localScale = new Vector3(m, m, 1f); }
                if (r.markerNote != null)
                {
                    // 0.82.12 (Nick: hard to read, and the spawn list already says it): no name/status text on the map.
                    string note = "";
                    if (r.markerNote.text != note) r.markerNote.text = note;
                }
            }
            if (ring != null && ring.gameObject.activeSelf) ring.gameObject.SetActive(false);   // proposal 7: no check on the map
            if (deployLbl != null)
            {
                string lbl = SpecOpsDeploy ? (CoopInsert.Active ? CoopInsertModel.DeployLabel(CoopInsert.Facts()) : BriefingModel.DeployLabel(deployAlive)) : DeployModel.PrimaryLabel(pts, mf);
                if (deployLbl.text != lbl) { deployLbl.text = lbl; deployPromptFor = -1; }
            }
            DeployBlockedLook(!SpecOpsDeploy && DeployModel.Blocked(pts, mf) != null);

            // Selected-spawn summary: always the point you'd deploy at (on the pad the highlighted row; with the mouse
            // the clicked one, hover doesn't change it).
            SpawnListTick(focId, destId);
            if (selName == null) return;
            if (dest == null || dest.facts == null)
            {
                // Spec Ops has no deployment points: the squad inserts at the mode's insertion point (arrow blip).
                bool specOps = GameModeBase.activeGameMode is SpecOpsMode;
                bool none = pts.Count == 0;
                KitFitLabel.SetText(selName, specOps ? "Insertion point" : none ? "No spawn available" : lost ? "Spawn point lost" : "No spawn point");
                selStatus.text = specOps ? "Your squad inserts at the arrow on the map" : none ? "Waiting for a friendly objective" : DeployModel.Summary(pts, mf);
                selStatus.color = specOps ? Tac.TextSecondary : Theme.Danger;
                VehicleTilesTick(null);
            }
            else
            {
                KitFitLabel.SetText(selName, letters[dest.sp] + "  —  " + SpawnModel.TitleCase(dest.sp.shortName));
                bool contested = dest.facts.Contested;
                selStatus.text = contested ? "Contested · you can still deploy here" : DeployModel.Summary(pts, mf);
                selStatus.color = contested ? Tac.Warning : mf.ConfirmedId == null ? Tac.TextSecondary : Theme.Success;
                VehicleTilesTick(dest.facts);
            }
            SpawnPreviewTick(dest != null && dest.facts != null ? dest.sp : null);
        }

        // The game's own destination when nothing is chosen (MinimapUi.SelectedSpawnPoint: the first front-line
        // point of yours). Read here because the game's call returns null while this screen is open.
        static SpawnPoint NativeDefault()
        {
            if (ActorManager.instance == null || ActorManager.instance.spawnPoints == null) return null;
            foreach (var sp in ActorManager.instance.spawnPoints)
                if (sp != null && sp.owner == GameManager.PlayerTeam() && sp.IsFrontLine()) return sp;
            return null;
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
                // List row (visual 01): team-coloured letter disc, the name, a status line under it; "Selected" and the
                // check at the right when it is the confirmed point.
                var go = Make("RF Spawn " + letters[sp], listContent, false);
                var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = SpawnRowH;   // proposal: three full rows in the fixed viewport
                go.AddComponent<WhiteNavRing>();
                var bg = go.AddComponent<Image>(); Kit.Round(bg, Kit.Radius.Control); bg.color = Tac.Card;
                var btn = go.AddComponent<Button>(); btn.targetGraphic = bg;
                var cb = btn.colors;
                cb.normalColor = Color.white; cb.selectedColor = Color.white; cb.highlightedColor = Color.white;   // hover/focus = InteractiveSelected, set each tick
                cb.pressedColor = Color.white; cb.disabledColor = Color.white; cb.colorMultiplier = 1f; btn.colors = cb;
                var target = sp;
                // 0.82.5 (Nick's concept "A DEPLOY AT F"): on the pad the highlight already picks the point, so A deploys
                // there in one press; a mouse click only selects (the DEPLOY button deploys).
                btn.onClick.AddListener(() =>
                {
                    if (MinimapUi.instance == null || !MinimapUi.instance.playerCanSelectSpawnPoint || target.owner != GameManager.PlayerTeam()) return;
                    MinimapUi.SelectSpawnPoint(target);
                    if (UiInput.UsingPad) DeployStart(true);
                });

                var disc = Marker(go.transform, 32, letters[sp], sp.owner, false);
                var drt = disc.rectTransform; drt.anchorMin = drt.anchorMax = new Vector2(0, 0.5f); drt.pivot = new Vector2(0, 0.5f); drt.anchoredPosition = new Vector2(12, 0);
                var nameGo = Make("Name", go.transform, false);
                Stretch((RectTransform)nameGo.transform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(56, 3), new Vector2(-48, -2));   // 0.82.15: name and status 6 px apart (0.82.17: 29 px tall, a 20 px line fits)
                var name = AddText(nameGo, deployFont, SpawnModel.TitleCase(sp.shortName), TS.Body, FontStyle.Bold, Tac.Text, TextAnchor.LowerLeft);
                name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Overflow;   // 0.82.17: Truncate drew nothing when the line was taller than the rect
                var stGo = Make("Status", go.transform, false);
                Stretch((RectTransform)stGo.transform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(56, 6), new Vector2(-48, -3));
                var status = AddText(stGo, deployFont, "", TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary, TextAnchor.UpperLeft);
                status.horizontalOverflow = HorizontalWrapMode.Wrap; status.verticalOverflow = VerticalWrapMode.Truncate;
                var slGo = Make("SelectedLabel", go.transform, false);
                Stretch((RectTransform)slGo.transform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-110, 0), new Vector2(-14 - Tokens.Metrics.CheckIndicator - 8, 0));
                var selLabel = AddText(slGo, deployFont, "Selected", TS.SmallStatus, FontStyle.Bold, Theme.Success, TextAnchor.MiddleRight);
                selLabel.enabled = false;
                var chipRow = Row(go.transform, "Chips", TextAnchor.MiddleRight, 6);
                chipRow.gameObject.SetActive(false);   // replaced by the status line (kept for older code paths)
                var check = Icons.Place(go.transform, IconId.Check, new Vector2(1, 0.5f), new Vector2(-14, 0), 24, Tac.Text);
                if (check != null) check.enabled = false;
                var row = new SpawnRow { sp = sp, btn = btn, bg = bg, name = name, chipRow = chipRow, status = status, selLabel = selLabel, disc = disc, check = check, id = DeployModel.Id(letters[sp], sp.shortName) };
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
                    // D2 map-only focus: a white ring with a dark gap outside the marker (drawn here, not by MenuNav,
                    // so it also shows for the point focused in the list). MenuNav skips its own ring on markers.
                    // 0.82.3: Nick couldn't see it on light terrain: a dark halo outside, a 6 px white ring, a dark gap.
                    // (Sizes are offsets from the token marker diameter; technically necessary for a ring drawn
                    // from discs.)
                    var mf = new GameObject("RF Map Focus", typeof(RectTransform));
                    mf.transform.SetParent(mb.transform, false);
                    ((RectTransform)mf.transform).sizeDelta = new Vector2(Tokens.Metrics.MapMarkerDiameter + 30, Tokens.Metrics.MapMarkerDiameter + 30);
                    var halo = mf.AddComponent<Image>(); halo.sprite = Skin.Knob(); halo.color = Theme.Alpha(Theme.Background, 0.75f); halo.raycastTarget = false;
                    var whiteRing = new GameObject("Ring", typeof(RectTransform));
                    whiteRing.transform.SetParent(mf.transform, false);
                    ((RectTransform)whiteRing.transform).sizeDelta = new Vector2(Tokens.Metrics.MapMarkerDiameter + 22, Tokens.Metrics.MapMarkerDiameter + 22);
                    var mfi = whiteRing.AddComponent<Image>(); mfi.sprite = Skin.Knob(); mfi.color = Theme.TextPrimary; mfi.raycastTarget = false;
                    var gap = new GameObject("Gap", typeof(RectTransform));
                    gap.transform.SetParent(mf.transform, false);
                    ((RectTransform)gap.transform).sizeDelta = new Vector2(Tokens.Metrics.MapMarkerDiameter + 10, Tokens.Metrics.MapMarkerDiameter + 10);
                    var gi = gap.AddComponent<Image>(); gi.sprite = Skin.Knob(); gi.color = Theme.Background; gi.raycastTarget = false;
                    mf.SetActive(false);
                    row.mapFocus = mf;
                    if (mb.GetComponent<NoNavRing>() == null) added.Add(mb.gameObject.AddComponent<NoNavRing>());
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

            // Confirmed deployment point on the map (D2, map-only exception): the marker keeps its ownership colour and
            // gets a persistent white check badge at its top right. Focus is the white ring above (RF Map Focus).
            var rg = new GameObject("RF Selected Badge", typeof(RectTransform));
            created.Add(rg);
            ring = rg.AddComponent<Image>(); ring.sprite = Skin.Knob(); ring.color = Theme.TextPrimary; ring.raycastTarget = false;   // D2: white badge
            float bd = Tokens.Metrics.CheckIndicator + 4, off = Tokens.Metrics.MapMarkerDiameter / 2f - 4f;
            var brt = (RectTransform)rg.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f); brt.sizeDelta = new Vector2(bd, bd); brt.anchoredPosition = new Vector2(off, off);
            var ck = new GameObject("Check", typeof(RectTransform));
            ck.transform.SetParent(rg.transform, false);
            ((RectTransform)ck.transform).sizeDelta = new Vector2(bd - 6, bd - 6);
            var cki = ck.AddComponent<Image>(); cki.sprite = Skin.Check(); cki.color = Theme.Background; cki.raycastTarget = false;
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
        static int rsHeld; static float rsRepeatAt;

        static void ZoomTick(bool open, Dictionary<SpawnPoint, Button> dict)
        {
            var mm = MinimapUi.instance;
            var map = mm.minimap != null ? mm.minimap.rectTransform : null;
            if (map == null || !open || map.parent != mm.loadoutParent) { if (zoomed != null || zoom != 1f) ZoomReset(); prevLT = prevRT = false; return; }

            // UX-04 D1: LT/RT (Q/E) switch regions now. Zoom = the right stick while the map region has focus (one
            // step per push, repeating while held), + / - on the keyboard, the mouse wheel over the map.
            var pad = Plugin.Pad;
            int dir = 0;
            // 0.82.6 (Nick: zoom didn't work; 0.82.5 still required the old map region): RS up/down anywhere on the
            // deploy screen, R3 cycles the levels, LT / RT zoom out / in (nothing else uses them here now).
            bool padHere = pad != null && !Kit.AnyOpen && InputScope.DeployOwnsInput;
            float rsy = padHere ? pad.RightStick.y : 0f;
            int rsDir = rsy > 0.6f ? 1 : rsy < -0.6f ? -1 : 0;
            if (rsDir != 0 && (rsDir != rsHeld || Time.unscaledTime >= rsRepeatAt)) { dir = rsDir; rsRepeatAt = Time.unscaledTime + (rsDir != rsHeld ? 0.45f : 0.3f); }
            rsHeld = rsDir;
            prevLT = prevRT = false;
            if (padHere)
            {
                // Deployment refinement (proposal 4): LT / RT zoom only if approved, so not bound; RS and R3 stay.
                if (pad.Pressed(Btn.RStick)) { zoom = zoom >= SpawnModel.ZoomLevels[SpawnModel.ZoomLevels.Length - 1] - 0.01f ? 1f : SpawnModel.ZoomStep(zoom, 1); }
            }
            if (InputScope.DeployOwnsInput && !UiInput.Typing)   // not while paused or under a Reloaded screen (v0.61.1)
            {
                if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Plus)) dir = 1;
                if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) dir = -1;
                float wheel = Input.mouseScrollDelta.y;
                if (wheel != 0f && RectTransformUtility.RectangleContainsScreenPoint(map, Input.mousePosition, null)) dir = wheel > 0f ? 1 : -1;
            }
            else dir = 0;
            if (dir != 0) zoom = SpawnModel.ZoomStep(zoom, dir);

            if (zoomed == null)
            {
                if (zoom <= 1f) return;
                zoomed = map; zoomBase = map.anchoredPosition;
                // 0.82.5: clipped to the whole map area of the panel (not the square), so zooming in fills it.
                var parent = mapCol != null ? mapCol : (RectTransform)map.parent;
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

        // The dimmed copy of the map behind it covers the panel: crop the square picture to the panel's shape.
        static void MapAmbientTick()
        {
            if (mapAmbient == null || MinimapUi.instance == null || MinimapUi.instance.minimap == null) return;
            var tex = MinimapUi.instance.minimap.texture;
            if (tex != null && tex != ambientSrc) { ambientSrc = tex; MakeAmbientBlur(tex); }
            Texture show = ambientBlur != null ? (Texture)ambientBlur : tex;
            if (mapAmbient.texture != show) mapAmbient.texture = show;
            MapFrameTick();
            var r = mapAmbient.rectTransform.rect;
            if (r.width <= 1f || r.height <= 1f) return;
            float a = r.width / r.height;
            var uv = a >= 1f ? new Rect(0f, (1f - 1f / a) / 2f, 1f, 1f / a) : new Rect((1f - a) / 2f, 0f, a, 1f);
            if (mapAmbient.uvRect != uv) mapAmbient.uvRect = uv;
        }

        // 0.82.11 (Nick: blur the picture outside the map so it doesn't read as part of the map): halve the map down to
        // 32 px (each bilinear blit averages four texels) and back up to 128 px; shown stretched, that is a soft blur.
        // Made once per map picture; GPU blits only.
        static void MakeAmbientBlur(Texture src)
        {
            if (ambientBlur != null) { ambientBlur.Release(); Object.Destroy(ambientBlur); ambientBlur = null; }
            int w = Mathf.Max(1, src.width), h = Mathf.Max(1, src.height);
            Texture cur = src; RenderTexture tmp = null;
            while (w > 32 || h > 32)
            {
                w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2);
                var next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                next.filterMode = FilterMode.Bilinear;
                Graphics.Blit(cur, next);
                if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
                cur = tmp = next;
            }
            while (w < 128 && h < 128)
            {
                w *= 2; h *= 2;
                var next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                next.filterMode = FilterMode.Bilinear;
                Graphics.Blit(cur, next);
                if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
                cur = tmp = next;
            }
            ambientBlur = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "RF Map Ambient Blur" };
            ambientBlur.Create();
            Graphics.Blit(cur, ambientBlur);
            if (tmp != null) RenderTexture.ReleaseTemporary(tmp);
            Plugin.Log.LogInfo("[Deploy] map backdrop blurred: " + src.width + "x" + src.height + " -> " + w + "x" + h);
        }

        // 0.82.11 (Nick: a border around the map): a ring over the map's on-screen square, drawn last inside the map
        // area so the zoom mask clips it; constant width whatever the zoom.
        static void MapFrameTick()
        {
            var mm = MinimapUi.instance;
            if (mapCol == null || mm == null || mm.minimap == null) return;
            if (mapFrame == null)
            {
                var go = Make("RF Map Frame", mapCol, true);
                mapFrame = go.AddComponent<Image>();
                mapFrame.sprite = Kit.RingSprite(4f, 1f); mapFrame.type = Image.Type.Sliced;
                mapFrame.color = Theme.Background;   // 0.82.18 (Nick): page background mapFrame.raycastTarget = false;
                var rt0 = (RectTransform)go.transform;
                rt0.anchorMin = rt0.anchorMax = rt0.pivot = new Vector2(0.5f, 0.5f);
            }
            var rt = mapFrame.rectTransform;
            if (rt.GetSiblingIndex() != mapCol.childCount - 1) rt.SetAsLastSibling();
            var c = new Vector3[4];
            mm.minimap.rectTransform.GetWorldCorners(c);
            Vector2 a = mapCol.InverseTransformPoint(c[0]), b = mapCol.InverseTransformPoint(c[2]);
            var mid = (a + b) * 0.5f - mapCol.rect.center;
            var size = b - a;   // 0.82.19: the 4 px ring sits inside the map's edge (outside it, the panel clip hid top and bottom at full zoom-out)
            if ((rt.anchoredPosition - mid).sqrMagnitude > 0.01f) rt.anchoredPosition = mid;
            if ((rt.sizeDelta - size).sqrMagnitude > 0.01f) rt.sizeDelta = size;
        }

        internal static void TourZoom(float z) { zoom = z; }   // capture tour only

        internal static void ZoomReset()
        {
            if (zoomed != null) { zoomed.localScale = Vector3.one; zoomed.anchoredPosition = zoomBase; }
            zoomed = null; zoom = zoomCur = 1f; focusCur = new Vector2(0.5f, 0.5f);
            foreach (var r in rows) if (r.marker != null) r.marker.localScale = Vector3.one;
        }

        // ---------- UX-04 regions and shortcuts (D1, D4) ----------
        public static GameObject DeployLoadoutFocus() => deployBuilt && slotOrder.Count > 0 && slotOrder[0] != null ? slotOrder[0].gameObject : null;

        // The list row ordinary deployment opens on (DeployModel.InitialRow): the destination, else the first
        // available row. Spec Ops: the briefing's tracked objective.
        public static GameObject DeploySpawnFocus()
        {
            if (!deployBuilt) return null;
            if (SpecOpsDeploy) return BriefFocus();
            if (MinimapUi.instance == null) return null;
            var pts = ModelPoints();
            int i = DeployModel.InitialRow(pts, ModelFacts());
            if (i < 0) return null;
            var r = rows.FirstOrDefault(x => x.id == pts[i].Id);
            return r != null && r.btn.interactable && r.btn.gameObject.activeInHierarchy ? r.btn.gameObject : null;
        }

        static GameObject FirstMarker()
        {
            var pts = ModelPoints();
            int i = MinimapUi.instance != null ? DeployModel.InitialRow(pts, ModelFacts()) : -1;
            var r = i >= 0 ? rows.FirstOrDefault(x => x.id == pts[i].Id) : null;
            var mk = r != null && r.marker != null ? r.marker.GetComponent<Button>() : null;
            if (mk != null && mk.interactable) return mk.gameObject;
            foreach (var x in rows) { var b = x.marker != null ? x.marker.GetComponent<Button>() : null; if (b != null && b.interactable && b.gameObject.activeInHierarchy) return b.gameObject; }
            return null;
        }

        static int MapTargets() { int n = 0; foreach (var r in rows) { var b = r.marker != null ? r.marker.GetComponent<Button>() : null; if (b != null && b.interactable && b.gameObject.activeInHierarchy) n++; } return n; }

        static DeployRegion? CurrentDeployRegion()
        {
            var r = MenuNav.CurrentRegion;
            if (r == null) return null;
            if (r == listRegion) return DeployRegion.List;
            if (r == loadoutRegion) return DeployRegion.Loadout;
            if (r == mapRegion) return DeployRegion.Map;
            return null;
        }

        internal static bool MapRegionActive => deployBuilt && mapRegion != null && MenuNav.CurrentRegion == mapRegion;

        // Focus a region: the item last focused there (MenuNav remembers per region), else its default.
        public static void DeployFocusRegion(DeployRegion region)
        {
            var nr = region == DeployRegion.List ? listRegion : region == DeployRegion.Loadout ? loadoutRegion : mapRegion;
            if (nr == null) return;
            // 0.82.16 (Nick): Y / entering the loadout strip always starts on the current preset card, not the last slot.
            if (region == DeployRegion.Loadout && presetCard != null && presetCard.activeInHierarchy) { MenuNav.RequestFocus(presetCard); return; }
            GameObject fallback = region == DeployRegion.List ? DeploySpawnFocus() : region == DeployRegion.Loadout ? DeployLoadoutFocus()
                : FirstMarker();
            MenuNav.FocusRegionOr(nr, fallback);
        }

        // LT/RT (Q/E): -1 / +1.
        public static void DeployRegionStep(int dir)
        {
            int listRows = rows.Count(r => r.listed);
            // 0.82.5: the spawn list and the loadout strip (the map follows the list; presets are LB / RB).
            var regions = DeployModel.Regions(listRows, slotOrder.Count > 0, 0, SpecOpsDeploy, false);
            var next = DeployModel.Cycle(regions, CurrentDeployRegion(), dir);
            if (next.HasValue) DeployFocusRegion(next.Value);
        }

        // Menu/Start (pad) or Enter (keyboard) on the deployment workspace: deploy in one press (D4). Never through a
        // picker, dialog, pause, the Battle Plan tab or a text field; a blocked destination explains itself instead.
        // The click goes through the game's own deploy (DeployPatches: tour guard, co-op barrier, alive respawn
        // confirm), so wave timing and Spec Ops READY stay native.
        public static bool DeployStart(bool fromPad)
        {
            if (!deployBuilt || deployBtn == null || !LoadoutUi.IsOpen() || MinimapUi.instance == null) return false;
            var f = ModelFacts();
            if (!DeployModel.ShortcutOwned(f) || !InputScope.DeployOwnsInput) return false;
            if (!deployBtn.interactable || !deployBtn.gameObject.activeInHierarchy) return false;
            if (!f.SpecOps)
            {
                string why = DeployModel.Blocked(ModelPoints(), f);
                if (why != null) { Toast.Show(why.ToUpperInvariant()); var first = DeploySpawnFocus(); if (first != null) MenuNav.RequestFocus(first); return true; }
            }
            deployBtn.onClick.Invoke();
            return true;
        }

        // Deploy clicks with no valid destination (mouse included) are refused with the reason; DeployPatches asks.
        internal static string DeployBlockedReason()
        {
            if (!deployBuilt || MinimapUi.instance == null || SpecOpsDeploy) return null;
            return DeployModel.Blocked(ModelPoints(), ModelFacts());
        }

        // Footer verb for A, by region.
        internal static string DeployAVerb()
        {
            var r = CurrentDeployRegion();
            if (MenuNav.CurrentFocus == (presetCard != null ? presetCard : null) && presetCard != null) return "Manage presets";
            return r == DeployRegion.Loadout ? "Change" : "Deploy";
        }

        internal static bool PresetCardFocused => deployBuilt && presetCard != null && MenuNav.CurrentFocus == presetCard;
        internal static bool LoadoutRegionActive => deployBuilt && loadoutRegion != null && MenuNav.CurrentRegion == loadoutRegion;

        // X (keyboard Tab): the next friendly spawn point, wrapping; the highlight follows when it is in the list.
        internal static bool DeployCycleSpawn(int dir)
        {
            if (!deployBuilt || MinimapUi.instance == null || !LoadoutUi.IsOpen() || Kit.AnyOpen || SpecOpsDeploy || !MinimapUi.instance.playerCanSelectSpawnPoint) return false;
            var list = rows.Where(x => x.listed && x.btn != null && x.btn.interactable && x.sp != null && x.sp.owner == GameManager.PlayerTeam()).ToList();
            if (list.Count == 0) return true;
            var curSp = MinimapUi.instance.selectedSpawnPoint;
            int i = list.FindIndex(x => x.sp == curSp);
            int n = i < 0 ? 0 : ((i + dir) % list.Count + list.Count) % list.Count;
            MinimapUi.SelectSpawnPoint(list[n].sp);
            if (MenuNav.CurrentRegion == listRegion || MenuNav.CurrentFocus == null) MenuNav.RequestFocus(list[n].btn.gameObject);
            return true;
        }

        // LB/RB (keyboard Tab) on the deploy screen: Deployment <-> Battle Plan. 0.82.2 run: MenuNav's generic tab
        // finder treated the spawn rows as a tab row, so LB/RB changed the spawn point instead.
        internal static bool DeployTabStep(int dir)
        {
            if (!deployBuilt || LoadoutUi.instance == null || !LoadoutUi.IsOpen() || Kit.AnyOpen) return false;
            if (BattlePlanTab) LoadoutUi.instance.ShowDeploymentTab();
            else if (BattlePlanAllowed) LoadoutUi.instance.ShowTacticsTab();
            return true;
        }
        // Nick 13 Dec (decision card): remove the Battle Plan tab from deployment. LB/RB then do nothing here, and
        // anything that opens the tab anyway (the game's own spawn UI) is sent back to Deployment (DeployTick).
        internal static bool BattlePlanAllowed = false;

        // Active region (0.82.3, Nick: "I can't tell when I have the battlefield region selected"): the region's
        // panel gets the neutral 2 px Active outline of the Match section cards (UX-01) and a bright caption.
        static readonly List<KeyValuePair<NavRegion, GameObject>> regionRings = new List<KeyValuePair<NavRegion, GameObject>>();

        static void ActiveRing(GameObject panel, NavRegion region)
        {
            if (panel == null || region == null) return;
            var ring = Make("RF Active", panel.transform, false);
            var le = ring.AddComponent<LayoutElement>(); le.ignoreLayout = true;
            Stretch((RectTransform)ring.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var ri = ring.AddComponent<Image>(); ri.sprite = Kit.RingFor(panel, 2f); ri.type = Image.Type.Sliced; ri.color = Kit.CurrentMark; ri.raycastTarget = false;
            ring.SetActive(false);
            regionRings.Add(new KeyValuePair<NavRegion, GameObject>(region, ring));
        }

        static void RegionRingsTick()
        {
            var on = Kit.AnyOpen || BattlePlanTab ? null : MenuNav.CurrentRegion;
            foreach (var kv in regionRings)
            {
                if (kv.Key == null || kv.Value == null) continue;
                bool a = kv.Key == on;
                // Deployment refinement (proposal 2): no parent-panel focus border; the caption brightens instead.
                if (kv.Value.activeSelf) kv.Value.SetActive(false);
                if (kv.Value.transform.GetSiblingIndex() != kv.Value.transform.parent.childCount - 1) kv.Value.transform.SetAsLastSibling();
                if (kv.Key.Caption != null) { var c = a ? Tac.Text : Tac.TextSecondary; if (kv.Key.Caption.color != c) kv.Key.Caption.color = c; }
            }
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
        internal static float DeployedAt = -10f;   // last deploy-screen click that went through (journey notes)

        // The game writes the item name into the slot's first Text in hierarchy order. On the large gear 4 + 5
        // button that is the (hidden) slot number, so the name never showed. Write it into "Text" ourselves.
        // 0.82.9: with Battle Plan removed from deploy (Nick 13 Dec) the tactics panel is never shown, so its TacticsPoints
        // never ran Awake (graphic stays null) and the game's own capture colour update threw a NullReferenceException on
        // every capture. Fill the graphic in if missing; skip when there is none.
        static readonly System.Reflection.FieldInfo tacticsGraphic = HarmonyLib.AccessTools.Field(typeof(TacticsPoint), "graphic");
        [HarmonyLib.HarmonyPatch(typeof(TacticsPoint), "UpdateColor")]
        [HarmonyLib.HarmonyPrefix]
        static bool TacticsColor(TacticsPoint __instance)
        {
            try
            {
                if (__instance == null || tacticsGraphic == null) return true;
                var g = tacticsGraphic.GetValue(__instance) as Graphic;
                if (g == null) { g = __instance.GetComponent<Graphic>(); if (g != null) tacticsGraphic.SetValue(__instance, g); }
                return g != null && __instance.spawnPoint != null;
            }
            catch { return false; }
        }

        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.ShowDeploymentTab))]
        [HarmonyLib.HarmonyPostfix]
        static void DeployTab() => Screens.UndimTabs();

        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.ShowTacticsTab))]
        [HarmonyLib.HarmonyPostfix]
        static void PlanTab() => Screens.UndimTabs();

        // 0.82.3 (Nick: "goes to Battle Plan whenever I open the deployment menu"): the game opens the loadout screen
        // on its Battle Plan tab whenever you're alive (GameModeBase.OpenLoadout: Show(!actor.dead)). Ordinary
        // deployment always opens on Deployment (D1); Battle Plan stays one LB/RB press away.
        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.Show))]
        [HarmonyLib.HarmonyPrefix]
        static void OpenOnDeployment(ref bool __0) { __0 = false; }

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
            // UX-04 D3: no confirmed valid destination (the chosen point was lost, or there is none): say so, never
            // send the player somewhere they didn't pick.
            string blocked = Screens.DeployBlockedReason();
            if (blocked != null) { Toast.Show(blocked.ToUpperInvariant(), 3f); return false; }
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

        // 0.82.12: where the player last deployed (deploy reopens there, or at the nearest point if it was lost).
        internal static SpawnPoint LastDeployed;
        internal static SpawnPoint ChoiceSinceDeploy;   // a different point picked after that deploy

        // UX-04 journey counts: the deploy click that went through, and each confirmed spawn choice.
        [HarmonyLib.HarmonyPatch(typeof(LoadoutUi), nameof(LoadoutUi.OnDeployClick))]
        [HarmonyLib.HarmonyPostfix]
        static void Deployed(bool __runOriginal)
        {
            if (!__runOriginal) return;   // refused (tour, blocked, co-op wait) or waiting on the Respawn confirm
            DeployedAt = UnityEngine.Time.unscaledTime;
            var sp = MinimapUi.instance != null ? MinimapUi.instance.selectedSpawnPoint : null;
            if (sp != null) { LastDeployed = sp; ChoiceSinceDeploy = null; }
            UxJourney.Note("DEPLOY", "deploy screen" + (sp != null ? " at " + (Screens.LetterOf(sp) ?? sp.shortName) : " at default"));
        }

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.SelectSpawnPoint))]
        [HarmonyLib.HarmonyPostfix]
        static void Chosen(SpawnPoint __0)
        {
            if (__0 == null) return;
            UxJourney.Note("SPAWN", Screens.LetterOf(__0) ?? __0.shortName);
            if (UnityEngine.Time.unscaledTime - DeployedAt > 0.5f) ChoiceSinceDeploy = __0;
        }

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.PinToIngameScreen))]
        [HarmonyLib.HarmonyPrefix]
        static void ToIngame() => Screens.ZoomReset();

        [HarmonyLib.HarmonyPatch(typeof(MinimapUi), nameof(MinimapUi.PinToStrategyScreen))]
        [HarmonyLib.HarmonyPrefix]
        static void ToStrategy() => Screens.ZoomReset();
    }
}
