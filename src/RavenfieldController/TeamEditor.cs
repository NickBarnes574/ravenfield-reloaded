// Team editor (opened from ARMIES & MUTATORS). Replaces the game's team, skin, weapon and vehicle
// screens with one controller-first screen. LB/RB = IDENTITY / WEAPONS / VEHICLES, Y = other team.
// Weapons: A turns a weapon on or off, X changes how common it is. Vehicles (UX-V01b): VehicleRoster, slot cards
// with pools; A change vehicle (shared vehicle browser), X manage pool, View more.
// The WEAPONS page is the shared equipment browser (EquipmentView) in team mode.
// Everything writes straight into GameManager.instance.gameInfo.team[...], like the stock screens.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class TeamEditor : KitScreen
    {
        public static readonly TeamEditor Instance = new TeamEditor();
        static readonly string[] Tabs = { "IDENTITY", "WEAPONS", "VEHICLES" };
        // Tier pills are neutral; the word says the tier (team colors are for teams only, spec 3 / 8.1).
        static readonly string[] TierNames = { "COMMON", "UNCOMMON", "RARE" };

        int team, tab;
        Action onClosed;
        GameObject[] pages = new GameObject[3];
        float previewAt = -1f;

        // ---------- identity ----------
        SettingsPanel idRows;
        Text idSummary;
        RawImage teamPreview; AspectRatioFitter previewFit; Text previewCaption;
        RectTransform skinGrid; ScrollRect skinScroll;
        readonly Dictionary<GameObject, ActorSkin> skinCards = new Dictionary<GameObject, ActorSkin>();
        Text skinSearchLabel, skinCount;
        RectTransform skinChipRow;
        string skinSearch = "";
        int skinChip;
        bool skinRefocus;
        readonly List<ActorSkin> skinOrder = new List<ActorSkin>();

        // ---------- weapons ----------
        // The shared equipment browser in team mode (v0.49.1): A turns a weapon on or off, X / right-click
        // changes how common it is, LT/RT (Q/E) categories, View = bulk actions plus search, pack and sort.
        static readonly List<string> WeaponCats = new List<string> { "ON", "PRIMARY", "SECONDARY", "GEAR" };
        EquipmentView weaponView;
        bool ltWas, rtWas;

        // ---------- vehicles ----------
        struct Slot { public bool turret; public VehicleSpawner.VehicleSpawnType v; public TurretSpawner.TurretSpawnType t; public string name; public VehKind kind; }
        static readonly List<Slot> Slots = new List<Slot>();
        VehicleRoster roster;   // UX-V01b: the VEHICLES tab

        static TeamEditor()
        {
            Action<VehicleSpawner.VehicleSpawnType, string> v = (t, n) => Slots.Add(new Slot { v = t, name = n, kind = KindOf(t) });
            Action<TurretSpawner.TurretSpawnType, string> tu = (t, n) => Slots.Add(new Slot { turret = true, t = t, name = n, kind = VehKind.Turret });
            v(VehicleSpawner.VehicleSpawnType.Jeep, "Light vehicle");
            v(VehicleSpawner.VehicleSpawnType.JeepMachineGun, "Armed light vehicle");
            v(VehicleSpawner.VehicleSpawnType.Quad, "Quad bike");
            v(VehicleSpawner.VehicleSpawnType.Tank, "Tank");
            v(VehicleSpawner.VehicleSpawnType.Apc, "APC");
            v(VehicleSpawner.VehicleSpawnType.AttackHelicopter, "Attack helicopter");
            v(VehicleSpawner.VehicleSpawnType.TransportHelicopter, "Transport helicopter");
            v(VehicleSpawner.VehicleSpawnType.AttackPlane, "Attack plane");
            v(VehicleSpawner.VehicleSpawnType.BomberPlane, "Bomber");
            v(VehicleSpawner.VehicleSpawnType.AttackBoat, "Attack boat");
            v(VehicleSpawner.VehicleSpawnType.Rhib, "Small boat");
            tu(TurretSpawner.TurretSpawnType.MachineGun, "Machine gun turret");
            tu(TurretSpawner.TurretSpawnType.AntiTank, "Anti-tank turret");
            tu(TurretSpawner.TurretSpawnType.AntiAir, "Anti-air turret");
        }

        static VehKind KindOf(VehicleSpawner.VehicleSpawnType t)
        {
            switch (t)
            {
                case VehicleSpawner.VehicleSpawnType.AttackHelicopter: case VehicleSpawner.VehicleSpawnType.TransportHelicopter: return VehKind.Helicopter;
                case VehicleSpawner.VehicleSpawnType.AttackPlane: case VehicleSpawner.VehicleSpawnType.BomberPlane: return VehKind.Plane;
                case VehicleSpawner.VehicleSpawnType.AttackBoat: case VehicleSpawner.VehicleSpawnType.Rhib: return VehKind.Boat;
                default: return VehKind.Ground;
            }
        }

        static TeamInfo Info(int t) => GameManager.instance.gameInfo.team[t];
        TeamInfo Cur => Info(team);

        // ================= build =================
        protected override void Build()
        {
            TitleText.text = "TEAM SETUP";
            for (int i = 0; i < 3; i++) { pages[i] = Kit.Child("Page " + i, Body); Kit.Fill(pages[i], Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); }
            BuildIdentity(pages[0].transform);
            BuildWeapons(pages[1].transform);
            BuildVehicles(pages[2].transform);
            Kit.Button(ActionRow, "SWITCH TEAM", Kit.Style.Secondary, SwitchTeam, 240);
            Kit.Button(ActionRow, "DONE", Kit.Style.Primary, () => Close(), 200);
        }

        void BuildIdentity(Transform p)
        {
            var left = Kit.Child("Rows", p);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(700, 0));
            Kit.Label(left.transform, "TEAM", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            idRows = new SettingsPanel(left.transform);
            Kit.Fill(idRows.Rows.Rect.gameObject, Vector2.zero, Vector2.one, new Vector2(0, 200), new Vector2(0, -40));
            idRows.Changed = Dirty;
            // v0.64.3 (board Army 4): what the team has, under the rows.
            Kit.Label(left.transform, "SUMMARY", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 160), new Vector2(0, 190));
            idSummary = Kit.Label(left.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 0), new Vector2(0, 156));
            idSummary.supportRichText = true; idSummary.lineSpacing = 1.5f;

            var right = Kit.Child("Skins", p);
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(740, 0), new Vector2(0, -PreviewH - Tokens.Space.M));
            // v0.64.3: the game's own team preview (GamePreview camera: both teams' skins, colors and gear) above the skins.
            var pv = Kit.Child("Preview", p);
            Kit.Fill(pv, new Vector2(0, 1), new Vector2(1, 1), new Vector2(740, -PreviewH), Vector2.zero);
            Kit.Img(pv, Theme.Thumbnail, true);
            pv.AddComponent<RectMask2D>();
            var pim = Kit.Child("Image", pv.transform);
            Kit.Fill(pim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            teamPreview = pim.AddComponent<RawImage>(); teamPreview.raycastTarget = false;
            previewFit = pim.AddComponent<AspectRatioFitter>(); previewFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            previewCaption = Kit.Label(pv.transform, "", TS.SmallStatus, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, Vector2.zero, Vector2.one, new Vector2(14, 10), new Vector2(-14, -10));
            // v0.63.2 (board Find 3): X search and LT / RT source chips above the skins.
            var bar = Kit.Child("Toolbar", right.transform);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -48), Vector2.zero);
            var bhl = bar.AddComponent<HorizontalLayoutGroup>(); bhl.spacing = Tokens.Space.M; bhl.childControlWidth = true; bhl.childControlHeight = true; bhl.childForceExpandWidth = false; bhl.childForceExpandHeight = true; bhl.childAlignment = TextAnchor.MiddleLeft;
            skinSearchLabel = MapGrid.ToolControl((RectTransform)bar.transform, "RF Skin Search", "X", 320, OpenSkinSearch);
            var ch = Kit.Child("Chips", bar.transform);
            var chl = ch.AddComponent<HorizontalLayoutGroup>(); chl.spacing = 4; chl.childControlWidth = true; chl.childControlHeight = true; chl.childForceExpandWidth = false; chl.childForceExpandHeight = true; chl.childAlignment = TextAnchor.MiddleLeft;
            skinChipRow = (RectTransform)ch.transform;
            skinCount = Kit.Label(right.transform, "SKIN", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -88), new Vector2(0, -56));
            skinCount.supportRichText = true;
            skinGrid = Kit.VScroll(right.transform, "Grid", out skinScroll);
            Kit.Fill(skinScroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -96));
            Kit.Grid(skinGrid, new Vector2(262, 236), 14);
        }

        const float PreviewH = 300f;   // board Army 4

        void UpdatePreviewImage()
        {
            Texture tex = null;
            try { if (GamePreview.instance != null && GamePreview.instance.camera != null) tex = GamePreview.instance.camera.targetTexture; } catch { }
            teamPreview.texture = tex;
            teamPreview.color = tex != null ? Theme.White() : Theme.White(0f);
            if (tex != null && tex.height > 0) previewFit.aspectRatio = (float)tex.width / tex.height;
            string skin = Cur.skin == null ? "Default" : Cur.skin.name;
            int ci = TeamConfig.builtInColors.IndexOf(Cur.teamColor);
            previewCaption.text = tex == null ? "No preview" : "Preview  ·  " + skin + " in " + (ci >= 0 && ci < ColorNames.Length ? ColorNames[ci] : "a custom color") + "  ·  both teams, as the game shows them";
        }

        // UX-03d army cards: the same counting as this editor's SUMMARY, for any team, without opening the editor.
        internal static ArmyFactsInput FactsOf(int t)
        {
            var a = new ArmyFactsInput { SlotsTotal = Slots.Count };
            try
            {
                var info = Info(t);
                a.Skin = info.skin == null ? null : info.skin.name;
                foreach (var e in info.availableWeapons.All()) { a.Weapons++; if (e != null && e.sourceMod != null && !e.sourceMod.isOfficialContent) a.WeaponsFromMods++; }
                foreach (var s in Slots)
                {
                    var si = s.turret ? info.turretSlot[s.t] : info.vehicleSlot[s.v];
                    int n = 0;
                    foreach (RarityTier r in RarityTierUtils.AllTiers()) n += si.GetVehiclesInTier(r).Count;
                    a.Vehicles += n; if (n > 0) a.SlotsFilled++;
                }
            }
            catch { }
            try { a.TeamFile = TeamConfigPanel.loadedConfigs[t]; a.TeamFileChanged = InstantActionConfigMenu.isTeamDirty[t]; } catch { }
            return a;
        }

        void UpdateSummary()
        {
            int w = 0, wm = 0, v = 0, filled = 0;
            try
            {
                foreach (var e in Cur.availableWeapons.All()) { w++; if (e != null && e.sourceMod != null && !e.sourceMod.isOfficialContent) wm++; }
                foreach (var s in Slots)
                {
                    int n = 0;
                    foreach (RarityTier t in RarityTierUtils.AllTiers()) n += SlotInfo(s).GetVehiclesInTier(t).Count;
                    v += n; if (n > 0) filled++;
                }
            }
            catch { }
            idSummary.text = TeamFiles.Summary(Cur.skin == null ? null : Cur.skin.name, w, wm, v, filled, Slots.Count);
        }

        void BuildWeapons(Transform p)
        {
            var bar = Kit.Child("Toolbar", p);
            Kit.Fill(bar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -52), Vector2.zero);
            var hl = bar.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = 6; hl.childControlWidth = true; hl.childControlHeight = true;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            var body = Kit.Child("Browser", p);
            Kit.Fill(body, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -(52 + Tokens.Space.M)));
            weaponView = new EquipmentView(this, body.transform, (RectTransform)bar.transform) { TeamMode = true };
            weaponView.OnPick = it => ToggleWeapon(it);
            weaponView.OnSecondary = it => CycleWeapon(it);
            weaponView.DetailNote = it => TierLine(it.Ref as WeaponManager.WeaponEntry);
        }

        void BuildVehicles(Transform p)
        {
            roster = new VehicleRoster(this, p, VehiclesDirty);
            roster.SwitchArmy = SwitchTeam;
        }

        // ================= open / switch =================
        public static void Show(int team, Action closed)
        {
            var e = Instance;
            e.team = Mathf.Clamp(team, 0, 1); e.onClosed = closed; e.tab = 0; e.skinSearch = "";   // searches start empty; the source chip is kept
            e.Open();
            e.ShowTab(0);
        }

        public override void OnHidden()
        {
            skinQueue.Clear(); VehicleArt.ClearQueue();
            GamePreview.UpdatePreview();
            onClosed?.Invoke();
        }

        void ShowTab(int t)
        {
            tab = t;
            for (int i = 0; i < 3; i++) pages[i].SetActive(i == tab);
            Kit.Clear(TabRow);
            Kit.Glyph(TabRow, "LB");
            for (int i = 0; i < Tabs.Length; i++) { int idx = i; Kit.Tab(TabRow, Tabs[i], i == tab, () => ShowTab(idx)); }
            Kit.Glyph(TabRow, "RB");
            UpdateSub();
            if (tab == 0) ShowIdentity();
            else if (tab == 1) ShowWeapons();
            else roster.Show(team, true);
        }

        void UpdateSub()
        {
            int w = 0, v = 0;
            try { w = Cur.availableWeapons.All().Count(); v = Cur.AllVehicles().Count() + Cur.AllTurrets().Count(); } catch { }
            SubText.text = GameManager.instance.GetTeamName(team).ToUpperInvariant() + "  ·  " + w + " weapons  ·  " + v + " vehicles and turrets  ·  Y switches team";
        }

        void SwitchTeam() { team = 1 - team; ShowTab(tab); }

        void Dirty()
        {
            try { InstantActionConfigMenu.SetTeamDirty(team, true); } catch { }
            previewAt = Time.unscaledTime + 0.4f;
            UpdateSub();
            if (tab == 0) { UpdateSummary(); UpdatePreviewImage(); }
        }

        // ================= identity =================
        static readonly string[] ColorNames = { "Blue", "Red", "Yellow", "Green", "Brown", "Grey" };

        void ShowIdentity()
        {
            var defs = new List<SettingDef>
            {
                new SettingDef { Label = "Team name", Value = () => GameManager.instance.GetTeamName(team), Activate = () => RenameBox.Show("Team name", GameManager.instance.GetTeamName(team), n => { if (!string.IsNullOrEmpty(n)) { GameManager.instance.SetTeamName(team, n.ToUpperInvariant()); Dirty(); idRows.Refresh(); } }) },
                new SettingDef
                {
                    Label = "Color",
                    Value = () => { int i = TeamConfig.builtInColors.IndexOf(Cur.teamColor); return i >= 0 && i < ColorNames.Length ? ColorNames[i] : "Custom"; },
                    Change = d =>
                    {
                        int i = TeamConfig.builtInColors.IndexOf(Cur.teamColor);
                        int n = ColorNames.Length;
                        i = i < 0 || i >= n ? (d > 0 ? 0 : n - 1) : ((i + d) % n + n) % n;
                        GameManager.instance.SetTeamColor(team, TeamConfig.builtInColors[i]);
                    },
                },
                new SettingDef { Label = "Weapons", Value = () => Cur.availableWeapons.All().Count() + " on", Activate = () => ShowTab(1) },
                new SettingDef { Label = "Vehicles and turrets", Value = () => (Cur.AllVehicles().Count() + Cur.AllTurrets().Count()) + " on", Activate = () => ShowTab(2) },
                // v0.64.2 (boards Army 3 + 4): A opens TEAM FILES, View saves.
                new SettingDef { Label = TeamFileLabel, Value = TeamFileStatus, Activate = OpenTeamFiles },
                new SettingDef { Label = "MORE", Header = true },
                new SettingDef { Label = "Copy everything from " + GameManager.instance.GetTeamName(1 - team), Value = () => "", Activate = () => CopyFromOther(true, true, true) },
                new SettingDef { Label = "Reset to the official army", Value = () => "", Activate = ResetOfficial },
                new SettingDef { Label = "Save as a team file", Value = () => "", Activate = SaveTeamFile },
            };
            idRows.Set(defs);
            BuildSkins();
            UpdateSummary(); UpdatePreviewImage();
            try { GamePreview.UpdatePreview(); } catch { }   // render the current team now (the game renders on demand)
            idRows.Rows.Focus(0);
        }

        void BuildSkins()
        {
            Kit.Clear(skinGrid); skinCards.Clear(); skinOrder.Clear(); skinQueue.Clear();
            skinOrder.Add(null);
            try { if (ModManager.instance != null && ModManager.instance.actorSkins != null) skinOrder.AddRange(ModManager.instance.actorSkins.Where(s => s != null)); } catch { }
            // Search / source (v0.63.2): rows for the pure rules, then the matching skins in the game's order.
            var facts = new Dictionary<SkinRow, ActorSkin>();
            for (int i = 0; i < skinOrder.Count; i++)
            {
                var sk = skinOrder[i];
                bool official = sk == null || sk.sourceMod == null || sk.sourceMod.isOfficialContent;
                facts[new SkinRow { Name = sk == null ? "Default" : (sk.name ?? ""), Official = official, Mod = official || sk.sourceMod == null ? "" : (sk.sourceMod.title ?? ""), Order = i }] = sk;
            }
            var shownRows = SkinFind.Apply(facts.Keys, skinSearch, skinChip);
            var known = Resources.FindObjectsOfTypeAll<SkinEntryObject>();
            foreach (var row in shownRows)
            {
                var s = facts[row];
                var skin = s;
                var go = Kit.Child("RF Skin", skinGrid);
                Kit.MakeCard(go, Theme.Interactive).onClick.AddListener(() => PickSkin(skin));
                var pic = Kit.Child("Pic", go.transform);
                Kit.Fill(pic, Vector2.zero, Vector2.one, new Vector2(6, 74), new Vector2(-6, -6));
                var raw = pic.AddComponent<RawImage>(); raw.raycastTarget = false;
                var wait = Kit.Label(pic.transform, "Rendering preview", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                wait.name = "Wait";
                Texture2D tex = null;
                foreach (var k in known) { try { if (k != null && k.CastedEntry != null && k.CastedEntry.skin == s && k.CastedEntry.texture != null) { tex = k.CastedEntry.texture; break; } } catch { } }
                if (tex == null) skinThumbs.TryGetValue(s ?? NullSkin, out tex);
                if (tex != null) { raw.texture = tex; wait.gameObject.SetActive(false); } else { raw.color = Theme.Thumbnail; skinQueue.Enqueue(new KeyValuePair<RawImage, ActorSkin>(raw, s)); }
                var t = Kit.Label(go.transform, s == null ? "DEFAULT" : s.name.ToUpperInvariant(), TS.SectionLabel, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 34), new Vector2(-14, 72));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = TS.SmallStatus; t.resizeTextMaxSize = TS.Body;
                KitFitLabel.Attach(Kit.Label(go.transform, SkinFind.Line(row), TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 32)));      // long pack names end in dots inside the card
                skinCards[go] = s;
            }
            // Toolbar, chips, count line.
            skinSearchLabel.text = skinSearch.Length == 0 ? MapGrid.Dim("Search skins") : "Search: " + skinSearch;
            Kit.Clear(skinChipRow);
            Kit.Glyph(skinChipRow, "LT");
            for (int i = 0; i < SkinFind.Chips.Length; i++) { int idx = i; Kit.Tab(skinChipRow, SkinFind.Chips[i], i == skinChip, () => { skinChip = idx; BuildSkins(); }); }
            Kit.Glyph(skinChipRow, "RT");
            skinCount.text = SkinFind.CountLine(shownRows.Count, skinOrder.Count, skinSearch, skinChip) + (shownRows.Count == 0 ? "  ·  no skins match: X search, LT / RT source" : "");
            RefreshSkins();
            if (Kit.Top != this) skinRefocus = true;
        }

        // Rendering stopped: the cards still waiting say so instead of "Rendering preview" forever.
        static void NoPreview(RawImage raw) { if (raw == null) return; var w = raw.transform.Find("Wait"); if (w != null) w.GetComponent<Text>().text = "No preview"; }
        void NoPreviewAll() { while (skinQueue.Count > 0) NoPreview(skinQueue.Dequeue().Key); }

        void OpenSkinSearch() { RenameBox.Show("Search skins", skinSearch, v => { skinSearch = (v ?? "").Trim(); BuildSkins(); }, 30, v => { skinSearch = v ?? ""; BuildSkins(); }); }
        void CycleSkinChip(int dir) { skinChip = (skinChip + dir + SkinFind.Chips.Length) % SkinFind.Chips.Length; BuildSkins(); var f = skinCards.Keys.FirstOrDefault(); if (f != null) MenuNav.RequestFocus(f); }

        // Skin thumbnails, rendered the way the game's skin picker does it: an inactive copy of its entry
        // prefab supplies the posed soldiers, which get the skin and go in front of the preview camera.
        static readonly ActorSkin NullSkin = new ActorSkin();
        static readonly Dictionary<ActorSkin, Texture2D> skinThumbs = new Dictionary<ActorSkin, Texture2D>();
        readonly Queue<KeyValuePair<RawImage, ActorSkin>> skinQueue = new Queue<KeyValuePair<RawImage, ActorSkin>>();
        static GameObject skinEntryPrefab, skinHolder;
        static readonly System.Reflection.FieldInfo fEntryPrefab = HarmonyLib.AccessTools.Field(typeof(UIPickerBase), "pickerEntryPrefab");
        static readonly System.Reflection.FieldInfo fActors = HarmonyLib.AccessTools.Field(typeof(SkinEntryObject), "actorsPrefab");

        static Texture2D RenderSkin(ActorSkin s)
        {
            if (skinEntryPrefab == null)
            {
                var picker = Resources.FindObjectsOfTypeAll<SkinPicker>().FirstOrDefault();
                skinEntryPrefab = picker != null ? fEntryPrefab?.GetValue(picker) as GameObject : null;
                if (skinEntryPrefab == null) return null;
            }
            if (skinHolder == null) { skinHolder = new GameObject("RF Skin Render Holder"); skinHolder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(skinHolder); }
            var entry = UnityEngine.Object.Instantiate(skinEntryPrefab, skinHolder.transform);
            try
            {
                var seo = entry.GetComponent<SkinEntryObject>();
                var actors = seo != null ? fActors?.GetValue(seo) as GameObject : null;
                if (actors == null) return null;
                var skin = s ?? ActorManager.instance.defaultActorSkin;
                var rs = actors.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < rs.Length; i++) ActorManager.ApplyOverrideMeshSkin(rs[i], skin.characterSkin, i);
                var tex = new Texture2D(512, 512, TextureFormat.ARGB32, false, false);
                actors.SetActive(true);
                GamePreview.RenderSkinPreview(actors, tex);   // moves the soldiers into the preview rig
                return tex;
            }
            finally { UnityEngine.Object.Destroy(entry); }
        }

        void RefreshSkins()
        {
            foreach (var kv in skinCards)
            {
                bool on = Cur.skin == kv.Value;
                Selection.Mark(kv.Key, on, Theme.Interactive);   // the team's skin: confirmed selection (spec 6.1.1)
            }
        }

        void PickSkin(ActorSkin s)
        {
            Cur.skin = s; SoldierSides.Remember(team);
            Dirty(); RefreshSkins();
            Toast.Show("Skin: " + (s == null ? "Default" : s.name));
        }

        void CopyFromOther(bool weapons, bool vehicles, bool skin)
        {
            var other = Info(1 - team);
            if (weapons)
            {
                Cur.ClearWeaponEntries();
                foreach (var tw in other.availableWeapons.AllAsTieredWeaponEntries()) Cur.AddWeaponEntry(tw.entry, tw.tier);
            }
            if (vehicles)
            {
                Cur.ClearVehicles(); Cur.ClearTurrets();
                foreach (var s in Slots)
                    foreach (RarityTier tier in RarityTierUtils.AllTiers())
                        foreach (var v in (s.turret ? other.turretSlot[s.t] : other.vehicleSlot[s.v]).GetVehiclesInTier(tier).ToList())
                            if (s.turret) Cur.AddTurret(s.t, tier, v); else Cur.AddVehicle(s.v, tier, v);
            }
            if (skin) { Cur.skin = other.skin; SoldierSides.Remember(team); }
            Dirty();
            Toast.Show("Copied from " + GameManager.instance.GetTeamName(1 - team));
            ShowTab(tab);
        }

        void ResetOfficial()
        {
            Cur.ClearWeaponEntries(); Cur.AddDefaultWeapons();
            Cur.AddOfficialVehicles();
            SoldierSides.Reset(team);
            Dirty();
            Toast.Show("Official army restored");
            ShowTab(tab);
        }

        // ---------- team files (v0.64.2) ----------
        const string TeamFileLabel = "Team file";

        string TeamFileStatus()
        {
            string loaded = ""; bool dirty = false;
            try { loaded = TeamConfigPanel.loadedConfigs[team]; dirty = InstantActionConfigMenu.isTeamDirty[team]; } catch { }
            return TeamFiles.Status(loaded, dirty);
        }

        void AfterTeamFile() { previewAt = Time.unscaledTime + 0.4f; ShowTab(tab); }
        void OpenTeamFiles() { TeamFilesScreen.Show(team, AfterTeamFile); }
        void SaveTeamFile() { TeamFilesScreen.Save(team, () => { UpdateSub(); if (tab == 0) idRows.Refresh(); }); }

        // ================= weapons =================
        IEnumerable<WeaponManager.WeaponEntry> AllWeapons()
        {
            if (WeaponManager.instance == null) return Enumerable.Empty<WeaponManager.WeaponEntry>();
            OwnPlaces.Hide(); return WeaponManager.instance.allWeapons.Where(w => w != null && !w.hidden);
        }

        static string SlotCat(WeaponManager.WeaponEntry w) =>
            w.slot == WeaponManager.WeaponSlot.Primary ? "PRIMARY" : w.slot == WeaponManager.WeaponSlot.Secondary ? "SECONDARY" : "GEAR";

        void ShowWeapons()
        {
            var items = new List<EquipItem>();
            foreach (var w in AllWeapons())
            {
                var it = WeaponPicker.ToItem(w, items.Count);
                Bind(it);
                items.Add(it);
            }
            weaponView.BaseContext = GameManager.instance.GetTeamName(team).ToUpperInvariant();
            weaponView.Load(items, WeaponCats, weaponView.Items.Count > 0 ? weaponView.Tab : null);
        }

        // On for the team = the Selected state; the card's state line says how common it is.
        void Bind(EquipItem it)
        {
            var w = (WeaponManager.WeaponEntry)it.Ref;
            bool on = Cur.availableWeapons.IsAvailable(w, out var tier);
            it.Equipped = on;
            it.Note = on ? TierNames[(int)tier] : "Off";
            it.Tags.Clear();
            if (on) it.Tags.Add("ON");
            it.Tags.Add(SlotCat(w));
        }

        void RebindAll() { foreach (var it in weaponView.Items) Bind(it); weaponView.Refresh(null); }

        void ToggleWeapon(EquipItem it)
        {
            var w = (WeaponManager.WeaponEntry)it.Ref;
            if (Cur.IsWeaponEntryAvailable(w)) Cur.RemoveWeaponEntry(w); else Cur.AddWeaponEntry(w);
            Dirty(); Bind(it); weaponView.Refresh(it);
        }

        void CycleWeapon(EquipItem it)
        {
            var w = (WeaponManager.WeaponEntry)it.Ref;
            if (!Cur.availableWeapons.IsAvailable(w, out var tier)) Cur.AddWeaponEntry(w, RarityTier.Common);
            else Cur.AddWeaponEntry(w, (RarityTier)(((int)tier + 1) % 3));
            Dirty(); Bind(it); weaponView.Refresh(it);
        }

        string TierLine(WeaponManager.WeaponEntry w)
        {
            if (w == null) return "";
            bool on = Cur.availableWeapons.IsAvailable(w, out var tier);
            return !on ? "Off: " + GameManager.instance.GetTeamName(team) + " won't use it"
                : TierNames[(int)tier] + ": " + (tier == RarityTier.Common ? "carried normally" : tier == RarityTier.Uncommon ? "fewer soldiers carry it" : "only a few soldiers carry it");
        }

        void WeaponBulk()
        {
            var shown = weaponView.Shown.Select(i => (WeaponManager.WeaponEntry)i.Ref).ToList();
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Search weapons...", () => weaponView.OpenSearch()),
                new KeyValuePair<string, Action>("Next weapon pack", () => weaponView.CyclePack()),
                new KeyValuePair<string, Action>("Sort: " + EquipmentQuery.SortName(EquipmentQuery.NextSort(weaponView.Sort)), () => weaponView.CycleSort()),
                new KeyValuePair<string, Action>("Turn on every weapon shown", () => { foreach (var w in shown) if (!Cur.IsWeaponEntryAvailable(w)) Cur.AddWeaponEntry(w); Dirty(); RebindAll(); }),
                new KeyValuePair<string, Action>("Turn off every weapon shown", () => { foreach (var w in shown) Cur.RemoveWeaponEntry(w); Dirty(); RebindAll(); }),
                new KeyValuePair<string, Action>("Make every weapon shown common", () => { foreach (var w in shown) if (Cur.IsWeaponEntryAvailable(w)) Cur.AddWeaponEntry(w, RarityTier.Common); Dirty(); RebindAll(); }),
                new KeyValuePair<string, Action>("Reset to the default weapons", () => { Cur.ClearWeaponEntries(); Cur.AddDefaultWeapons(); Dirty(); RebindAll(); }),
                new KeyValuePair<string, Action>("Copy weapons from " + GameManager.instance.GetTeamName(1 - team), () => CopyFromOther(true, false, false)),
            };
            ActionMenu.Show("Weapons  ·  " + GameManager.instance.GetTeamName(team), items);
        }

        // ================= vehicles (UX-V01b) =================
        // The VEHICLES tab is VehicleRoster (VehicleRoster.cs): slot cards, pool management, the shared vehicle browser.
        VehicleSlotInfo SlotInfo(Slot s) => s.turret ? Cur.turretSlot[s.t] : Cur.vehicleSlot[s.v];

        void VehiclesDirty(int t)
        {
            try { InstantActionConfigMenu.SetTeamDirty(t, true); } catch { }
            previewAt = Time.unscaledTime + 0.4f;
            UpdateSub();
        }

        // ================= UX-V01 capture tour (developer-only) =================
        internal int ReviewTeam => team;
        internal VehicleRoster Roster => roster;
        // Shows the VEHICLES tab for team t with slot slotName focused (view state only).
        internal void ReviewVehicles(int t, string slotName)
        {
            team = Mathf.Clamp(t, 0, 1);
            if (tab != 2) ShowTab(2); else { UpdateSub(); roster.Show(team, false); }
            roster.ReviewFocus(team, slotName);
        }

        // ================= input =================
        public override bool OnTab(int dir) { ShowTab(((tab + dir) % 3 + 3) % 3); return true; }
        public override bool OnPrimary() { Close(); return true; }
        public override bool OnDirection(Vector2 d) => (tab == 0 && idRows.Direction(MenuNav.CurrentFocus, d)) || (tab == 2 && roster.Direction(MenuNav.CurrentFocus, d));

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Y)) { SwitchTeam(); return false; }
            if (tab == 0)
            {
                bool lt = pad.LTHeld, rt = pad.RTHeld;
                if (lt && !ltWas) CycleSkinChip(-1);
                if (rt && !rtWas) CycleSkinChip(1);
                ltWas = lt; rtWas = rt;
                if (pad.Pressed(Btn.X)) { OpenSkinSearch(); return true; }
                var fd = idRows.DefOf(focus);
                if (fd != null && fd.Label == TeamFileLabel && pad.Pressed(Btn.Back)) { SaveTeamFile(); return true; }
            }
            if (tab == 1)
            {
                bool lt = pad.LTHeld, rt = pad.RTHeld;
                if (lt && !ltWas) weaponView.CycleTab(-1);
                if (rt && !rtWas) weaponView.CycleTab(1);
                ltWas = lt; rtWas = rt;
                var it = weaponView.Focused();
                if (it != null && pad.Pressed(Btn.X)) CycleWeapon(it);
                if (pad.Pressed(Btn.Back)) WeaponBulk();
            }
            else if (tab == 2) roster.OnInput(pad, focus);
            return false;
        }

        public override void Tick()
        {
            var f = MenuNav.CurrentFocus;
            if (tab == 1)
            {
                weaponView.Tick();
                if (Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.Q)) weaponView.CycleTab(-1);
                else if (Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.E)) weaponView.CycleTab(1);
            }
            if (tab == 0 && skinRefocus && Kit.Top == this) { skinRefocus = false; var sf = skinCards.Keys.FirstOrDefault(); if (sf != null) MenuNav.RequestFocus(sf); }
            if (tab == 0 && Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.Q)) CycleSkinChip(-1);
            else if (tab == 0 && Kit.Top == this && !UiInput.Typing && Input.GetKeyDown(KeyCode.E)) CycleSkinChip(1);
            if (tab == 0 && skinQueue.Count > 0)
            {
                var kv = skinQueue.Dequeue();
                try
                {
                    var key = kv.Value ?? NullSkin;
                    if (!skinThumbs.TryGetValue(key, out var tex) || tex == null) { tex = RenderSkin(kv.Value); if (tex != null) skinThumbs[key] = tex; }
                    if (tex != null && kv.Key != null) { kv.Key.texture = tex; kv.Key.color = Theme.TextPrimary; var w = kv.Key.transform.Find("Wait"); if (w != null) w.gameObject.SetActive(false); }
                    if (tex == null) { NoPreview(kv.Key); NoPreviewAll(); }
                }
                catch (Exception ex) { Plugin.Log.LogWarning("Skin preview: " + ex.Message); NoPreview(kv.Key); NoPreviewAll(); }
            }
            if (tab == 2) roster.Tick();
            if (previewAt > 0f && Time.unscaledTime > previewAt) { previewAt = -1f; try { GamePreview.UpdatePreview(); } catch { } }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (tab == 0)
            {
                var def = idRows.DefOf(focus);
                if (def != null && def.Change != null) SettingsPanel.AddPrompt(p, def);
                else if (def != null && def.Label == TeamFileLabel) { p.Add(new KeyValuePair<string, string>("A", "Load file")); p.Add(new KeyValuePair<string, string>("View", "Save file")); }
                else p.Add(new KeyValuePair<string, string>("A", focus != null && skinCards.ContainsKey(focus) ? "Use skin" : "Select"));
                p.Add(new KeyValuePair<string, string>("X", "Search"));
                p.Add(new KeyValuePair<string, string>("LT RT", "Source"));
            }
            else if (tab == 1)
            {
                if (weaponView.Focused() != null)
                {
                    p.Add(new KeyValuePair<string, string>("A", "On/off"));
                    p.Add(new KeyValuePair<string, string>("X", "How common"));
                }
                else p.Add(new KeyValuePair<string, string>("A", "Select"));
                p.Add(new KeyValuePair<string, string>("LT RT", "Category"));
            }
            else if (tab == 2) roster.Prompts(p, focus);
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (tab == 1) p.Add(new KeyValuePair<string, string>("View", "Search, sort, all at once"));
            p.Add(new KeyValuePair<string, string>("Y", "Switch team"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            p.Add(new KeyValuePair<string, string>("B", "Done"));
        }
    }
}
