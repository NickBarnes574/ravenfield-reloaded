// Rebuilt deploy screen (part of Screens): the map in the centre with lettered spawn markers (zoom
// with LT/RT, Q/E or the mouse wheel), a deployment point list on the right with a panel for the
// selected point, the loadout as a column on the left (large gear spans two rows), a header with the
// mode, map, map list and score, and a DEPLOY bar that names the chosen spawn. RESPAWN (while alive)
// is red and asks first. Uses the game's own objects and calls (MinimapUi.SelectSpawnPoint, the slot
// buttons, the Deploy button), so team rules and the loadout fixes stay with the game.
// Text and layout math live in SpawnModel.cs (tested).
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

        class SpawnRow { public SpawnPoint sp; public Button btn; public Image bg, badge, stripe; public Text letter, name, info; public Transform marker; public SpawnFacts facts; }
        static readonly List<SpawnRow> rows = new List<SpawnRow>();
        static readonly Dictionary<SpawnPoint, string> letters = new Dictionary<SpawnPoint, string>();
        static readonly Dictionary<SpawnPoint, Text> markerLetters = new Dictionary<SpawnPoint, Text>();
        static Dictionary<SpawnPoint, Button> rowsFor;
        static GameObject listPanel;
        static RectTransform listContent;
        static Image ring;
        static Text deployTarget;
        static Font deployFont;
        static bool deployBuilt;
        static float deployRefreshAt;
        static List<RectTransform> slotOrder = new List<RectTransform>();   // the visible slot buttons, top to bottom
        static List<RectTransform> allSlots = new List<RectTransform>();
        static int slotLayoutKey = -1;
        static RectTransform loadoutCol, mapCol, loadoutCap, mapCap;
        static float colAspect = -1f;
        static Text scoreText, selName, selStatus, selVehicles;
        static Button deployBtn; static Text deployLabel;
        static bool deployAlive, deployAliveKnown;
        static RawImage loadoutGlyph, spawnGlyph;
        static string defaultSub;

        // Stacks the visible slot buttons in the left column (again whenever the set of visible ones changes).
        static void LayoutSlots()
        {
            int key = 0;
            for (int i = 0; i < allSlots.Count; i++) if (allSlots[i] != null && allSlots[i].gameObject.activeSelf) key |= 1 << i;
            if (key == slotLayoutKey) return;
            slotLayoutKey = key;
            slotOrder = allSlots.Where(r => r != null && r.gameObject.activeSelf).ToList();
            var lo = LoadoutUi.instance;
            var large = slotOrder.Select(r => lo != null && r == lo.largeGear2Button).ToList();
            var spans = SpawnModel.SlotRows(large);
            for (int i = 0; i < slotOrder.Count; i++)
                Stretch(slotOrder[i], new Vector2(0, 1f - spans[i].Value), new Vector2(1, 1f - spans[i].Key), new Vector2(0, 6), new Vector2(0, -6));
            LoadoutDiag.Log("deploy column: " + string.Join(", ", slotOrder.Select(r => r.name).ToArray()));
        }

        static void DeployReset()
        {
            rows.Clear(); letters.Clear(); markerLetters.Clear();
            ZoomReset();
            rowsFor = null; listPanel = null; listContent = null; ring = null; deployTarget = null;
            deployBuilt = false; slotOrder.Clear(); allSlots.Clear(); slotLayoutKey = -1;
            loadoutCol = mapCol = loadoutCap = mapCap = null; colAspect = -1f;
            scoreText = selName = selStatus = selVehicles = null; deployBtn = null; deployLabel = null; deployAliveKnown = false;
            loadoutGlyph = spawnGlyph = null; defaultSub = null;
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

        static void DeployBuild(Canvas cv, Font font)
        {
            var lo = LoadoutUi.instance;
            if (lo == null || lo.overrideLoadout != null || lo.overrideMinimap != null || MinimapUi.instance == null) return;
            if (lo.loadoutParent == null || lo.minimapParent == null || lo.loadoutContainer == null) return;
            deployFont = font;
            deployBuilt = true;

            if (loadoutTitle != null) loadoutTitle.text = "DEPLOY";
            defaultSub = "Choose a deployment point, check your loadout, then deploy.";
            if (loadoutSub != null) loadoutSub.text = defaultSub;

            // Score strip, top right (part of the header, so it hides with it under a weapon picker).
            var score = Make("RF Deploy Score", cv.transform);
            Place(score, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-64, -52), new Vector2(1100, 70));
            header.Add(score);
            scoreText = AddText(score, font, "", 20, FontStyle.Bold, Theme.Text, TextAnchor.UpperRight);

            // Left: loadout column.
            SaveRt(lo.loadoutParent);
            loadoutCol = lo.loadoutParent;
            SaveRt(lo.loadoutContainer);
            var lfit = lo.loadoutContainer.GetComponent<AspectRatioFitter>();
            if (lfit != null) { SaveBeh(lfit); lfit.enabled = false; }
            Stretch(lo.loadoutContainer, Vector2.zero, Vector2.one, new Vector2(48, 150), new Vector2(-12, -196));
            // All of the game's slot buttons, including the ones hidden right now: picking large gear swaps
            // gear 4 + 5 for one big button (and back), so the column is laid out again whenever that changes.
            allSlots = new[] { lo.primaryButton, lo.secondaryButton, lo.gear1Button, lo.gear2Button, lo.gear3Button, lo.largeGear2Button }
                .Where(r => r != null).ToList();
            // The mod's own grenade and binoculars slots, styled like a gear slot.
            var template = lo.gear1Button != null ? lo.gear1Button : allSlots.LastOrDefault();
            allSlots.AddRange(ExtraSlots.MakeButtons(template, created));
            foreach (var slot in allSlots)
            {
                SaveRt(slot);
                var img = slot.Find("Image") as RectTransform;
                if (img != null)
                {
                    SaveRt(img);
                    Stretch(img, new Vector2(0.4f, 0.1f), new Vector2(0.97f, 0.9f), Vector2.zero, Vector2.zero);
                    var im = img.GetComponent<Image>(); if (im != null) im.preserveAspect = true;
                }
                var txt = slot.Find("Text") as RectTransform;
                var t = txt != null ? txt.GetComponent<Text>() : null;
                if (t != null)
                {
                    SaveRt(txt); SaveText(t);
                    Stretch(txt, new Vector2(0, 0), new Vector2(0.42f, 0.55f), new Vector2(16, 8), new Vector2(0, 0));
                    t.alignment = TextAnchor.LowerLeft; t.resizeTextForBestFit = false; t.fontSize = 22;
                    t.horizontalOverflow = HorizontalWrapMode.Wrap;
                }
            }
            // Large gear takes slots 4 and 5: say so on its caption.
            var bigCap = lo.largeGear2Button != null ? lo.largeGear2Button.Find("RF Caption")?.GetComponent<Text>() : null;
            if (bigCap != null) bigCap.text = "LARGE GEAR   4 + 5";
            slotLayoutKey = -1;
            LayoutSlots();

            // Centre: the map, as big as fits.
            SaveRt(lo.minimapParent);
            mapCol = lo.minimapParent;
            Stretch(lo.minimapParent, new Vector2(0.27f, 0), new Vector2(0.71f, 1), new Vector2(24, 200), new Vector2(-24, -196));
            foreach (Transform ch in lo.minimapParent)
            {
                var f = ch.GetComponent<AspectRatioFitter>();
                if (f == null) continue;
                SaveFit(f); f.aspectMode = AspectRatioFitter.AspectMode.FitInParent; f.aspectRatio = 1f;
            }

            // Column captions: YOUR LOADOUT [X] and BATTLEFIELD.
            loadoutCap = Caption(lo.minimapParent.parent, "YOUR LOADOUT", out loadoutGlyph);
            mapCap = Caption(lo.minimapParent.parent, "BATTLEFIELD", out var noGlyph);
            if (noGlyph != null) Object.Destroy(noGlyph.gameObject);
            var legend = Make("Legend", mapCap, false);
            Stretch((RectTransform)legend.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-4, 0));
            AddText(legend, font, "LT RT  zoom", 15, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);

            // Right: deployment point list, with the selected point's panel under it.
            listPanel = Make("RF Spawn List", lo.minimapParent.parent);
            AddImage(listPanel, new Color(Skin.Panel.r, Skin.Panel.g, Skin.Panel.b, 0.9f), true);
            var head = Make("Header", listPanel.transform, false);
            Place(head, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(-20, -14), new Vector2(-80, 30));
            AddText(head, font, "DEPLOYMENT POINTS", 20, FontStyle.Bold, new Color(1, 1, 1, 0.85f), TextAnchor.UpperLeft);
            var hg = Make("Glyph", listPanel.transform, false);
            Place(hg, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -10), new Vector2(32, 32));
            spawnGlyph = hg.AddComponent<RawImage>(); spawnGlyph.raycastTarget = false;
            var vp = Make("Viewport", listPanel.transform, false);
            var vrt = (RectTransform)vp.transform;
            Stretch(vrt, Vector2.zero, Vector2.one, new Vector2(12, 176), new Vector2(-12, -54));
            vp.AddComponent<RectMask2D>();
            var vimg = vp.AddComponent<Image>(); vimg.color = new Color(0, 0, 0, 0.001f); // catches the scroll wheel
            var content = Make("Content", vp.transform, false);
            listContent = (RectTransform)content.transform;
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1); listContent.pivot = new Vector2(0.5f, 1);
            listContent.anchoredPosition = Vector2.zero; listContent.sizeDelta = Vector2.zero;
            var vl = content.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 8; vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = listPanel.AddComponent<ScrollRect>();
            sr.viewport = vrt; sr.content = listContent; sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 30f;

            var sel = Make("Selected", listPanel.transform, false);
            Stretch((RectTransform)sel.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 12), new Vector2(-12, 164));
            AddImage(sel, Theme.Alpha(Theme.Interactive, 0.9f), true);
            var cap = Make("Caption", sel.transform, false);
            Stretch((RectTransform)cap.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -34), new Vector2(-16, -10));
            AddText(cap, font, "SELECTED", 14, FontStyle.Bold, Skin.Accent, TextAnchor.UpperLeft);
            var sn = Make("Name", sel.transform, false);
            Stretch((RectTransform)sn.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -72), new Vector2(-16, -36));
            selName = AddText(sn, font, "", 26, FontStyle.Bold, Theme.Text, TextAnchor.UpperLeft);
            var ss = Make("Status", sel.transform, false);
            Stretch((RectTransform)ss.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -104), new Vector2(-16, -78));
            selStatus = AddText(ss, font, "", 17, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft);
            var sv = Make("Vehicles", sel.transform, false);
            Stretch((RectTransform)sv.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -146), new Vector2(-16, -108));
            selVehicles = AddText(sv, font, "", 16, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
            selVehicles.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Deploy bar: which spawn you'll deploy at.
            // (LoadoutUi.deployButton is the DEPLOYMENT tab; the real button is "Deploy Button".)
            var deploy = FindDeep(cv.transform, "Deploy Button");
            if (deploy != null)
            {
                deployBtn = deploy.GetComponent<Button>();
                deployLabel = lo.deployText;
                var dt = Make("RF Deploy Target", deploy);
                Stretch((RectTransform)dt.transform, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(-22, 0));
                deployTarget = AddText(dt, font, "", 18, FontStyle.Bold, new Color(0.07f, 0.07f, 0.08f, 0.85f), TextAnchor.MiddleRight);
            }
            colAspect = -1f;
            ApplyColumns();
            deployRefreshAt = 0f;
            DeployTick();
        }

        // A column caption with an optional button glyph after it.
        static RectTransform Caption(Transform parent, string text, out RawImage glyph)
        {
            var go = Make("RF Caption " + text, parent);
            var rt = (RectTransform)go.transform;
            AddText(go, deployFont, text, 18, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            var g = Make("Glyph", go.transform, false);
            Place(g, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(text.Length * 12 + 14, 0), new Vector2(28, 28));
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
            if (loadoutCol != null) Stretch(loadoutCol, new Vector2(0, 0), new Vector2(l, 1), Vector2.zero, Vector2.zero);
            if (mapCol != null) Stretch(mapCol, new Vector2(l, 0), new Vector2(r, 1), new Vector2(24, 200), new Vector2(-24, -196));
            if (listPanel != null) Stretch((RectTransform)listPanel.transform, new Vector2(r, 0), new Vector2(1, 1), new Vector2(12, 150), new Vector2(-48, -150));
            if (loadoutCap != null) Stretch(loadoutCap, new Vector2(0, 1), new Vector2(l, 1), new Vector2(48, -186), new Vector2(-12, -152));
            if (mapCap != null) Stretch(mapCap, new Vector2(l, 1), new Vector2(r, 1), new Vector2(24, -186), new Vector2(-24, -152));
        }

        static void DeployTick()
        {
            if (!deployBuilt || MinimapUi.instance == null || LoadoutUi.instance == null) return;
            var lo = LoadoutUi.instance;
            // Hidden while a weapon picker is up (the game hides the map then).
            bool mapShown = lo.minimapContainer == null || lo.minimapContainer.localScale.x > 0.5f;
            bool show = mapShown && !pickerOpen;
            if (listPanel != null && listPanel.activeSelf != show) listPanel.SetActive(show);
            if (mapCap != null && mapCap.gameObject.activeSelf != show) mapCap.gameObject.SetActive(show);
            if (loadoutCap != null && loadoutCap.gameObject.activeSelf != !pickerOpen) loadoutCap.gameObject.SetActive(!pickerOpen);
            ApplyColumns();
            UpdateDeployButton();

            var dict = MinimapUi.instance.minimapSpawnPointButton;
            if (dict == null) return;
            ExtraSlots.UpdateButtons();
            LayoutSlots();
            if (rowsFor != dict || rows.Count != dict.Count) BuildRows(dict);
            ZoomTick(show && LoadoutUi.IsOpen(), dict);
            if (Time.unscaledTime < deployRefreshAt) { UpdateSelection(dict); return; }
            deployRefreshAt = Time.unscaledTime + 0.25f;

            var pad = UiInput.UsingPad;
            if (loadoutGlyph != null) { loadoutGlyph.texture = pad ? Glyphs.Get("X") : null; loadoutGlyph.enabled = loadoutGlyph.texture != null; }
            if (spawnGlyph != null) { spawnGlyph.texture = pad ? Glyphs.Get("Y") : null; spawnGlyph.enabled = spawnGlyph.texture != null; }

            var pf = ReadFacts();
            if (loadoutSub != null) { var sub = SpawnModel.Subtitle(pf); loadoutSub.text = sub.Length > 0 ? sub : defaultSub; }
            if (scoreText != null) scoreText.text = string.Join("        ", SpawnModel.Score(pf).ToArray());

            int team = GameManager.PlayerTeam();
            bool canPick = MinimapUi.instance.playerCanSelectSpawnPoint;
            foreach (var r in rows)
            {
                if (r.sp == null) continue;
                bool active = r.sp.isActiveAndEnabled;
                if (r.btn.gameObject.activeSelf != active) r.btn.gameObject.SetActive(active);
                r.facts = Facts(r.sp, team);
                r.badge.color = ColorScheme.TeamColor(r.sp.owner);
                r.btn.interactable = canPick && SpawnModel.CanDeploy(r.facts);
                r.info.text = SpawnModel.Info(r.facts);
                r.info.color = r.facts.Contested ? Theme.Destructive : Theme.TextSecondary;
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
            if (deployLabel != null) deployLabel.color = alive ? Theme.Text : Theme.OnAccent;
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

        static void UpdateSelection(Dictionary<SpawnPoint, Button> dict)
        {
            var sel = Target();
            float t = Time.unscaledTime;
            foreach (var r in rows)
            {
                bool on = r.sp == sel;
                r.bg.color = new Color(1, 1, 1, on ? 0.13f : r.btn.interactable ? 0.06f : 0.025f);
                if (r.stripe.enabled != on) r.stripe.enabled = on;
                r.name.color = on ? Skin.Accent : (r.btn.interactable ? Color.white : new Color(1, 1, 1, 0.45f));
                // Markers keep their size on screen while the map is zoomed; contested ones pulse.
                if (r.marker != null)
                {
                    float m = 1.4f / Mathf.Max(1f, zoomCur);
                    if (r.facts != null && r.facts.Contested) m *= 1f + 0.18f * Mathf.Abs(Mathf.Sin(t * 4f));
                    r.marker.localScale = new Vector3(m, m, 1f);
                }
            }
            if (ring != null)
            {
                if (sel != null && dict.TryGetValue(sel, out var b) && b != null && b.gameObject.activeInHierarchy)
                {
                    if (ring.transform.parent != b.transform) { ring.transform.SetParent(b.transform, false); ring.transform.SetAsFirstSibling(); }
                    if (!ring.gameObject.activeSelf) ring.gameObject.SetActive(true);
                    float pulse = 1f + 0.08f * Mathf.Sin(t * 5f);
                    ring.transform.localScale = new Vector3(pulse, pulse, 1);
                }
                else if (ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
            }
            if (deployTarget != null)
                deployTarget.text = sel != null && letters.TryGetValue(sel, out var l) ? SpawnModel.Target(l, sel.shortName, deployAlive) : "";

            // Selected-location panel: the highlighted point, else the one you'd deploy at.
            if (selName == null) return;
            var shown = Focused(dict) ?? sel;
            var row = shown != null ? rows.FirstOrDefault(r => r.sp == shown) : null;
            if (row == null || row.facts == null)
            {
                selName.text = "No deployment point";
                selStatus.text = ""; selVehicles.text = "";
                return;
            }
            selName.text = letters[shown] + "  ·  " + shown.shortName.ToUpperInvariant();
            var chips = SpawnModel.Chips(row.facts);
            if (!SpawnModel.CanDeploy(row.facts)) chips.Add("can't deploy here");
            selStatus.text = string.Join("  ·  ", chips.ToArray());
            selStatus.color = row.facts.Contested ? Theme.Destructive : SpawnModel.CanDeploy(row.facts) ? Theme.Success : Theme.TextSecondary;
            selVehicles.text = SpawnModel.Vehicles(row.facts.Vehicles);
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
            foreach (var r in rows) if (r.marker != null) r.marker.localScale = new Vector3(1.4f, 1.4f, 1f);
        }

        static void BuildRows(Dictionary<SpawnPoint, Button> dict)
        {
            rowsFor = dict;
            foreach (var r in rows) if (r.btn != null) Object.Destroy(r.btn.gameObject);
            rows.Clear(); letters.Clear(); markerLetters.Clear();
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
                var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = 62;
                var bg = go.AddComponent<Image>(); bg.sprite = Skin.Round(); bg.type = Image.Type.Sliced; bg.color = new Color(1, 1, 1, 0.09f);
                var btn = go.AddComponent<Button>(); btn.targetGraphic = bg;
                var cb = Theme.Block(btn.colors, false); cb.disabledColor = Color.white; btn.colors = cb;
                var target = sp;
                btn.onClick.AddListener(() => { if (MinimapUi.instance != null && MinimapUi.instance.playerCanSelectSpawnPoint && target.owner == GameManager.PlayerTeam()) MinimapUi.SelectSpawnPoint(target); });

                var stripeGo = Make("Stripe", go.transform, false);
                Place(stripeGo, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(5, -14));
                var stripe = AddImage(stripeGo, Skin.Accent, true); stripe.enabled = false;
                var badgeGo = Make("Badge", go.transform, false);
                Place(badgeGo, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, 0), new Vector2(40, 40));
                var badge = AddImage(badgeGo, ColorScheme.TeamColor(sp.owner), false); badge.sprite = Skin.Knob();
                var letterGo = Make("Letter", badgeGo.transform, false);
                Stretch((RectTransform)letterGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var letter = AddText(letterGo, deployFont, letters[sp], 22, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                letter.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.6f);

                var nameGo = Make("Name", go.transform, false);
                Stretch((RectTransform)nameGo.transform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(66, 0), new Vector2(-10, -6));
                var name = AddText(nameGo, deployFont, sp.shortName.ToUpperInvariant(), 20, FontStyle.Bold, Color.white, TextAnchor.LowerLeft);
                var infoGo = Make("Info", go.transform, false);
                Stretch((RectTransform)infoGo.transform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(66, 6), new Vector2(-10, 0));
                var info = AddText(infoGo, deployFont, "", 15, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
                var row = new SpawnRow { sp = sp, btn = btn, bg = bg, badge = badge, stripe = stripe, letter = letter, name = name, info = info };
                rows.Add(row);

                // Letter on the map marker too, slightly bigger marker.
                var mb = dict[sp];
                if (mb != null)
                {
                    mb.transform.localScale = new Vector3(1.4f, 1.4f, 1f);
                    row.marker = mb.transform;
                    if (!scaled.Contains(mb.transform)) scaled.Add(mb.transform);
                    var ml = Make("RF Letter", mb.transform);
                    Place(ml, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 19), new Vector2(30, 22));
                    var mt = AddText(ml, deployFont, letters[sp], 17, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                    ml.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
                    markerLetters[sp] = mt;
                }
            }

            // Pulsing accent ring on the selected marker.
            var rg = new GameObject("RF Ring", typeof(RectTransform));
            created.Add(rg);
            ring = rg.AddComponent<Image>(); ring.sprite = Ring(); ring.color = Skin.Accent; ring.raycastTarget = false;
            ((RectTransform)rg.transform).sizeDelta = new Vector2(40, 40);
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
