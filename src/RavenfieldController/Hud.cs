// Reloaded infantry HUD (v0.54.0): health (bottom left), weapon + ammo + slot strip (bottom right) and the
// grenade / binoculars chips above it, and the squad panel above health (v0.54.1), on one uGUI canvas ("RF Hud"). On foot only: in a vehicle, dead, in
// deploy, pause or a Kit screen it hides and the game's own HUD comes back. Interface: Hud.ReloadedHud.
//
// The game's IngameUI elements PlayerHealth, WeaponInfo, SquadMemberInfo and SquadOrderLabel are hidden with IngameUI.HideElement while ours
// shows, and shown again when it doesn't. Facts are read every frame into one reused HudFacts; text is
// only rebuilt when a value changes (no per-frame allocation while nothing moves).
//
// v0.54.1: Spec Ops objectives (the game's ObjectiveUi, normally only while the scoreboard key is held,
// which has no controller button) also show while the map is open, with their lines to the map.
//
// v0.54.3: objectives bar, top center (score, Battle armies left, one lettered team-colored dot per capture
// point, letters as on the deploy screen) for Battle and Point Match, whose own score banner (the game
// mode's canvas) hides while ours shows; other modes keep their banner. Capture progress under it replaces
// the game's FlagCaptureProgress element in every mode. Both step aside while the map is open, and both stay
// up in vehicles (v0.54.6), where the rest of our HUD hides.
using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Hud
    {
        static ConfigEntry<bool> enabled;
        public static bool Enabled => enabled != null && enabled.Value;

        // ---------- layout settings (v0.55) ----------
        static ConfigEntry<HudPreset> preset;
        static readonly ConfigEntry<bool>[] showE = new ConfigEntry<bool>[HudLayout.Count];
        static readonly ConfigEntry<int>[] opacityE = new ConfigEntry<int>[HudLayout.Count];
        static readonly ConfigEntry<int>[] scaleE = new ConfigEntry<int>[HudLayout.Count];
        static ConfigEntry<int> hudScale, hudOpacity, safeArea;
        static bool applying, layoutDirty = true;

        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Hud", "ReloadedHud", true, "Show the Reloaded infantry HUD (health, weapon, ammo, grenade and binoculars) on foot. Off = the game's own HUD. Vehicles keep the game's HUD for now.");
            preset = c.Bind("Hud", "HudPreset", HudPreset.Standard, "Which HUD elements show. Minimal: ammo only (prompts and hitmarker when needed). Standard: everything. Custom: your own choice below. (Detailed, the same as Standard, is stored as Standard.)");
            hudScale = c.Bind("Hud", "HudScale", 100, new ConfigDescription("Size of the whole HUD.", new AcceptableValueRange<int>(75, 150)));
            hudOpacity = c.Bind("Hud", "HudOpacity", 85, new ConfigDescription("How solid the HUD panel backgrounds are.", new AcceptableValueRange<int>(0, 100)));
            safeArea = c.Bind("Hud", "SafeArea", 0, new ConfigDescription("Extra margin from the screen edges, in percent of the screen (for TVs that cut the edges off).", new AcceptableValueRange<int>(0, 10)));
            vehicleDetail = c.Bind("Hud", "VehicleHud", VehicleHudDetail.Minimal, "Vehicle HUD. Minimal: vehicle health and, in armed seats, the weapon. Detailed: also speed, altitude and climb in aircraft (speed only on the ground). Warnings always show.");
            quiet = c.Bind("Hud", "QuietPanels", true, "Spec Ops: the objective and squad panels fade out when nothing has changed for a few seconds. News, the squad button or the map brings them back. At the controls of a helicopter in first person the squad panel does this in every mode.");
            for (int i = 0; i < HudLayout.Count; i++)
            {
                string k = HudLayout.Keys[i], n = HudLayout.Names[i];
                showE[i] = c.Bind("Hud", "Show" + k, true, "Show " + n.ToLowerInvariant() + ".");
                opacityE[i] = c.Bind("Hud", k + "Opacity", 100, new ConfigDescription(n + ": opacity.", new AcceptableValueRange<int>(20, 100)));
                scaleE[i] = c.Bind("Hud", k + "Scale", 100, new ConfigDescription(n + ": size, on top of the HUD scale.", new AcceptableValueRange<int>(50, 150)));
                showE[i].SettingChanged += ElementChanged; opacityE[i].SettingChanged += ElementChanged; scaleE[i].SettingChanged += ElementChanged;
            }
            // UX-02: Detailed was always identical to Standard (HudLayout.Shows); normalize once, without touching the elements.
            if (preset.Value == HudPreset.Detailed)
            {
                applying = true;
                try { preset.Value = HudPreset.Standard; } finally { applying = false; }
                Plugin.Log.LogInfo("[Settings] HUD preset Detailed is the same as Standard: stored as Standard");
            }
            preset.SettingChanged += PresetChanged;
            hudScale.SettingChanged += (s, e) => layoutDirty = true;
            hudOpacity.SettingChanged += (s, e) => layoutDirty = true;
            safeArea.SettingChanged += (s, e) => layoutDirty = true;
        }

        static void PresetChanged(object sender, EventArgs e)
        {
            layoutDirty = true;
            if (applying || preset.Value == HudPreset.Custom) return;
            applying = true;
            try
            {
                for (int i = 0; i < HudLayout.Count; i++)
                {
                    showE[i].Value = HudLayout.Shows(preset.Value, (HudElement)i);
                    opacityE[i].Value = 100; scaleE[i].Value = 100;
                }
            }
            finally { applying = false; }
        }

        static void ElementChanged(object sender, EventArgs e)
        {
            layoutDirty = true;
            if (applying) return;
            var show = new bool[HudLayout.Count]; var op = new int[HudLayout.Count]; var sc = new int[HudLayout.Count];
            for (int i = 0; i < HudLayout.Count; i++) { show[i] = showE[i].Value; op[i] = opacityE[i].Value; sc[i] = scaleE[i].Value; }
            var p = HudLayout.Detect(preset.Value, show, op, sc);
            if (p == preset.Value) return;
            applying = true;
            try { preset.Value = p; } finally { applying = false; }
        }

        static bool Shown(HudElement e) => showE[(int)e] == null || showE[(int)e].Value;
        static float ElementAlpha(HudElement e) => Shown(e) ? HudLayout.Fraction(opacityE[(int)e] != null ? opacityE[(int)e].Value : 100) : 0f;
        static float ElementScale(HudElement e) => HudLayout.Scale(scaleE[(int)e] != null ? scaleE[(int)e].Value : 100, hudScale != null ? hudScale.Value : 100);

        static void Fade(GameObject go, float alpha, float scale)
        {
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) { cg = go.AddComponent<CanvasGroup>(); cg.blocksRaycasts = false; cg.interactable = false; }
            cg.alpha = alpha;
            go.transform.localScale = new Vector3(scale, scale, 1f);
        }

        // Applies the layout settings to the built HUD (and the game's hitmarker). Runs when a setting changed.
        static void ApplyLayout()
        {
            layoutDirty = false;
            var size = ((RectTransform)root.transform).rect.size;
            if (size.x < 1f) { layoutDirty = true; return; }   // canvas not laid out yet: next frame
            int sa = safeArea != null ? safeArea.Value : 0;
            float ix = HudLayout.SafeInset(sa, size.x), iy = HudLayout.SafeInset(sa, size.y);
            safe.offsetMin = new Vector2(ix, iy); safe.offsetMax = new Vector2(-ix, -iy);
            var back = Backing;
            foreach (var b in backings) if (b != null) b.color = back;
            var glass = Glass;
            foreach (var g in glasses) if (g != null) g.color = glass;

            float sO = ElementScale(HudElement.Objectives);
            ApplyClusterLayout();
            Fade(capturePanel, ElementAlpha(HudElement.Objectives), sO);
            Objectives.ApplyLayout(Shown(HudElement.Objectives), HudLayout.Fraction(opacityE[(int)HudElement.Objectives] != null ? opacityE[(int)HudElement.Objectives].Value : 100), sO);
            Fade(promptChip, ElementAlpha(HudElement.Prompts), ElementScale(HudElement.Prompts));
            Fade(flight.Go, ElementAlpha(HudElement.Weapon), ElementScale(HudElement.Weapon));
            markedUi = null;   // re-style the hitmarker with the new opacity / scale
        }

        // ---------- Settings preview (v0.55.1) ----------
        static GUIStyle previewLabel;

        // Element a HUD setting key belongs to ("ShowHealth", "HealthOpacity" -> Health), -1 = a global setting.
        static int ElementOfKey(string key)
        {
            for (int i = 0; i < HudLayout.Count; i++)
            {
                string k = HudLayout.Keys[i];
                if (key == "Show" + k || key == k + "Opacity" || key == k + "Scale") return i;
            }
            return -1;
        }

        static void PFill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = o; }
        static void POutline(Rect r, Color c, float t)
        {
            PFill(new Rect(r.x, r.y, r.width, t), c); PFill(new Rect(r.x, r.yMax - t, r.width, t), c);
            PFill(new Rect(r.x, r.y, t, r.height), c); PFill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }
        static void PDashed(Rect r, Color c)
        {
            const float dash = 6f, gap = 4f;
            for (float x = r.x; x < r.xMax; x += dash + gap) { float w = Mathf.Min(dash, r.xMax - x); PFill(new Rect(x, r.y, w, 1), c); PFill(new Rect(x, r.yMax - 1, w, 1), c); }
            for (float y = r.y; y < r.yMax; y += dash + gap) { float h = Mathf.Min(dash, r.yMax - y); PFill(new Rect(r.x, y, 1, h), c); PFill(new Rect(r.xMax - 1, y, 1, h), c); }
        }

        // A live miniature of the HUD layout (positions, sizes, visibility, opacity, safe area) in the
        // Settings description pane; the element of the focused row gets the Accent focus outline.
        public static void DrawPreview(Rect box, string key)
        {
            if (previewLabel == null) previewLabel = new GUIStyle(ImguiKit.Label) { fontSize = TS.SmallStatus - 4, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
            const float W = 1920f, H = 1080f;
            float pad = Tokens.Space.M, sc = Mathf.Min((box.width - 2 * pad) / W, (box.height - 2 * pad) / H);
            var scr = new Rect(box.center.x - W * sc / 2, box.center.y - H * sc / 2, W * sc, H * sc);
            POutline(scr, Theme.TextDisabled, 1);
            int focus = ElementOfKey(key);
            bool hudOn = Enabled;

            int sa = safeArea != null ? safeArea.Value : 0;
            float sx = HudLayout.SafeInset(sa, W), sy = HudLayout.SafeInset(sa, H);
            var safeR = new Rect(sx, sy, W - 2 * sx, H - 2 * sy);
            if (sa > 0 || key == "SafeArea") PDashed(Map(scr, sc, safeR), key == "SafeArea" ? Theme.Accent : Theme.TextSecondary);
            if (!hudOn) { GUI.Label(scr, "Reloaded HUD off", previewLabel); return; }

            float gap = Tokens.Metrics.CardGap;
            float sH = ElementScale(Shown(HudElement.Health) ? HudElement.Health : HudElement.Squad), sW = ElementScale(HudElement.Weapon), sO = ElementScale(HudElement.Objectives);
            float sP = ElementScale(HudElement.Prompts), sM = ElementScale(HudElement.Hitmarker);
            var rects = new Rect[HudLayout.Count];
            // Squad and health share one housing (here with two rows of soldiers), weapon and vehicle systems the other.
            float leftW = HudFrameModel.Width(HousingKind.Housing, LeftW), rightW = HudFrameModel.Width(HousingKind.Housing, RightW);
            float bodyH = HealthH + HudFrameModel.Bottom(HousingKind.Housing), squadH = 2f * HudCell.H + HudFrameModel.Top(HousingKind.Housing), gunH = HudFrameModel.Height(HousingKind.Housing, WeaponH + SlotsH);
            rects[(int)HudElement.Health] = new Rect(safeR.x + Inset, safeR.yMax - Inset - bodyH * sH, leftW * sH, bodyH * sH);
            rects[(int)HudElement.Squad] = new Rect(safeR.x + Inset, safeR.yMax - Inset - (bodyH + squadH) * sH, leftW * sH, squadH * sH);
            rects[(int)HudElement.Weapon] = new Rect(safeR.xMax - Inset - rightW * sW, safeR.yMax - Inset - gunH * sW, rightW * sW, gunH * sW);
            rects[(int)HudElement.Extras] = new Rect(safeR.xMax - Inset - rightW * sW, safeR.yMax - Inset - (gunH + HudCell.H) * sW, rightW * sW, HudCell.H * sW);
            float sC = ElementScale(HudElement.Compass);
            rects[(int)HudElement.Compass] = new Rect(W / 2 - ClusterModel.CompassMinW / 2f * sC, safeR.y + TopInset, ClusterModel.CompassMinW * sC, (ClusterModel.CompassH + 2f * ClusterModel.Border) * sC);   // compass part of the cluster
            rects[(int)HudElement.Objectives] = new Rect(W / 2 - ClusterModel.CompassMinW / 2f * sO, safeR.y + TopInset + (ClusterModel.CompassH + 2f * ClusterModel.Border) * sC, ClusterModel.CompassMinW * sO, (ClusterModel.RowH + gap + CaptureH) * sO);   // score row + capture panel
            rects[(int)HudElement.Prompts] = new Rect(W / 2 - 150f * sP, safeR.yMax - PromptY - 44f * sP, 300f * sP, 44f * sP);
            rects[(int)HudElement.Hitmarker] = new Rect(W / 2 - 16f * sM, H / 2 - 16f * sM, 32f * sM, 32f * sM);

            for (int i = 0; i < HudLayout.Count; i++)
            {
                bool shown = showE[i] == null || showE[i].Value;
                var r = Map(scr, sc, rects[i]);
                if (!shown)
                {
                    if (i == focus) PDashed(r, Theme.Accent);   // hidden but being edited: where it would be
                    continue;
                }
                float a = HudLayout.Fraction(opacityE[i] != null ? opacityE[i].Value : 100);
                if (i == (int)HudElement.Hitmarker)
                {
                    var tc = Theme.TextPrimary; tc.a = a;
                    float c = r.width * 0.3f;
                    PFill(new Rect(r.x, r.y, c, 2), tc); PFill(new Rect(r.xMax - c, r.y, c, 2), tc); PFill(new Rect(r.x, r.yMax - 2, c, 2), tc); PFill(new Rect(r.xMax - c, r.yMax - 2, c, 2), tc);
                }
                else
                {
                    var bc = Backing; bc.a *= a; PFill(r, bc);
                    var lc = Theme.TextSecondary; lc.a = a;
                    var old = GUI.color; GUI.color = lc; GUI.Label(r, HudLayout.Names[i], previewLabel); GUI.color = old;
                }
                if (i == focus) POutline(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Theme.Accent, 2);
            }
            // Spec Ops mission panel settings: where the panel sits (top left, typical 4-objective list).
            if (key != null && key.StartsWith("Mission"))
            {
                var mr = Map(scr, sc, new Rect(safeR.x + Inset, safeR.y + Inset, HudFrameModel.Width(HousingKind.Housing, Objectives.PanelW) * sO, HudFrameModel.Height(HousingKind.Housing, 4f * HudCell.H) * sO));
                var bc = Backing; PFill(mr, bc);
                var old = GUI.color; GUI.color = Theme.TextSecondary; GUI.Label(mr, "Spec Ops objectives", previewLabel); GUI.color = old;
                POutline(new Rect(mr.x - 2, mr.y - 2, mr.width + 4, mr.height + 4), Theme.Accent, 2);
            }
        }

        static Rect Map(Rect scr, float sc, Rect r) => new Rect(scr.x + r.x * sc, scr.y + r.y * sc, r.width * sc, r.height * sc);

        // ---------- facts (adapter) ----------
        static readonly HudFacts facts = new HudFacts();

        static void Read(HudFacts f)
        {
            var a = LocalPlayer.actor;
            f.Alive = a != null && !a.dead && IngameUI.instance != null && IngameUI.IsVisible();
            // In a match with the player's HUD on (the game hides IngameUI while dead, so use its HUD toggle then).
            f.InMatch = a != null && GameModeBase.activeGameMode != null && GameManager.instance != null && GameManager.instance.playerUIEnabled
                && (f.Alive || a.dead);
            f.OnFoot = f.Alive && !a.IsSeated();
            f.Seated = f.Alive && a.IsSeated();
            if (f.Seated) { ReadSeated(f, a); ReadSquad(f); f.MapOpen = MapOpen(); return; }
            if (!f.OnFoot) { f.MapOpen = f.Alive && MapOpen(); return; }
            f.Health = a.health; f.MaxHealth = a.maxHealth > 0f ? a.maxHealth : 100f;
            ReadWeapon(f, a.activeWeapon != null ? a.activeWeapon.GetActiveSubWeapon() : null);
            ReadSlots(f, a);
            var g = ExtraSlots.GrenadeOn && a.weapons.Length > ExtraSlots.GrenadeSlot ? a.weapons[ExtraSlots.GrenadeSlot] : null;
            f.Grenade = g != null ? g.displayName : null; grenadeArt = ArtOf(g);
            f.GrenadeCount = g == null ? 0 : g.HasInfiniteSpareAmmo() || g.ammo < 0 || g.spareAmmo < 0 ? -1 : g.ammo + g.spareAmmo;
            var b = ExtraSlots.BinocularsOn && a.weapons.Length > ExtraSlots.BinocularSlot ? a.weapons[ExtraSlots.BinocularSlot] : null;
            f.Binoculars = b != null ? b.displayName : null;
            f.MapOpen = MapOpen();
            ReadSquad(f);
        }

        // The weapon panel's facts from one weapon (on foot: the active sub-weapon; seated: the seat's mounted one).
        internal static void ReadWeapon(HudFacts f, Weapon w)
        {
            if (w != null)
            {
                f.Weapon = w.displayName ?? "";
                f.Mag = w.ammo; f.Spare = w.spareAmmo; f.InfiniteSpare = w.HasInfiniteSpareAmmo();
                f.MagSize = w.configuration != null ? w.configuration.ammo : 0;
                f.Auto = w.configuration != null && w.configuration.auto;
                f.Burst = GunKit.BurstSize(w);
                f.Silenced = Silencers.IsSilenced(w);
                var sightOwner = w.useParentWeaponSightModes && w.parentWeapon != null ? w.parentWeapon : w;
                f.Sight = sightOwner.GetSightModeIndex() >= 0 ? sightOwner.GetSightMode().name : null;
                f.Reloading = w.reloading && w.configuration != null && !w.configuration.advancedReload;
                f.ReloadProgress = f.Reloading ? w.GetReloadProgress() : 0f;
            }
            else { f.Weapon = ""; f.Mag = 0; f.MagSize = 0; f.Spare = 0; f.InfiniteSpare = false; f.Silenced = false; f.Sight = null; f.Reloading = false; }
        }

        // Pictures of the weapons in the slots. slotNames = a vehicle's own weapons, which have none: their names instead.
        static readonly Sprite[] slotArt = new Sprite[5], shownArt = new Sprite[5];
        static Sprite grenadeArt; static bool slotNames, shownSlotNames, shownSlotKeys;
        static Sprite ArtOf(Weapon w)
        {
            if (w == null) return null;
            try { return w.weaponEntry != null ? WeaponPicker.SpriteOf(w.weaponEntry) : w.uiSprite; } catch { return null; }
        }

        static void ReadSlots(HudFacts f, Actor a)
        {
            var root = a.activeWeapon;
            while (root != null && root.parentWeapon != null) root = root.parentWeapon;
            f.ActiveSlot = -1; slotNames = false;
            for (int i = 0; i < f.Slots.Length; i++)
            {
                var s = i < a.weapons.Length ? a.weapons[i] : null;
                f.Slots[i] = s != null ? s.displayName : null; slotArt[i] = ArtOf(s);
                if (s != null && s == root) f.ActiveSlot = i;
            }
        }

        static void ReadSquad(HudFacts f)
        {
            var sq = LocalPlayer.controller != null ? LocalPlayer.squad : null;
            f.SquadCount = sq != null && sq.aiMembers != null ? sq.aiMembers.Count : 0;
            if (f.SquadCount > 0)
            {
                f.SquadOrder = (int)IngameUI.GetPlayerOrderState(sq);
                f.SquadPosts = SquadTactics.PanelState(); f.SquadOnShot = SquadTactics.OnMyShot;
                int n = HudModel.SquadShown(f);
                for (int i = 0; i < n; i++)
                {
                    var m = sq.aiMembers[i] != null ? sq.aiMembers[i].actor : null;
                    squadActors[i] = m;
                    f.SquadHealth[i] = m != null ? m.health : 0f;
                    f.SquadDead[i] = m == null || m.dead;
                    f.SquadMax[i] = m != null ? m.maxHealth : 100f;
                }
            }
        }
        static readonly Actor[] squadActors = new Actor[HudModel.MaxSquadShown];

        static readonly FieldInfo opennessField = AccessTools.Field(typeof(MinimapUi), "minimapOpenness");
        // The in-game map (View / the map key) is sliding in or open.
        public static bool MapOpen()
        {
            var mm = MinimapUi.instance;
            if (mm == null || opennessField == null) return false;
            try { return (float)opennessField.GetValue(mm) > 0f; } catch { return false; }
        }

        // ---------- objectives bar facts (v0.54.3) ----------
        static readonly BarFacts bar = new BarFacts();
        static readonly FieldInfo battleArmies = AccessTools.Field(typeof(BattleMode), "remainingBattalions");
        static readonly FieldInfo battleTickets = AccessTools.Field(typeof(BattleMode), "tickets");
        static readonly FieldInfo pointBlue = AccessTools.Field(typeof(PointMatch), "blueScore");
        static readonly FieldInfo pointRed = AccessTools.Field(typeof(PointMatch), "redScore");
        static float barReadAt;
        struct Flag { public string Letter; public int Owner; public bool Contested; public CapturePoint Cp; }
        static readonly List<Flag> flagList = new List<Flag>();
        static readonly Comparison<Flag> byLetter = (x, y) =>
        {
            int lx = x.Letter == null ? 99 : x.Letter.Length, ly = y.Letter == null ? 99 : y.Letter.Length;
            return lx != ly ? lx.CompareTo(ly) : string.CompareOrdinal(x.Letter, y.Letter);
        };

        internal static void ReadBarNow(BarFacts f) { barReadAt = 0f; ReadBar(f); }

        static void ReadBar(BarFacts f)
        {
            var a = LocalPlayer.actor;
            var cp = a != null && !a.dead ? a.GetCurrentCapturePoint() : null;
            f.PlayerTeam = a != null ? a.team : 0;
            f.InPoint = cp != null;
            if (cp != null)
            {
                f.CanCapture = cp.canCapture; f.PointContested = cp.isContested;
                f.PointOwner = cp.owner; f.Pending = cp.pendingOwner; f.Dominant = cp.dominantTeam; f.Control = cp.control;
                f.PointName = cp.shortName; f.PointLetter = Screens.LetterOf(cp);
            }

            // Score and ownership move slowly: four times a second is plenty.
            if (Time.unscaledTime < barReadAt) { MarkHere(f, cp); return; }
            barReadAt = Time.unscaledTime + 0.25f;
            var mode = GameModeBase.activeGameMode;
            f.Bar = mode is BattleMode || mode is PointMatch;
            f.Score[0] = f.Score[1] = -1; f.Reserve[0] = f.Reserve[1] = -1;
            try
            {
                if (mode is BattleMode bm)
                {
                    if (battleTickets != null && battleTickets.GetValue(bm) is int[] t && t.Length == 2) { f.Score[0] = t[0]; f.Score[1] = t[1]; }
                    if (battleArmies != null && battleArmies.GetValue(bm) is int[] r && r.Length == 2) { f.Reserve[0] = r[0]; f.Reserve[1] = r[1]; }
                }
                else if (mode is PointMatch pm && pointBlue != null && pointRed != null)
                {
                    f.Score[0] = (int)pointBlue.GetValue(pm); f.Score[1] = (int)pointRed.GetValue(pm);
                }
            }
            catch (Exception e) { Plugin.Log.LogDebug("[Hud] score: " + e.Message); f.Score[0] = f.Score[1] = -1; }

            flagList.Clear();
            var am = ActorManager.instance;
            if (f.Bar && am != null && am.spawnPoints != null)
                foreach (var sp in am.spawnPoints)
                {
                    var c = sp as CapturePoint;
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    flagList.Add(new Flag { Letter = Screens.LetterOf(c), Owner = c.owner, Contested = c.isContested, Cp = c });
                    if (flagList.Count == BarFacts.MaxFlags) break;
                }
            flagList.Sort(byLetter);
            f.Flags = flagList.Count;
            for (int i = 0; i < flagList.Count; i++) { f.Letter[i] = flagList[i].Letter; f.Owner[i] = flagList[i].Owner; f.Contested[i] = flagList[i].Contested; }
            if (FixtureFlags > 0 && f.Bar) Fixture(f, FixtureFlags);
            MarkHere(f, cp);
        }

        // Developer capture fixture (HudShots): n synthetic objectives, Eagle / neutral / Raven thirds, one contested.
        // Pictures only; never written anywhere and cleared when the capture run ends.
        static readonly string[] fixtureLetters = new string[BarFacts.MaxFlags];
        static void Fixture(BarFacts f, int n)
        {
            n = Math.Min(n, BarFacts.MaxFlags);
            f.Flags = n;
            for (int i = 0; i < n; i++)
            {
                if (fixtureLetters[i] == null) fixtureLetters[i] = i < 26 ? ((char)('A' + i)).ToString() : "A" + (char)('A' + i - 26);
                f.Letter[i] = fixtureLetters[i];
                f.Owner[i] = i < n * 5 / 12 ? 0 : i < n * 7 / 12 ? -1 : 1;
                f.Contested[i] = i == n / 2;
            }
            if (f.Score[0] < 0) f.Score[0] = 312;
            if (f.Score[1] < 0) f.Score[1] = 288;
        }

        static void MarkHere(BarFacts f, CapturePoint cp)
        {
            f.Here = -1;
            if (cp == null) return;
            for (int i = 0; i < f.Flags && i < flagList.Count; i++) if (flagList[i].Cp == cp) { f.Here = i; return; }
        }

        // ---------- view ----------
        static GameObject root;
        static CanvasGroup group;
        static bool stockHidden;
        static Text healthNum, weaponName, mode, mag, spare, grenadeLabel;
        static Image healthFill, magFill, grenadeIcon;
        static HudDamage healthDamage;
        static LayoutElement magLe;
        static GameObject grenadeCell;
        static RectTransform slotRow;
        // Two housings (Nick 27 Dec 2026, "Rugged housings"): bottom left the squad over your own health (seated: the vehicle's),
        // bottom right the vehicle's systems over the weapon and its slots. Each part keeps its own show and opacity setting;
        // a housing takes its size from Health or Weapon (Squad's, when Health is hidden).
        static HudHousing left, right;
        static GameObject squadPart, healthPart, weaponPart, slotPart;
        static CanvasGroup leftGroup, rightGroup, leftBand;
        static GameObject orders;
        static int shownFoot = -1;
        static readonly SquadCell[] cells = new SquadCell[HudModel.MaxSquadShown];
        static readonly GameObject[] squadLines = new GameObject[HudModel.MaxSquadShown / HudModel.SquadPerRow + HudModel.SquadPerRow];
        class SquadCell { public HudCell C; public string Icon, Name, Status; public float Health = -1f; public bool Dead, Low; }
        static int shownSquad = -1;
        static string shownLeftTitle;

        // Game action prompt + hitmarker (v0.54.8).
        static GameObject promptChip;
        static RectTransform promptRow;
        static Text promptLabel;
        static int shownPromptVersion = -1;
        static bool shownPromptOn;
        internal static bool PromptShowing { get { return OwnsPrompts && shownPromptOn; } }
        public static bool OwnsPrompts => root != null && root.activeSelf;
        static IngameUI markedUi;
        static Texture stockHitmarker;
        static Texture2D ticks;

        // Objectives bar + capture panel (v0.54.3).
        static GameObject barPanel, capturePanel;
        static Text scoreL, scoreR, reserveL, reserveR, captureLabel;
        static Image captureFill;
        static RectTransform dotRow;
        class Dot { public GameObject Go; public Image Ring, Fill; public Text Letter; public string L; public int Owner = -2; public int Ring_ = -1; }
        static readonly Dot[] dots = new Dot[BarFacts.MaxFlags];
        static int shownScoreL = int.MinValue, shownScoreR = int.MinValue, shownResL = int.MinValue, shownResR = int.MinValue, shownFlags = -1, shownPending = -2;
        static string shownCapture;
        static bool shownWarn, shownCaptureOn;
        const float PromptY = 300f;                    // wireframe: interaction prompt ~35% up from the bottom, below the crosshair
        const float BarH = 64f, DotSize = 36f, CaptureW = 400f, CaptureH = 48f;   // Nick 2026-12-08: larger than the wireframe's 28 px dots
        static int scoreDigits;
        static GameModeBase fitFor;

        // Cached shown values: texts change only when these do.
        static int shownHealth = int.MinValue, shownMag = int.MinValue, shownSpare = int.MinValue, shownSlot = -2, shownGrenades = int.MinValue, shownMagSize = -1;
        static bool shownLow, shownInf, shownAuto, shownSilenced;
        static string shownWeapon, shownSight, shownGrenadeName;
        static readonly string[] shownSlots = new string[5];

        const float Inset = Tokens.Space.XXL;          // HUD margin from the screen edge (spec: stable anchors)
        // Contents of the two housings (canvas units at 1080p, approved pictures docs/ux/hud-pda-style): squad cells and rows
        // are HudCell.H high.
        const float LeftW = 390f, RightW = 310f, HealthH = 54f, WeaponH = 72f, SlotsH = 41f, GrenadeW = 98f;
        // Panel backing: Surface at the HUD opacity setting (default = the HudBacking token, 85%).
        internal static Color PanelBacking => Backing;   // radio comms (v0.67.5) uses the same HUD backing
        static Color Backing => Theme.Hex(Tokens.Colors.Surface, hudOpacity != null ? HudLayout.Fraction(hudOpacity.Value) : Tokens.Opacity.HudBacking);
        // Glass of the housings: darker than a plain panel, the same opacity setting.
        internal static Color Glass => Theme.Alpha(Theme.Background, Backing.a);
        static readonly System.Collections.Generic.List<Image> glasses = new System.Collections.Generic.List<Image>();
        static HudHousing Housing(string name, Transform parent, HousingKind kind, Vector2 anchor, Vector2 pos, string title)
        {
            var b = HudHousing.Make(name, parent, kind, anchor, pos, Glass, title);
            glasses.Add(b.Glass);
            return b;
        }
        static readonly System.Collections.Generic.List<Image> backings = new System.Collections.Generic.List<Image>();
        static RectTransform safe;

        public static void Tick()
        {
            if (Enabled) Read(facts); else facts.OnFoot = facts.Alive = facts.InMatch = false;
            if (facts.InMatch) ReadBar(bar);
            // The mode's own score banner gives way to our bar whenever the player is alive (on foot or seated:
            // the bar and capture panel stay up in vehicles; the rest is on-foot only until the vehicle HUD).
            // Dead (kill cam, waiting to deploy) the bar stays too; the deploy screen hides the banner itself.
            ModeBanner.Hide("hud", Enabled && facts.InMatch && bar.Bar);
            bool show = Enabled && facts.InMatch && !SkyView.Up && !Kit.AnyOpen && !LoadoutUi.IsOpen()
                && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen());
            StyleHitmarker();
            if (show && root == null) Build();
            if (root != null && layoutDirty) ApplyLayout();
            Show(show);
            CockpitHud(Enabled && facts.Seated);
            if (show) Refresh(facts);
            TickQuiet(show);
            Objectives.Tick(show, show && MapOpen());
        }

        // Spec Ops: the squad and objective panels go away while nothing changes. A look at the map, the pause menu, the squad
        // button (LB) or Tab brings both back.
        static ConfigEntry<bool> quiet;
        internal static bool QuietOn => (quiet == null || quiet.Value) && GameModeBase.activeGameMode is SpecOpsMode;
        internal static bool QuietAsked { get; private set; }
        static readonly QuietPanel squadQuiet = new QuietPanel();
        static readonly SquadNews squadNews = new SquadNews();
        static void TickQuiet(bool show)
        {
            QuietAsked = !show || Plugin.WheelOpen || Plugin.Pad.Held(Btn.LB) || Plugin.Pad.Held(Btn.Back) || Input.GetKey(SquadTactics.Key) || Objectives.Held;
            bool critical;
            if (squadNews.Changed(facts, out critical)) squadQuiet.Wake();
            float a = squadQuiet.Step(Time.unscaledDeltaTime, QuietOn || quiet.Value && VehicleSights.ShowsFlight,      // over a pilot's instruments in every mode
                critical || QuietAsked);
            if (show && left != null) { LayoutLeft(facts, a); LayoutRight(facts); }
        }

        // The part of a panel's opacity its housing doesn't already have.
        static float Within(float part, float housing) => housing > 0f ? part / housing : 0f;
        static void Size(HudHousing b, HudElement e)
        {
            float s = ElementScale(e);
            if (!Mathf.Approximately(b.Rt.localScale.x, s)) b.Rt.localScale = new Vector3(s, s, 1f);
        }
        static void Active(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }
        static CanvasGroup Group(GameObject go) { var g = go.AddComponent<CanvasGroup>(); g.blocksRaycasts = false; g.interactable = false; return g; }

        // Bottom left, from the ground up: your health or the vehicle, then the squad. quietA = the squad's QuietPanel: when it
        // leaves, the housing closes down to the part that stays.
        static void LayoutLeft(HudFacts f, float quietA)
        {
            bool here = (f.OnFoot || f.Seated) && !So05Drones.Piloting, body = here && Shown(HudElement.Health), squad = here && f.SquadCount > 0 && Shown(HudElement.Squad);
            float bodyH = !body ? 0f : f.Seated ? VehicleH : HealthH, rowsH = HudModel.SquadRows(f) * HudCell.H;
            float room = squad ? HudFrameModel.PartRoom(quietA) : 0f;
            bool open = squad && room > 0.01f;
            Active(left.Go, body || open);
            if (!body && !open) return;
            Size(left, body ? HudElement.Health : HudElement.Squad);
            Active(squadPart, open);
            var rt = (RectTransform)squadPart.transform;
            rt.anchoredPosition = new Vector2(0f, body ? bodyH + 1f : 0f); rt.sizeDelta = new Vector2(0f, rowsH);
            left.Size(LeftW, body ? bodyH + room * (rowsH + 1f) : rowsH);
            float aS = squad ? ElementAlpha(HudElement.Squad) : 0f, aH = body ? ElementAlpha(HudElement.Health) : 0f, all = body ? Mathf.Max(aH, aS * room) : aS * quietA;
            float part = body ? HudFrameModel.PartAlpha(quietA) : 1f;
            leftGroup.alpha = all;
            squadGroup.alpha = body ? Within(aS * part, all) : 1f;
            leftBand.alpha = squad ? part : 0f;
            healthGroup.alpha = vehicleGroup.alpha = Within(aH, all);
            string title = HudModel.LeftTitle(f, squad && room > 0.5f);
            if (title != shownLeftTitle) { shownLeftTitle = title; left.Title.text = title; }
        }
        static CanvasGroup squadGroup, healthGroup, weaponGroup;

        // Bottom right: the vehicle's systems, the weapon, its slots. The map slides over it: then it steps aside.
        // Both panels are away while you look through a drone: they would lie over its own readings.
        static void LayoutRight(HudFacts f)
        {
            bool on = !f.MapOpen && !So05Drones.Piloting, gun = on && Shown(HudElement.Weapon) && (f.OnFoot || f.Seated && f.SeatWeapon), slots = gun && slotRowOn;
            bool systems = on && f.Seated && chipCount > 0 && Shown(HudElement.Extras);
            Active(right.Go, gun || systems);
            if (!gun && !systems) return;
            Size(right, HudElement.Weapon);
            Active(weaponPart, gun); Active(slotPart, slots); Active(chipPart, systems); Active(chipLine, systems && gun);
            float h = (gun ? WeaponH : 0f) + (slots ? SlotsH : 0f), top = systems ? HudCell.H + (gun ? 1f : 0f) : 0f;
            HudCell.At(weaponPart, 0f, top, RightW, WeaponH);
            HudCell.At(slotPart, 0f, top + WeaponH, RightW, SlotsH);
            right.Size(RightW, h + top);
            float aW = gun ? ElementAlpha(HudElement.Weapon) : 0f, aE = systems ? ElementAlpha(HudElement.Extras) : 0f, all = Mathf.Max(aW, aE);
            rightGroup.alpha = all; weaponGroup.alpha = Within(aW, all); chipGroup.alpha = Within(aE, all);
            string title = gun ? "WEAPON" : "SYSTEMS";
            if (right.Title.text != title) right.Title.text = title;
        }
        static bool slotRowOn;

        static IngameUI stockUi;
        static readonly IngameUI.UIElement[] Replaced =
        {
            IngameUI.UIElement.PlayerHealth, IngameUI.UIElement.WeaponInfo,
            IngameUI.UIElement.SquadMemberInfo, IngameUI.UIElement.SquadOrderLabel,
            IngameUI.UIElement.VehicleInfo,   // v0.56: our vehicle panel (only ever shown seated)
        };
        static bool captureHidden;

        static void Show(bool on)
        {
            if (root != null && root.activeSelf != on) root.SetActive(on);
            // Stock health/weapon panels stay hidden whenever we own the on-foot HUD (also under pause and
            // menus, so they don't flash back); seated, dead or switched off, the game's come back.
            var ui = IngameUI.instance;
            if (ui == null) { stockUi = null; stockHidden = false; return; }
            if (ui != stockUi) { stockUi = ui; stockHidden = false; captureHidden = false; }   // a new level starts with all elements shown
            bool hideCapture = Enabled && facts.Alive;   // our capture panel works seated too
            if (hideCapture != captureHidden)
            {
                captureHidden = hideCapture;
                if (hideCapture) IngameUI.HideElement(IngameUI.UIElement.FlagCaptureProgress); else IngameUI.ShowElement(IngameUI.UIElement.FlagCaptureProgress);
            }
            bool hide = Enabled && (facts.OnFoot || facts.Seated);
            if (hide != stockHidden)
            {
                stockHidden = hide;
                foreach (var e in Replaced) { if (hide) IngameUI.HideElement(e); else IngameUI.ShowElement(e); }
            }
        }

        static GameObject Panel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = Kit.Child(name, parent);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            backings.Add(Kit.Img(go, Backing, true));
            return go;
        }

        static Image Bar(Transform parent, Vector2 offMin, Vector2 offMax, Color fill)
        {
            return HudCell.Bar(parent, offMin, offMax, fill);
        }

        static void Build()
        {
            root = Kit.MakeCanvas("RF Hud", 5);   // under every Kit screen (20+) and the splash
            UnityEngine.Object.Destroy(root.GetComponent<GraphicRaycaster>());   // never takes clicks
            group = root.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
            backings.Clear(); glasses.Clear();
            // Everything sits in a safe-area box (inset by the SafeArea setting).
            var safeGo = Kit.Child("Safe", root.transform);
            Kit.Fill(safeGo, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            safe = (RectTransform)safeGo.transform;
            var t = safe.transform;
            float pad = Tokens.Metrics.CardPadding;

            // Bottom left: the squad, then you (or your vehicle, BuildVehicle).
            left = Housing("RF Hud Left", t, HousingKind.Housing, new Vector2(0, 0), new Vector2(Inset, Inset), "");
            leftGroup = Group(left.Go); leftBand = Group(left.Band.gameObject);
            // The button that gives orders: LB (squad call / hold = squad wheel), on the keyboard the wheel's own key.
            orders = Kit.Child("Orders", left.Band);
            var ol = orders.AddComponent<HorizontalLayoutGroup>(); ol.spacing = Tokens.Space.S; ol.childAlignment = TextAnchor.MiddleRight;
            ol.childControlWidth = ol.childControlHeight = true; ol.childForceExpandWidth = ol.childForceExpandHeight = false;
            PromptView.Make((RectTransform)orders.transform, "LB|" + SquadTactics.Key, null, 22);   // spec: compact inline glyph 22-26
            Kit.Txt(Kit.Child("Label", orders.transform), "Orders", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);
            left.AddLamp(Theme.Warning);

            var hp = healthPart = Bottom("Health", left.Face, HealthH); healthGroup = Group(hp);
            PartIcon(hp.transform, Icons.Get("user"), 24f);
            PartText(hp.transform, "You", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, 5f);
            PartText(hp.transform, "Health", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, 25f);
            healthNum = PartNumber(hp.transform);
            healthFill = Bar(hp.transform, new Vector2(HudCell.TextX, 4), new Vector2(-HudCell.Right, 4 + HudCell.BarH), Theme.TextPrimary);
            healthDamage = new HudDamage(healthFill, healthNum);

            squadPart = Bottom("Squad", left.Face, 0f); squadGroup = Group(squadPart);
            float cw = LeftW / HudModel.SquadPerRow;
            for (int i = 0; i < cells.Length; i++)
            {
                var c = new SquadCell { C = HudCell.Make("Member " + (i + 1), squadPart.transform, 22f, false, 38f, 6f) };
                HudCell.At(c.C.Go, i % HudModel.SquadPerRow * cw, i / HudModel.SquadPerRow * HudCell.H, cw, HudCell.H);
                c.C.Go.SetActive(false);
                cells[i] = c;
            }
            for (int i = 0; i < squadLines.Length; i++) squadLines[i] = HudCell.Line1(squadPart.transform, 0f, 0f, 1f, 1f);

            // Bottom right: the vehicle's systems (BuildVehicle), the weapon, its slots.
            right = Housing("RF Hud Right", t, HousingKind.Housing, new Vector2(1, 0), new Vector2(-Inset, Inset), "WEAPON");
            rightGroup = Group(right.Go);
            var wp = weaponPart = Kit.Child("Weapon", right.Face); weaponGroup = Group(wp);
            HudCell.At(wp, 0f, 0f, RightW, WeaponH);
            weaponName = Kit.Label(wp.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(HudCell.Right, -34), new Vector2(-130, -5));
            mode = Kit.Label(wp.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(HudCell.Right, -58), new Vector2(-130, -34));
            KitFitLabel.Attach(weaponName); KitFitLabel.Attach(mode);
            var ammoRow = Kit.Child("Ammo", wp.transform);
            Kit.Fill(ammoRow, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-220, -62), new Vector2(-HudCell.Right, -2));
            var hl = ammoRow.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childAlignment = TextAnchor.MiddleRight;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            mag = Kit.Txt(Kit.Child("Mag", ammoRow.transform), "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight);
            magLe = mag.gameObject.AddComponent<LayoutElement>();
            spare = Kit.Txt(Kit.Child("Spare", ammoRow.transform), "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight);
            TitleFont.Apply(spare);   // one font for both counts
            magFill = Bar(wp.transform, new Vector2(HudCell.Right, 5), new Vector2(-HudCell.Right, 5 + HudCell.BarH), Theme.TextPrimary);

            slotPart = Kit.Child("Slots", right.Face);
            HudCell.At(slotPart, 0f, WeaponH, RightW, SlotsH);
            HudCell.Line1(slotPart.transform, 6f, 0f, RightW - 12f, 1f);
            slotRow = (RectTransform)Kit.Place(Kit.Child("Weapons", slotPart.transform), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -1f)).transform;
            // Grenades: always at the right end, with their own button.
            grenadeCell = Kit.Child("Grenades", slotPart.transform);
            HudCell.At(grenadeCell, RightW - GrenadeW, 1f, GrenadeW, SlotsH - 1f);
            var gl = grenadeCell.AddComponent<HorizontalLayoutGroup>(); gl.spacing = Tokens.Space.XS; gl.childAlignment = TextAnchor.MiddleCenter;
            gl.childControlWidth = gl.childControlHeight = true; gl.childForceExpandWidth = gl.childForceExpandHeight = false;
            PromptView.Make((RectTransform)grenadeCell.transform, "RB|" + ExtraSlots.GrenadeKey, null, 22);
            var gi = Kit.Child("Picture", grenadeCell.transform);
            var gle = gi.AddComponent<LayoutElement>(); gle.preferredWidth = gle.preferredHeight = 26;
            grenadeIcon = gi.AddComponent<Image>(); grenadeIcon.preserveAspect = true; grenadeIcon.raycastTarget = false;
            grenadeLabel = Kit.Txt(Kit.Child("Label", grenadeCell.transform), "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
            grenadeCell.SetActive(false);

            // Objectives bar + compass: one top-center cluster (Arcade HUD revision, HudCluster.cs).
            BuildCluster(t);

            // Capture progress, under the bar: CAPTURING C · Farm, and the control bar in the capturing team's color.
            capturePanel = Panel("RF Hud Capture", t, new Vector2(0.5f, 1), new Vector2(0, -(Tokens.Space.L + BarH + Tokens.Metrics.CardGap)), new Vector2(CaptureW, CaptureH));
            captureLabel = Kit.Label(capturePanel.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -30), new Vector2(-pad, -4));
            captureFill = Bar(capturePanel.transform, new Vector2(pad, 8), new Vector2(-pad, 13), Theme.TeamNeutral);
            capturePanel.SetActive(false);

            // The game's action prompts (fire mode, C4, respawn, loadout, map triggers), lower center like the wireframe.
            promptChip = Kit.Child("RF Hud Prompt", t);
            var prt = (RectTransform)promptChip.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0); prt.anchoredPosition = new Vector2(0, PromptY); prt.sizeDelta = new Vector2(0, 44);
            backings.Add(Kit.Img(promptChip, Backing, true));
            var pl = promptChip.AddComponent<HorizontalLayoutGroup>(); pl.spacing = Tokens.Space.S; pl.childAlignment = TextAnchor.MiddleCenter;
            pl.padding = new RectOffset(10, 14, 6, 6);   // same padding as the grenade / binoculars chips
            pl.childControlWidth = pl.childControlHeight = true; pl.childForceExpandWidth = pl.childForceExpandHeight = false;
            promptChip.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var pr = Kit.Child("Glyphs", promptChip.transform);
            promptRow = (RectTransform)pr.transform;
            var prl = pr.AddComponent<HorizontalLayoutGroup>(); prl.spacing = Tokens.Space.XS; prl.childAlignment = TextAnchor.MiddleCenter;
            prl.childControlWidth = prl.childControlHeight = true; prl.childForceExpandWidth = prl.childForceExpandHeight = false;
            promptLabel = Kit.Txt(Kit.Child("Label", promptChip.transform), "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
            promptChip.SetActive(false);

            BuildVehicle(t);

            // Spec Ops mission panel and notifications (Objectives.cs), in the same safe-area box.
            Objectives.Build(t, go => { var img = Kit.Img(go, Backing, true); backings.Add(img); return img; }, (name, parent, anchor, pos, title) => Housing(name, parent, HousingKind.Housing, anchor, pos, title));
            layoutDirty = true;
        }

        // Pieces of the wide parts (your health, the vehicle): an icon, two lines, a big number at the right.
        static GameObject Bottom(string name, Transform parent, float h)
        {
            var go = Kit.Child(name, parent); var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(0f, h);
            return go;
        }
        static Image PartIcon(Transform parent, Sprite s, float size)
        {
            var go = Kit.Place(Kit.Child("Icon", parent), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2((HudCell.TextX - size) / 2f, -size / 2f + 2f), new Vector2((HudCell.TextX + size) / 2f, size / 2f + 2f));
            var i = go.AddComponent<Image>(); i.sprite = s; i.enabled = s != null; i.color = Theme.TextPrimary; i.preserveAspect = true; i.raycastTarget = false;
            return i;
        }
        static Text PartText(Transform parent, string s, int size, FontStyle style, Color c, float y)
            => Kit.Label(parent, s, size, style, c, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(HudCell.TextX, -y - 22f), new Vector2(-100f, -y));
        static Text PartNumber(Transform parent)
            => Kit.Label(parent, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-110f, 8f), new Vector2(-HudCell.Right, 0f));

        // A capture point: team-colored disc with a dark letter (as on the deploy map), on a ring that shows
        // where the player stands (TextPrimary) or that the point is contested (Warning, static).
        static Dot MakeDot(Transform parent)
        {
            var d = new Dot { Go = Kit.Child("Flag", parent) };
            var le = d.Go.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = DotSize + 6;
            d.Ring = d.Go.AddComponent<Image>(); d.Ring.sprite = Skin.Knob(); d.Ring.raycastTarget = false; d.Ring.enabled = false;
            var fill = Kit.Child("Fill", d.Go.transform);
            Kit.Fill(fill, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
            d.Fill = fill.AddComponent<Image>(); d.Fill.sprite = Skin.Knob(); d.Fill.raycastTarget = false;
            d.Letter = Kit.Label(fill.transform, "", TS.Secondary, FontStyle.Bold, Theme.OnMarker, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            d.Go.SetActive(false);
            return d;
        }

        static void Refresh(HudFacts f)
        {
            RefreshBar(bar, f.MapOpen);
            RefreshPrompt();
            // On foot: health + weapon + extras. Seated (v0.56): vehicle panel + mounted weapon + vehicle chips
            // (+ flight readouts in aircraft). Dead: only the bar and capture panel.
            int foot = f.OnFoot ? 1 : f.Seated ? 2 : 0;
            if (foot != shownFoot)
            {
                shownFoot = foot;
                healthDamage.Reset(); vehDamage.Reset();
                healthPart.SetActive(f.OnFoot);
                SeatedMode(f.Seated);
                shownSquad = -1; shownSlot = -2;
            }
            if (f.Seated) { RefreshSeated(f); return; }
            if (!f.OnFoot) { Active(left.Go, false); Active(right.Go, false); return; }

            int h = (int)Mathf.Max(1f, f.Health);
            bool low = HudModel.HealthLow(f);
            if (h != shownHealth || low != shownLow)
            {
                shownHealth = h; shownLow = low;
                healthNum.text = HudModel.HealthText(f.Health);
                healthFill.color = low ? Theme.Danger : Theme.TextPrimary;
            }
            healthFill.fillAmount = HudModel.HealthFraction(f);
            healthDamage.Tick(healthFill.fillAmount, low);   // also the number's color
            RefreshWeapon(f);

            RefreshSquad(f);
        }

        // The bar keeps one width all match: scores are sized for at least three digits (more if the match
        // starts higher), never shrinking as tickets run down.
        static void FitScores(int digits)
        {
            if (digits <= scoreDigits) return;
            scoreDigits = digits;
            // Score slots are as wide as the widest score so far (probe of 8s), so the badges never shift as it counts.
            string keep = scoreL.text; scoreL.text = new string('8', digits);
            scoreSlotW = Mathf.Ceil(scoreL.preferredWidth) + 2f;
            scoreL.text = keep;
            planFlags = -1;
        }

        static int Digits(int n) => n < 10 ? 1 : n < 100 ? 2 : n < 1000 ? 3 : n < 10000 ? 4 : 5;

        static string shownPromptKey;

        // The game's own prompt when it shows one, else what Use would do here (seat, ladder), on foot only.
        static void RefreshPrompt()
        {
            var g = KeyboardGlyphGenerator.instance;
            string spec = null, label = null;
            if (g != null && !KeyboardGlyphGenerator.IsHidden() && !string.IsNullOrEmpty(GamePromptPatches.Label))
            {
                if (GamePromptPatches.Version == shownPromptVersion && shownPromptOn) return;
                shownPromptVersion = GamePromptPatches.Version;
                spec = GamePrompt.Spec(GamePromptPatches.Kind, GamePromptPatches.B1.ToString(), GamePromptPatches.B2.ToString(), KeyFor(GamePromptPatches.B1));
                label = GamePromptPatches.Label;
            }
            else
            {
                shownPromptVersion = -1;
                if (facts.OnFoot && !facts.MapOpen)
                {
                    ReadInteract(interact);
                    label = Revive.Prompt ?? Beacon.Prompt ?? RadarSabotage.Prompt ?? DroneJammers.Prompt ?? SquadMortar.Prompt ?? InteractModel.Label(interact);
                    if (label != null) spec = GamePrompt.Spec(GamePromptKind.Single, "Use", null, KeyFor(SteelInput.KeyBinds.Use));
                    else if ((label = Knife.Prompt) != null) spec = GamePrompt.Spec(GamePromptKind.Single, "Kick", null, KeyFor(SteelInput.KeyBinds.Kick));
                    else if ((label = Grapnel.Prompt) != null) spec = Grapnel.Holds ? GamePrompt.Spec(GamePromptKind.Single, "Fire", null, KeyFor(SteelInput.KeyBinds.Fire)) : GamePrompt.Spec(GamePromptKind.Single, "Aim", null, KeyFor(SteelInput.KeyBinds.Aim));
                }
            }
            bool on = label != null;
            if (on != shownPromptOn) { shownPromptOn = on; promptChip.SetActive(on); }
            if (!on) { shownPromptKey = null; return; }
            string key = spec + "\n" + label;
            if (key == shownPromptKey) return;
            shownPromptKey = key;
            Kit.Clear(promptRow);
            PromptView.Make(promptRow, spec, null, 26);   // spec: compact inline glyph 22-26
            promptLabel.text = label;
        }

        static readonly InteractFacts interact = new InteractFacts();
        static readonly FieldInfo hoverSeatField = AccessTools.Field(typeof(FpsActorController), "useRayHoverSeat");
        static float ladderAt;
        static bool nearLadder;

        static void ReadInteract(InteractFacts f)
        {
            var a = LocalPlayer.actor; var pc = LocalPlayer.controller;
            f.OnLadder = a != null && a.IsOnLadder();
            Seat seat = null;
            try { if (pc != null && hoverSeatField != null) seat = hoverSeatField.GetValue(pc) as Seat; } catch { }
            f.LookSeat = seat != null && seat.vehicle != null && !seat.vehicle.dead && a != null && a.CanEnterSeat();
            if (f.LookSeat)
            {
                f.Vehicle = seat.vehicle.name; f.Driver = seat.IsDriverSeat();
                f.Gunner = !f.Driver && SeatCapsModel.OffensiveSlots(SeatCaps.Mounted(seat, out _)).Length > 0;   // horns don't make a gunner
                f.Locked = seat.vehicle.isLocked;
                var occ = seat.occupant;
                f.TakenByFriend = occ != null && occ != a && occ.team == a.team;
                f.TakenByEnemy = occ != null && occ.team != a.team;
            }
            // Ladders: the game's own test (TryGetOnLadder), ten times a second.
            if (Time.unscaledTime >= ladderAt)
            {
                ladderAt = Time.unscaledTime + 0.1f;
                nearLadder = !f.OnLadder && a != null && a.CanEnterSeat() && pc != null && pc.fpCamera != null && LadderAhead(pc.fpCamera.transform);
            }
            f.NearLadder = nearLadder;
        }

        // Ladder derives from an A* Pathfinding type the build doesn't reference: reached by reflection.
        static readonly Type ladderType = AccessTools.TypeByName("Ladder");
        static readonly FieldInfo laddersField = AccessTools.Field(typeof(ActorManager), "ladders");
        static readonly MethodInfo closestMethod = ladderType != null ? AccessTools.Method(ladderType, "GetClosestPositionTo") : null;
        static readonly object[] closestArgs = new object[1];

        static bool LadderAhead(Transform cam)
        {
            var am = ActorManager.instance;
            if (am == null || laddersField == null || closestMethod == null) return false;
            var list = laddersField.GetValue(am) as System.Collections.IEnumerable;
            if (list == null) return false;
            Vector3 pos = cam.position, fwd = cam.forward;
            foreach (var o in list)
            {
                var ladder = o as Component;
                if (ladder == null) continue;
                closestArgs[0] = pos;
                Vector3 p = (Vector3)closestMethod.Invoke(ladder, closestArgs);
                if (Vector3.Dot(p - pos, fwd) <= 0f || Vector3.Distance(pos, p) >= 3f) continue;
                // PathToLadderIsClear: same line and layer mask as the game.
                RaycastHit hit;
                if (Physics.Linecast(pos, p - ladder.transform.forward * 0.4f, out hit, 2232321) && hit.collider.GetComponentInParent(ladderType) != ladder) continue;
                return true;
            }
            return false;
        }

        // The player's keyboard / mouse binding for a game action, as a KeyCode name (or the game's own label).
        internal static string KeyFor(SteelInput.KeyBinds b)
        {
            try
            {
                var gd = SteelInput.GetBindingGlyph(b, false);
                if (gd.isKeyCode) return gd.keyCode == KeyCode.None ? null : gd.keyCode.ToString();
                return string.IsNullOrEmpty(gd.label) ? "Mouse" : gd.label;
            }
            catch { return null; }
        }

        // Hitmarker: the game's own (timing, sound, Options toggle) drawn as four short ticks in TextPrimary.
        static void StyleHitmarker()
        {
            var ui = IngameUI.instance;
            if (ui == null || ui.hitmarker == null) { markedUi = null; return; }
            bool want = Enabled;
            if (want && ui != markedUi)
            {
                markedUi = ui; if (ui.hitmarker.texture != ticks || ticks == null) stockHitmarker = ui.hitmarker.texture;
                if (ticks == null) ticks = MakeTicks();
                ui.hitmarker.texture = ticks;
                var hc = Theme.TextPrimary; hc.a = ElementAlpha(HudElement.Hitmarker); ui.hitmarker.color = hc;
                float hs = ElementScale(HudElement.Hitmarker); ui.hitmarker.rectTransform.localScale = new Vector3(hs, hs, 1f);
            }
            else if (!want && ui == markedUi)
            {
                ui.hitmarker.texture = stockHitmarker; ui.hitmarker.color = Color.white;   // the game's own tint
                ui.hitmarker.rectTransform.localScale = Vector3.one;
                markedUi = null;
            }
        }

        // 64 px: four diagonal ticks from radius 12 to 28, 4 px wide (wireframe hitmarker), antialiased.
        static Texture2D MakeTicks()
        {
            const int N = 64; const float c = 31.5f, r0 = 12f, r1 = 28f, half = 2f;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = Mathf.Abs(x - c), dy = Mathf.Abs(y - c);
                    float along = (dx + dy) * 0.70710678f, across = Mathf.Abs(dx - dy) * 0.70710678f;
                    float a = Mathf.Clamp01(half + 0.5f - across) * Mathf.Clamp01(along - r0 + 0.5f) * Mathf.Clamp01(r1 + 0.5f - along);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply();
            return tex;
        }

        static void RefreshBar(BarFacts b, bool mapOpen)
        {
            RefreshCluster(b, facts);

            string label = mapOpen ? null : BarModel.CaptureLabel(b);
            bool capOn = label != null;
            if (capOn != shownCaptureOn) { shownCaptureOn = capOn; capturePanel.SetActive(capOn); }
            if (!capOn) { shownCapture = null; return; }
            bool warn = BarModel.CaptureWarn(b);
            if (label != shownCapture || warn != shownWarn)
            {
                shownCapture = label; shownWarn = warn;
                captureLabel.text = label;
                captureLabel.color = warn ? Theme.Warning : Theme.TextPrimary;
            }
            if (b.Pending != shownPending) { shownPending = b.Pending; captureFill.color = Screens.TeamColorOf(b.Pending); }
            captureFill.fillAmount = BarModel.CaptureFraction(b);
        }

        // Weapon panel contents (on foot, and the mounted weapon when seated).
        static void RefreshWeapon(HudFacts f)
        {
            if (!ReferenceEquals(f.Weapon, shownWeapon) || !ReferenceEquals(f.Sight, shownSight) || f.Auto != shownAuto || f.Silenced != shownSilenced || f.MagSize != shownMagSize)
            {
                shownWeapon = f.Weapon; shownSight = f.Sight; shownAuto = f.Auto; shownSilenced = f.Silenced; shownMagSize = f.MagSize;
                KitFitLabel.SetText(weaponName, f.Weapon ?? "");
                KitFitLabel.SetText(mode, HudModel.ModeText(f));
                shownMag = int.MinValue;
            }
            if (f.Mag != shownMag)
            {
                if (shownMag != int.MinValue && f.Mag < shownMag) HudMotion.Tick(mag);
                shownMag = f.Mag;
                mag.text = HudModel.MagText(f);
                // The count keeps its width while its digits change, so the reserve beside it stays put.
                magLe.minWidth = f.Mag >= 0 ? TitleModel.NumberWidth(HudModel.MagDigits(f), TitleFont.Size(TS.Display)) : -1f;
                mag.color = HudModel.MagEmpty(f) ? Theme.Danger : HudModel.MagLow(f) ? Theme.Warning : Theme.TextPrimary;
            }
            if (f.Spare != shownSpare || f.InfiniteSpare != shownInf)
            {
                shownSpare = f.Spare; shownInf = f.InfiniteSpare;
                spare.text = HudModel.SpareText(f);
            }
            // The bar shows the magazine, and fills up while you reload.
            magFill.fillAmount = f.Reloading ? f.ReloadProgress : HudModel.MagFraction(f);
            var bc = f.Reloading ? Theme.TextSecondary : HudModel.MagLow(f) ? Theme.Warning : Theme.TextPrimary;
            if (magFill.color != bc) magFill.color = bc;
            RefreshSlots(f);
        }

        // The slots: pictures on foot, names in a vehicle, both with their number while the keyboard is in use (more than three
        // vehicle weapons: numbers only). The one in hand is lighter and underlined.
        static void RefreshSlots(HudFacts f)
        {
            bool gOn = f.OnFoot && f.Grenade != null, keys = !UiInput.UsingPad;
            bool changed = f.ActiveSlot != shownSlot || keys != shownSlotKeys || slotNames != shownSlotNames || gOn != grenadeCell.activeSelf;
            int n = 0;
            for (int i = 0; i < f.Slots.Length; i++)
            {
                if (!string.IsNullOrEmpty(f.Slots[i])) n++;
                if (!ReferenceEquals(f.Slots[i], shownSlots[i]) || slotArt[i] != shownArt[i]) { changed = true; shownSlots[i] = f.Slots[i]; shownArt[i] = slotArt[i]; }
            }
            slotRowOn = n > 0 || gOn;
            if (gOn && (f.GrenadeCount != shownGrenades || !ReferenceEquals(f.Grenade, shownGrenadeName)))
            {
                shownGrenades = f.GrenadeCount; shownGrenadeName = f.Grenade;
                grenadeLabel.text = HudModel.GrenadeShort(f);
                grenadeLabel.color = f.GrenadeCount == 0 ? Theme.TextDisabled : Theme.TextPrimary;
                grenadeIcon.sprite = grenadeArt != null ? grenadeArt : Icons.Get("bomb");
                grenadeIcon.color = Theme.White(f.GrenadeCount == 0 ? 0.4f : 1f);
            }
            if (!changed) return;
            shownSlot = f.ActiveSlot; shownSlotKeys = keys; shownSlotNames = slotNames;
            grenadeCell.SetActive(gOn);
            Kit.Clear(slotRow);
            float room = RightW - (gOn ? GrenadeW : 0f), w = slotNames ? room / Mathf.Max(1, n) : HudModel.SlotWidth(n, room), x = 0f, h = SlotsH - 1f;
            for (int i = 0; i < f.Slots.Length; i++)
            {
                if (string.IsNullOrEmpty(f.Slots[i])) continue;
                bool on = i == f.ActiveSlot, number = keys || slotNames && n > 3;
                var go = Kit.Child("Slot " + (i + 1), slotRow);
                HudCell.At(go, x, 0f, w, h);
                if (x > 0f) HudCell.Line1(slotRow, x, 6f, 1f, h - 12f);
                x += w;
                if (on)
                {
                    var bk = Kit.Place(Kit.Child("Held", go.transform), Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f));
                    Kit.Round(Kit.Img(bk, Theme.Interactive, false), 4f);   // the glass's own inner corner
                    var ul = Kit.Place(Kit.Child("Underline", go.transform), Vector2.zero, new Vector2(1, 0), new Vector2(10f, 2f), new Vector2(-10f, 2f + HudCell.BarH));
                    Kit.Img(ul, Theme.TextPrimary, false);
                }
                var c = on ? Theme.TextPrimary : Theme.TextSecondary;
                var art = slotNames ? null : slotArt[i];
                float at = Tokens.Space.S;
                if (number)
                {
                    bool only = slotNames ? n > 3 : false;
                    Kit.Label(go.transform, (i + 1).ToString(), TS.SmallStatus, FontStyle.Bold, c, only ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(only ? 0f : at, 2f), Vector2.zero);
                    if (only) continue;
                    at += 12f;
                }
                if (art != null)
                {
                    var im = Kit.Place(Kit.Child("Picture", go.transform), Vector2.zero, Vector2.one, new Vector2(at - 2f, 7f), new Vector2(-6f, -5f)).AddComponent<Image>();
                    im.sprite = art; im.preserveAspect = true; im.raycastTarget = false; im.color = Theme.White(on ? 1f : 0.7f);
                }
                else
                    KitFitLabel.Attach(Kit.Label(go.transform, f.Slots[i], slotNames ? TS.Secondary : TS.SmallStatus, on ? FontStyle.Bold : FontStyle.Normal, c, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(at, 4f), new Vector2(-4f, 0f)));
            }
        }

        static void RefreshSquad(HudFacts f)
        {
            if (f.SquadCount <= 0) { shownSquad = -1; return; }
            int n = HudModel.SquadShown(f);
            if (f.SquadCount != shownSquad)
            {
                shownSquad = f.SquadCount;
                for (int i = 0; i < cells.Length; i++) cells[i].C.Go.SetActive(i < n);
                SquadHairlines(squadLines, n, LeftW);
            }
            bool hurt = false;
            for (int i = 0; i < n; i++) hurt |= BindMember(cells[i], f, i, squadActors[i]);
            bool ordersOn = UiInput.UsingPad || SquadTactics.Key != KeyCode.None;
            Active(orders, ordersOn); Active(left.Lamp.gameObject, hurt);
        }

        // Hairlines: under every row (the last one over your own part), between the soldiers of a row.
        static void SquadHairlines(GameObject[] lines, int n, float width)
        {
            int rows = (n + HudModel.SquadPerRow - 1) / HudModel.SquadPerRow, k = 0; float cw = width / HudModel.SquadPerRow;
            foreach (var l in lines) l.SetActive(false);
            for (int r = 1; r <= rows; r++, k++) { lines[k].SetActive(true); HudCell.At(lines[k], 6f, r * HudCell.H, width - 12f, 1f); }
            for (int c = 1; c < Mathf.Min(n, HudModel.SquadPerRow); c++, k++)
            {
                int tall = (n - c - 1) / HudModel.SquadPerRow + 1;     // rows with somebody right of this line
                lines[k].SetActive(true); HudCell.At(lines[k], c * cw, 6f, 1f, tall * HudCell.H - 12f);
            }
        }

        // One squad member in a cell; true = badly hurt (HUD and pause menu).
        static bool BindMember(SquadCell c, HudFacts f, int i, Actor a)
        {
            bool dead = f.SquadDead[i], low = HudModel.MemberCritical(f.SquadHealth[i], dead);
            string icon = dead ? c.Icon ?? TacticalArt.Art("map-infantry") : SquadRoles.IconOf(a) ?? TacticalArt.Art("map-infantry");
            if (icon != c.Icon) { c.Icon = icon; c.C.Icon.sprite = Icons.Get(icon); c.C.Icon.enabled = c.C.Icon.sprite != null; }
            string name = a != null ? a.name : "";
            if (!ReferenceEquals(name, c.Name) && name != c.Name) { c.Name = name; KitFitLabel.SetText(c.C.Name, name); }
            var post = a != null ? SquadTactics.PostOf(a) : null;
            string status = HudModel.MemberStatus(f.SquadHealth[i], dead, a != null && a.IsSeated(), post != null ? post.Kind : (PostKind?)null, post != null && post.InPlace, f.SquadOrder);
            if (status != c.Status) { c.Status = status; KitFitLabel.SetText(c.C.Line, status); }
            float hp = HudModel.MemberFraction(f.SquadHealth[i], f.SquadMax[i], dead);
            if (!Mathf.Approximately(hp, c.Health) || dead != c.Dead || low != c.Low)
            {
                c.Health = hp; c.Dead = dead; c.Low = low;
                c.C.Fill.fillAmount = hp; c.C.Fill.color = low ? Theme.Danger : Theme.TextPrimary;
                c.C.Group.alpha = dead ? 0.35f : 1f;   // dimmed like disabled content (spec: disabled ~35-40%)
            }
            return low;
        }
    }

    // The game mode's own canvases (score banner): faded out while any reason asks (the deploy screen, our
    // HUD bar), back only when every reason is gone. GameManager.Update sets the mode canvas's enabled flag
    // every frame (gameModeUIEnabled), so turning the Canvas off loses that race (the v0.54.3/v0.54.4 bug);
    // a CanvasGroup's alpha is never touched by the game. A new match starts clean.
    internal static class ModeBanner
    {
        static readonly HashSet<string> reasons = new HashSet<string>();
        static readonly List<CanvasGroup> faded = new List<CanvasGroup>();
        static GameModeBase hiddenFor;

        public static void Hide(string reason, bool hide)
        {
            var mode = GameModeBase.activeGameMode;
            if (hiddenFor != null && mode != hiddenFor) { reasons.Clear(); faded.Clear(); hiddenFor = null; }   // new match
            bool changed = hide ? reasons.Add(reason) : reasons.Remove(reason);
            if (!changed) return;
            if (reasons.Count > 0)
            {
                if (mode == null || hiddenFor == mode) return;
                hiddenFor = mode;
                // Every canvas under the mode (GameModeBase.canvas is only the first one found).
                foreach (var c in mode.GetComponentsInChildren<Canvas>(true))
                {
                    if (c == null) continue;
                    var cg = c.GetComponent<CanvasGroup>();
                    if (cg == null) cg = c.gameObject.AddComponent<CanvasGroup>();
                    if (cg.alpha > 0f) { cg.alpha = 0f; faded.Add(cg); }
                }
            }
            else
            {
                foreach (var g in faded) if (g != null) g.alpha = 1f;
                faded.Clear(); hiddenFor = null;
            }
        }
    }

    // The game's action prompts (KeyboardGlyphGenerator) are recorded here and drawn by Hud with our glyphs;
    // the game's own keyboard-glyph panel stays invisible (alpha 0 after its own Update) while our HUD shows.
    [HarmonyPatch]
    internal static class GamePromptPatches
    {
        internal static GamePromptKind Kind;
        internal static SteelInput.KeyBinds B1, B2;
        internal static string Label;
        internal static int Version;

        static void Set(GamePromptKind k, SteelInput.KeyBinds a, SteelInput.KeyBinds b, string d)
        {
            if (k == Kind && a == B1 && b == B2 && d == Label) return;
            Kind = k; B1 = a; B2 = b; Label = d; Version++;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(KeyboardGlyphGenerator), "ShowBind")]
        static void ShowBind(SteelInput.KeyBinds bind, string description) => Set(GamePromptKind.Single, bind, bind, description);

        [HarmonyPrefix, HarmonyPatch(typeof(KeyboardGlyphGenerator), "ShowAxisBind")]
        static void ShowAxisBind(SteelInput.KeyBinds bind, string description) => Set(GamePromptKind.Axis, bind, bind, description);

        [HarmonyPrefix, HarmonyPatch(typeof(KeyboardGlyphGenerator), "ShowCombinationBind")]
        static void ShowCombinationBind(SteelInput.KeyBinds bind, SteelInput.KeyBinds bind2, string description) => Set(GamePromptKind.Combination, bind, bind2, description);

        [HarmonyPrefix, HarmonyPatch(typeof(KeyboardGlyphGenerator), "ShowCompoundBind")]
        static void ShowCompoundBind(SteelInput.KeyBinds bind, SteelInput.KeyBinds bind2, string description) => Set(GamePromptKind.Compound, bind, bind2, description);

        static readonly FieldInfo groupField = AccessTools.Field(typeof(KeyboardGlyphGenerator), "canvasGroup");

        [HarmonyPostfix, HarmonyPatch(typeof(KeyboardGlyphGenerator), "Update")]
        static void AfterUpdate(KeyboardGlyphGenerator __instance)
        {
            if (groupField == null) return;
            // UX-01 closure (Nick 11 Dec, review frame 05): while a menu owns input (pause, its confirmations, Settings,
            // any Reloaded screen, loadout) the game's prompt panel stayed on top of it, because our HUD hides there and
            // the panel's 10 s auto-hide runs on scaled time, which stops while paused. Hide it under menus; it comes back
            // on resume with the time it had left. A prompt for a player who has since died or left the match is stale:
            // drop it instead of bringing it back later.
            bool covered = MenuCovers();
            if (covered && !LocalAlive()) { KeyboardGlyphGenerator.ForceHide(); return; }
            if (!Hud.OwnsPrompts && !covered) return;
            if (groupField.GetValue(__instance) is CanvasGroup cg) cg.alpha = 0f;
        }

        internal static bool MenuCovers()
        {
            return Kit.AnyOpen || InputScope.Paused || LoadoutUi.IsOpen() || (Options.instance != null && Options.IsOpen());
        }

        static bool LocalAlive()
        {
            var p = FpsActorController.instance;
            return p != null && p.actor != null && !p.actor.dead;
        }
    }

    // Spec Ops objectives while the map is open (the game shows them only while the scoreboard key is held).
    [HarmonyPatch(typeof(ObjectiveUi), "Update")]
    internal static class ObjectiveMapPatch
    {
        static readonly FieldInfo canvasField = AccessTools.Field(typeof(ObjectiveUi), "canvas");

        static void Postfix(ObjectiveUi __instance)
        {
            if (canvasField == null) return;
            bool map = Hud.MapOpen();
            // Our mission panel replaces the game's list (Tab), except over the map, where the game's lines help.
            // v0.58.5 (Nick 2026-12-08): with the tactical map on, the full map from the wheel is just the map: the
            // objectives live on the tactical map, so the game's list and its map lines stay hidden there too.
            bool hide = Objectives.Active && (!map || Tactical.Enabled);
            if (hide || !map) { if (hide && canvasField.GetValue(__instance) is Canvas h && h.enabled) h.enabled = false; return; }
            if (ScoreboardUi.activeScoreboardType != ScoreboardUIType.Objectives) return;
            if (canvasField != null && canvasField.GetValue(__instance) is Canvas c && !c.enabled) c.enabled = true;
        }
    }
}
