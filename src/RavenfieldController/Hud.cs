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
using System;
using System.Reflection;
using HarmonyLib;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Hud
    {
        static ConfigEntry<bool> enabled;
        public static bool Enabled => enabled != null && enabled.Value;

        public static void Bind(ConfigFile c)
        {
            enabled = c.Bind("Hud", "ReloadedHud", true, "Show the Reloaded infantry HUD (health, weapon, ammo, grenade and binoculars) on foot. Off = the game's own HUD. Vehicles keep the game's HUD for now.");
        }

        // ---------- facts (adapter) ----------
        static readonly HudFacts facts = new HudFacts();

        static void Read(HudFacts f)
        {
            var a = LocalPlayer.actor;
            f.OnFoot = a != null && !a.dead && !a.IsSeated() && IngameUI.instance != null && IngameUI.IsVisible();
            if (!f.OnFoot) return;
            f.Health = a.health; f.MaxHealth = a.maxHealth > 0f ? a.maxHealth : 100f;

            var w = a.activeWeapon != null ? a.activeWeapon.GetActiveSubWeapon() : null;
            if (w != null)
            {
                f.Weapon = w.displayName ?? "";
                f.Mag = w.ammo; f.Spare = w.spareAmmo; f.InfiniteSpare = w.HasInfiniteSpareAmmo();
                f.MagSize = w.configuration != null ? w.configuration.ammo : 0;
                f.Auto = w.configuration != null && w.configuration.auto;
                var sightOwner = w.useParentWeaponSightModes && w.parentWeapon != null ? w.parentWeapon : w;
                f.Sight = sightOwner.GetSightModeIndex() >= 0 ? sightOwner.GetSightMode().name : null;
                f.Reloading = w.reloading && w.configuration != null && !w.configuration.advancedReload;
                f.ReloadProgress = f.Reloading ? w.GetReloadProgress() : 0f;
            }
            else { f.Weapon = ""; f.Mag = 0; f.MagSize = 0; f.Spare = 0; f.InfiniteSpare = false; f.Sight = null; f.Reloading = false; }

            var root = a.activeWeapon;
            while (root != null && root.parentWeapon != null) root = root.parentWeapon;
            f.ActiveSlot = -1;
            for (int i = 0; i < f.Slots.Length; i++)
            {
                var s = i < a.weapons.Length ? a.weapons[i] : null;
                f.Slots[i] = s != null ? s.displayName : null;
                if (s != null && s == root) f.ActiveSlot = i;
            }
            var g = ExtraSlots.GrenadeOn && a.weapons.Length > ExtraSlots.GrenadeSlot ? a.weapons[ExtraSlots.GrenadeSlot] : null;
            f.Grenade = g != null ? g.displayName : null;
            f.GrenadeCount = g == null ? 0 : g.HasInfiniteSpareAmmo() || g.ammo < 0 || g.spareAmmo < 0 ? -1 : g.ammo + g.spareAmmo;
            var b = ExtraSlots.BinocularsOn && a.weapons.Length > ExtraSlots.BinocularSlot ? a.weapons[ExtraSlots.BinocularSlot] : null;
            f.Binoculars = b != null ? b.displayName : null;
            f.MapOpen = MapOpen();

            var sq = LocalPlayer.controller != null ? LocalPlayer.squad : null;
            f.SquadCount = sq != null && sq.aiMembers != null ? sq.aiMembers.Count : 0;
            if (f.SquadCount > 0)
            {
                f.SquadOrder = (int)IngameUI.GetPlayerOrderState(sq);
                int n = HudModel.SquadShown(f);
                for (int i = 0; i < n; i++)
                {
                    var m = sq.aiMembers[i] != null ? sq.aiMembers[i].actor : null;
                    squadActors[i] = m;
                    f.SquadHealth[i] = m != null ? m.health : 0f;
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

        // ---------- view ----------
        static GameObject root;
        static CanvasGroup group;
        static bool stockHidden;
        static Text healthNum, weaponName, mode, mag, spare, grenadeLabel, binocLabel;
        static Image healthFill, reloadFill;
        static GameObject reloadBar, grenadeChip, binocChip;
        static RectTransform slotRow;
        static GameObject weaponPanel, extrasRow, squadPanel;
        static Text squadTitle, squadExtra;
        static readonly SquadCell[] cells = new SquadCell[HudModel.MaxSquadShown];
        class SquadCell { public GameObject Go; public Image Weapon; public RawImage Vehicle; public Text Health; public Weapon W; public Vehicle V; public int H = int.MinValue; }
        static int shownSquad = -1, shownOrder = -1;
        static bool shownMap;

        // Cached shown values: texts change only when these do.
        static int shownHealth = int.MinValue, shownMag = int.MinValue, shownSpare = int.MinValue, shownSlot = -2, shownGrenades = int.MinValue, shownMagSize = -1;
        static bool shownLow, shownInf, shownAuto, shownGrenadeOn, shownBinocOn;
        static string shownWeapon, shownSight, shownGrenadeName, shownBinocName;
        static readonly string[] shownSlots = new string[5];

        const float Inset = Tokens.Space.XXL;          // HUD margin from the screen edge (spec: stable anchors)
        const float PanelW = 400f;                     // both corner panels; fits a 14-letter slot strip
        const float HealthH = 76f, WeaponH = 168f, SquadH = 84f;
        const float SlotKey = 34f;                     // slot number keys: art has an 8/64 margin, so ~26 px visible (compact glyph)     // label row + number/bar rows (wireframe proportions at 1080p)
        static Color Backing => Theme.Hex(Tokens.Colors.Surface, Tokens.Opacity.HudBacking);

        public static void Tick()
        {
            if (Enabled) Read(facts); else facts.OnFoot = false;
            bool show = Enabled && facts.OnFoot && !Kit.AnyOpen && !LoadoutUi.IsOpen()
                && !(IngameMenuUi.instance != null && IngameMenuUi.IsOpen());
            if (show && root == null) Build();
            Show(show);
            if (show) Refresh(facts);
        }

        static IngameUI stockUi;
        static readonly IngameUI.UIElement[] Replaced =
        {
            IngameUI.UIElement.PlayerHealth, IngameUI.UIElement.WeaponInfo,
            IngameUI.UIElement.SquadMemberInfo, IngameUI.UIElement.SquadOrderLabel,
        };

        static void Show(bool on)
        {
            if (root != null && root.activeSelf != on) root.SetActive(on);
            // Stock health/weapon panels stay hidden whenever we own the on-foot HUD (also under pause and
            // menus, so they don't flash back); seated, dead or switched off, the game's come back.
            var ui = IngameUI.instance;
            if (ui == null) { stockUi = null; stockHidden = false; return; }
            if (ui != stockUi) { stockUi = ui; stockHidden = false; }   // a new level starts with all elements shown
            bool hide = Enabled && facts.OnFoot;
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
            Kit.Img(go, Backing, true);
            return go;
        }

        static Image Bar(Transform parent, Vector2 offMin, Vector2 offMax, Color fill)
        {
            var track = Kit.Child("Track", parent);
            Kit.Fill(track, new Vector2(0, 0), new Vector2(1, 0), offMin, offMax);
            Kit.Img(track, Theme.Thumbnail, false);
            var f = Kit.Child("Fill", track.transform);
            Kit.Fill(f, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = Kit.Img(f, fill, false);
            img.sprite = Kit.Sprite(Texture2D.whiteTexture); img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal;
            return img;
        }

        static void Build()
        {
            root = Kit.MakeCanvas("RF Hud", 5);   // under every Kit screen (20+) and the splash
            UnityEngine.Object.Destroy(root.GetComponent<GraphicRaycaster>());   // never takes clicks
            group = root.AddComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
            var t = root.transform;
            float pad = Tokens.Metrics.CardPadding;

            // Health, bottom left.
            var hp = Panel("RF Hud Health", t, new Vector2(0, 0), new Vector2(Inset, Inset), new Vector2(PanelW, HealthH));
            Kit.Label(hp.transform, "HEALTH", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -44), new Vector2(-pad, -8));
            healthNum = Kit.Label(hp.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -50), new Vector2(-pad, -4));
            healthFill = Bar(hp.transform, new Vector2(pad, pad), new Vector2(-pad, pad + 6), Theme.TextPrimary);

            // Weapon, bottom right.
            var wp = weaponPanel = Panel("RF Hud Weapon", t, new Vector2(1, 0), new Vector2(-Inset, Inset), new Vector2(PanelW, WeaponH));
            weaponName = Kit.Label(wp.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -42), new Vector2(-110, -8));
            mode = Kit.Label(wp.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-110, -42), new Vector2(-pad, -8));
            var ammoRow = Kit.Child("Ammo", wp.transform);
            Kit.Fill(ammoRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -100), new Vector2(-pad, -44));
            var hl = ammoRow.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childAlignment = TextAnchor.LowerLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            mag = Kit.Txt(Kit.Child("Mag", ammoRow.transform), "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft);
            spare = Kit.Txt(Kit.Child("Spare", ammoRow.transform), "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft);
            reloadFill = Bar(wp.transform, new Vector2(pad, 62), new Vector2(-pad, 66), Theme.TextSecondary);
            reloadBar = reloadFill.transform.parent.gameObject;
            var slots = Kit.Child("Slots", wp.transform);
            Kit.Fill(slots, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad - 4, pad - 4), new Vector2(-pad, pad + 32));
            slotRow = (RectTransform)slots.transform;
            var sl = slots.AddComponent<HorizontalLayoutGroup>(); sl.spacing = Tokens.Space.S; sl.childAlignment = TextAnchor.MiddleLeft;
            sl.childControlWidth = sl.childControlHeight = true; sl.childForceExpandWidth = sl.childForceExpandHeight = false;

            // Grenade and binoculars chips, above the weapon panel.
            var chips = extrasRow = Kit.Child("RF Hud Extras", t);
            var crt = (RectTransform)chips.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1, 0);
            crt.anchoredPosition = new Vector2(-Inset, Inset + WeaponH + Tokens.Metrics.CardGap); crt.sizeDelta = new Vector2(PanelW, 44);
            var cl = chips.AddComponent<HorizontalLayoutGroup>(); cl.spacing = Tokens.Metrics.CardGap; cl.childAlignment = TextAnchor.LowerRight;
            cl.childControlWidth = cl.childControlHeight = true; cl.childForceExpandWidth = cl.childForceExpandHeight = false;
            grenadeChip = Chip(chips.transform, "RB|" + ExtraSlots.GrenadeKey, out grenadeLabel);
            binocChip = Chip(chips.transform, "DDown|" + ExtraSlots.BinocularsKey, out binocLabel);

            // Squad, above health: order + LB (squad call / hold = squad wheel), then one cell per AI member.
            squadPanel = Panel("RF Hud Squad", t, new Vector2(0, 0), new Vector2(Inset, Inset + HealthH + Tokens.Metrics.CardGap), new Vector2(PanelW, SquadH));
            squadTitle = Kit.Label(squadPanel.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -40), new Vector2(-80, -6));
            var lb = Kit.Child("Prompt", squadPanel.transform);
            Kit.Fill(lb, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-80, -40), new Vector2(-pad, -6));
            var lbl = lb.AddComponent<HorizontalLayoutGroup>(); lbl.childAlignment = TextAnchor.MiddleRight;
            lbl.childControlWidth = lbl.childControlHeight = true; lbl.childForceExpandWidth = lbl.childForceExpandHeight = false;
            PromptView.Make((RectTransform)lb.transform, "LB|None", null, 26);   // pad only: the squad call key is the game's own bind
            var row = Kit.Child("Members", squadPanel.transform);
            Kit.Fill(row, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, Tokens.Space.M), new Vector2(-pad, Tokens.Space.M + 30));
            var rl = row.AddComponent<HorizontalLayoutGroup>(); rl.spacing = Tokens.Space.M; rl.childAlignment = TextAnchor.MiddleLeft;
            rl.childControlWidth = rl.childControlHeight = true; rl.childForceExpandWidth = rl.childForceExpandHeight = false;
            for (int i = 0; i < cells.Length; i++)
            {
                var c = new SquadCell { Go = Kit.Child("Member " + (i + 1), row.transform) };
                var cl2 = c.Go.AddComponent<HorizontalLayoutGroup>(); cl2.spacing = Tokens.Space.XS; cl2.childAlignment = TextAnchor.MiddleLeft;
                cl2.childControlWidth = cl2.childControlHeight = true; cl2.childForceExpandWidth = cl2.childForceExpandHeight = false;
                var wi = Kit.Child("Weapon", c.Go.transform);
                c.Weapon = wi.AddComponent<Image>(); c.Weapon.preserveAspect = true; c.Weapon.raycastTarget = false; c.Weapon.color = Theme.TextSecondary;
                var wle = wi.AddComponent<LayoutElement>(); wle.preferredWidth = 34; wle.preferredHeight = 18;   // the game's weapon icons are ~2:1
                var vi = Kit.Child("Vehicle", c.Go.transform);
                c.Vehicle = vi.AddComponent<RawImage>(); c.Vehicle.raycastTarget = false; c.Vehicle.color = Theme.TextSecondary;
                var vle = vi.AddComponent<LayoutElement>(); vle.preferredWidth = 20; vle.preferredHeight = 20;
                c.Health = Kit.Txt(Kit.Child("Health", c.Go.transform), "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
                c.Go.SetActive(false);
                cells[i] = c;
            }
            squadExtra = Kit.Txt(Kit.Child("Extra", row.transform), "", TS.SmallStatus, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft);
            squadPanel.SetActive(false);
        }

        static GameObject Chip(Transform parent, string prompt, out Text label)
        {
            var go = Kit.Child("Chip", parent);
            Kit.Img(go, Backing, true);
            var hl = go.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.padding = new RectOffset(10, 14, 6, 6);   // chip padding: compact inline glyph (spec 22-26) + 6 px
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            PromptView.Make((RectTransform)go.transform, prompt, null, 26);   // spec: compact inline glyph 22-26
            label = Kit.Txt(Kit.Child("Label", go.transform), "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft);
            return go;
        }

        static void Refresh(HudFacts f)
        {
            int h = (int)Mathf.Max(1f, f.Health);
            bool low = HudModel.HealthLow(f);
            if (h != shownHealth || low != shownLow)
            {
                shownHealth = h; shownLow = low;
                healthNum.text = HudModel.HealthText(f.Health);
                healthNum.color = low ? Theme.Danger : Theme.TextPrimary;
                healthFill.color = low ? Theme.Danger : Theme.TextPrimary;
            }
            healthFill.fillAmount = HudModel.HealthFraction(f);

            if (!ReferenceEquals(f.Weapon, shownWeapon) || !ReferenceEquals(f.Sight, shownSight) || f.Auto != shownAuto || f.MagSize != shownMagSize)
            {
                shownWeapon = f.Weapon; shownSight = f.Sight; shownAuto = f.Auto; shownMagSize = f.MagSize;
                weaponName.text = HudModel.Short(f.Weapon, 24);
                mode.text = HudModel.ModeText(f);
                shownMag = int.MinValue;
            }
            if (f.Mag != shownMag)
            {
                shownMag = f.Mag;
                mag.text = HudModel.MagText(f);
                mag.color = HudModel.MagEmpty(f) ? Theme.Danger : HudModel.MagLow(f) ? Theme.Warning : Theme.TextPrimary;
            }
            if (f.Spare != shownSpare || f.InfiniteSpare != shownInf)
            {
                shownSpare = f.Spare; shownInf = f.InfiniteSpare;
                spare.text = HudModel.SpareText(f);
            }
            if (reloadBar.activeSelf != f.Reloading) reloadBar.SetActive(f.Reloading);
            if (f.Reloading) reloadFill.fillAmount = f.ReloadProgress;

            bool slotsChanged = f.ActiveSlot != shownSlot;
            for (int i = 0; i < 5; i++) if (!ReferenceEquals(f.Slots[i], shownSlots[i])) { slotsChanged = true; shownSlots[i] = f.Slots[i]; }
            if (slotsChanged)
            {
                shownSlot = f.ActiveSlot;
                Kit.Clear(slotRow);
                // Number keys (Kenney, CC0): current slot solid TextPrimary, the others outlined TextSecondary.
                for (int i = 0; i < f.Slots.Length; i++)
                {
                    if (string.IsNullOrEmpty(f.Slots[i])) continue;
                    bool on = i == f.ActiveSlot;
                    var tex = Glyphs.Resource("slots.key_" + (i + 1) + (on ? "" : "_outline") + ".png");
                    var go = Kit.Child("Slot " + (i + 1), slotRow);
                    var le = go.AddComponent<LayoutElement>(); le.preferredWidth = le.preferredHeight = SlotKey;
                    if (tex != null)
                    {
                        var img = go.AddComponent<Image>(); img.sprite = Kit.Sprite(tex); img.preserveAspect = true; img.raycastTarget = false;
                        img.color = on ? Theme.TextPrimary : Theme.TextSecondary;
                    }
                    else Kit.Label(go.transform, (i + 1).ToString(), TS.SmallStatus, FontStyle.Bold, on ? Theme.TextPrimary : Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                }
            }

            bool gOn = f.Grenade != null;
            if (gOn != shownGrenadeOn) { shownGrenadeOn = gOn; grenadeChip.SetActive(gOn); }
            if (gOn && (f.GrenadeCount != shownGrenades || !ReferenceEquals(f.Grenade, shownGrenadeName)))
            {
                shownGrenades = f.GrenadeCount; shownGrenadeName = f.Grenade;
                grenadeLabel.text = HudModel.GrenadeText(f);
                grenadeLabel.color = f.GrenadeCount == 0 ? Theme.TextDisabled : Theme.TextPrimary;
            }
            // The map slides over the right half: the weapon side steps aside (the game hides its own too).
            if (f.MapOpen != shownMap) { shownMap = f.MapOpen; weaponPanel.SetActive(!f.MapOpen); extrasRow.SetActive(!f.MapOpen); }

            RefreshSquad(f);

            bool bOn = f.Binoculars != null;
            if (bOn != shownBinocOn) { shownBinocOn = bOn; binocChip.SetActive(bOn); }
            if (bOn && !ReferenceEquals(f.Binoculars, shownBinocName)) { shownBinocName = f.Binoculars; binocLabel.text = HudModel.BinocularsText(f); }
        }

        static void RefreshSquad(HudFacts f)
        {
            bool any = f.SquadCount > 0;
            if (squadPanel.activeSelf != any) squadPanel.SetActive(any);
            if (!any) { shownSquad = -1; return; }
            if (f.SquadOrder != shownOrder) { shownOrder = f.SquadOrder; squadTitle.text = HudModel.SquadTitle(f); }
            int n = HudModel.SquadShown(f);
            if (f.SquadCount != shownSquad)
            {
                shownSquad = f.SquadCount;
                for (int i = 0; i < cells.Length; i++) cells[i].Go.SetActive(i < n);
                var extra = HudModel.SquadExtra(f);
                squadExtra.text = extra ?? "";
                squadExtra.gameObject.SetActive(extra != null);
            }
            for (int i = 0; i < n; i++)
            {
                var c = cells[i]; var a = squadActors[i];
                var v = a != null && a.seat != null ? a.seat.vehicle : null;
                var w = a != null ? a.activeWeapon : null;
                if (v != c.V || w != c.W)
                {
                    c.V = v; c.W = w;
                    bool inVehicle = v != null && v.blip != null;
                    c.Vehicle.gameObject.SetActive(inVehicle);
                    if (inVehicle) c.Vehicle.texture = v.blip;
                    bool icon = !inVehicle && w != null && w.uiSprite != null;
                    c.Weapon.gameObject.SetActive(icon);
                    if (icon) c.Weapon.sprite = w.uiSprite;
                }
                int h = (int)Mathf.Max(1f, f.SquadHealth[i]);
                if (h != c.H)
                {
                    c.H = h;
                    c.Health.text = HudModel.HealthText(f.SquadHealth[i]);
                    c.Health.color = f.SquadHealth[i] < HudModel.LowHealth ? Theme.Danger : Theme.TextPrimary;
                }
            }
        }
    }

    // Spec Ops objectives while the map is open (the game shows them only while the scoreboard key is held).
    [HarmonyPatch(typeof(ObjectiveUi), "Update")]
    internal static class ObjectiveMapPatch
    {
        static readonly FieldInfo canvasField = AccessTools.Field(typeof(ObjectiveUi), "canvas");

        static void Postfix(ObjectiveUi __instance)
        {
            if (ScoreboardUi.activeScoreboardType != ScoreboardUIType.Objectives || !Hud.MapOpen()) return;
            if (canvasField != null && canvasField.GetValue(__instance) is Canvas c && !c.enabled) c.enabled = true;
        }
    }
}
