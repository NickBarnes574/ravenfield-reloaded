// Team editor (opened from ARMIES & MUTATORS). Replaces the game's team, skin, weapon and vehicle
// screens with one controller-first screen. LB/RB = IDENTITY / WEAPONS / VEHICLES, Y = other team.
// Weapons and vehicles: A turns an item on or off, X changes how common it is. View = bulk actions.
// Everything writes straight into GameManager.instance.gameInfo.team[...], like the stock screens.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class TeamEditor : KitScreen
    {
        public static readonly TeamEditor Instance = new TeamEditor();
        static readonly string[] Tabs = { "IDENTITY", "WEAPONS", "VEHICLES" };
        static readonly Color[] TierColors = { new Color(0.92f, 0.93f, 0.95f), new Color(0.25f, 0.78f, 0.35f), new Color(0.25f, 0.62f, 0.95f) };
        static readonly string[] TierNames = { "COMMON", "UNCOMMON", "RARE" };

        int team, tab;
        Action onClosed;
        GameObject[] pages = new GameObject[3];
        float previewAt = -1f;

        // ---------- identity ----------
        SettingsPanel idRows;
        RectTransform skinGrid; ScrollRect skinScroll;
        readonly Dictionary<GameObject, ActorSkin> skinCards = new Dictionary<GameObject, ActorSkin>();
        readonly List<ActorSkin> skinOrder = new List<ActorSkin>();

        // ---------- weapons ----------
        static readonly string[] WeaponCats = { "ALL", "ON", "PRIMARY", "SECONDARY", "GEAR" };
        int weaponCat;
        RectTransform weaponChips, weaponGrid; ScrollRect weaponScroll;
        readonly Dictionary<GameObject, WeaponManager.WeaponEntry> weaponCards = new Dictionary<GameObject, WeaponManager.WeaponEntry>();
        Image wImage; Text wName, wMeta, wTier, wStats;

        // ---------- vehicles ----------
        struct Slot { public bool turret; public VehicleSpawner.VehicleSpawnType v; public TurretSpawner.TurretSpawnType t; public string name; }
        static readonly List<Slot> Slots = new List<Slot>();
        int slot;
        KitList slotList;
        RectTransform vehicleGrid; ScrollRect vehicleScroll;
        Text vehicleHeading, vName, vMeta;
        RawImage vImage;
        readonly Dictionary<GameObject, VehicleInfo> vehicleCards = new Dictionary<GameObject, VehicleInfo>();
        static readonly Dictionary<GameObject, Texture2D> thumbs = new Dictionary<GameObject, Texture2D>();
        readonly Queue<KeyValuePair<RawImage, VehicleInfo>> renderQueue = new Queue<KeyValuePair<RawImage, VehicleInfo>>();

        static TeamEditor()
        {
            Action<VehicleSpawner.VehicleSpawnType, string> v = (t, n) => Slots.Add(new Slot { v = t, name = n });
            Action<TurretSpawner.TurretSpawnType, string> tu = (t, n) => Slots.Add(new Slot { turret = true, t = t, name = n });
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
            Kit.Label(left.transform, "TEAM", 17, FontStyle.Bold, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            idRows = new SettingsPanel(left.transform);
            Kit.Fill(idRows.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));
            idRows.Changed = Dirty;

            var right = Kit.Child("Skins", p);
            Kit.Fill(right, new Vector2(0, 0), new Vector2(1, 1), new Vector2(740, 0), Vector2.zero);
            Kit.Label(right.transform, "SKIN", 17, FontStyle.Bold, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            skinGrid = Kit.VScroll(right.transform, "Grid", out skinScroll);
            Kit.Fill(skinScroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));
            Kit.Grid(skinGrid, new Vector2(262, 220), 14);
        }

        void BuildWeapons(Transform p)
        {
            var left = Kit.Child("Grid", p);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-600, 0));
            var chips = Kit.Child("Chips", left.transform);
            Kit.Fill(chips, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -50), Vector2.zero);
            var hl = chips.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 10; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            weaponChips = (RectTransform)chips.transform;
            weaponGrid = Kit.VScroll(left.transform, "Cards", out weaponScroll);
            Kit.Fill(weaponScroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -62));
            Kit.Grid(weaponGrid, new Vector2(250, 168), 12);

            var d = Kit.Child("Details", p);
            Kit.Fill(d, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-570, 0), Vector2.zero);
            Kit.Img(d, Kit.CardHi, true);
            var im = Kit.Child("Image", d.transform);
            Kit.Fill(im, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -250), new Vector2(-30, -24));
            wImage = Kit.Img(im, Color.white, false); wImage.preserveAspect = true;
            wName = Kit.Label(d.transform, "", 36, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -320), new Vector2(-30, -268));
            wMeta = Kit.Label(d.transform, "", 19, FontStyle.Normal, Kit.Muted, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -356), new Vector2(-30, -322));
            wTier = Kit.Label(d.transform, "", 21, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -440), new Vector2(-30, -372));
            wTier.supportRichText = true; wTier.lineSpacing = 1.25f;
            wStats = Kit.Label(d.transform, "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(30, 24), new Vector2(-30, -456));
            wStats.supportRichText = true; wStats.lineSpacing = 1.4f;
        }

        void BuildVehicles(Transform p)
        {
            var left = Kit.Child("Slots", p);
            Kit.Fill(left, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(400, 0));
            Kit.Label(left.transform, "SLOTS", 17, FontStyle.Bold, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            slotList = new KitList(left.transform, "Rows", 6, CreateSlotRow, BindSlotRow);
            Kit.Fill(slotList.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));

            var mid = Kit.Child("Vehicles", p);
            Kit.Fill(mid, new Vector2(0, 0), new Vector2(1, 1), new Vector2(430, 0), new Vector2(-560, 0));
            vehicleHeading = Kit.Label(mid.transform, "", 17, FontStyle.Bold, Kit.Dim, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -30), Vector2.zero);
            vehicleGrid = Kit.VScroll(mid.transform, "Cards", out vehicleScroll);
            Kit.Fill(vehicleScroll.gameObject, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -40));
            Kit.Grid(vehicleGrid, new Vector2(282, 206), 12);

            var d = Kit.Child("Details", p);
            Kit.Fill(d, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-530, 0), Vector2.zero);
            Kit.Img(d, Kit.CardHi, true);
            var im = Kit.Child("Image", d.transform);
            Kit.Fill(im, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -380), new Vector2(-24, -24));
            vImage = im.AddComponent<RawImage>(); vImage.raycastTarget = false; vImage.enabled = false;
            vName = Kit.Label(d.transform, "", 34, FontStyle.Bold, Color.white, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -450), new Vector2(-30, -396));
            vMeta = Kit.Label(d.transform, "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 1), new Vector2(30, 24), new Vector2(-30, -460));
            vMeta.supportRichText = true; vMeta.lineSpacing = 1.35f;
        }

        // ================= open / switch =================
        public static void Show(int team, Action closed)
        {
            var e = Instance;
            e.team = Mathf.Clamp(team, 0, 1); e.onClosed = closed; e.tab = 0;
            e.Open();
            e.ShowTab(0);
        }

        public override void OnHidden()
        {
            renderQueue.Clear(); skinQueue.Clear();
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
            else ShowVehicles(true);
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
                new SettingDef { Label = "MORE", Header = true },
                new SettingDef { Label = "Copy everything from " + GameManager.instance.GetTeamName(1 - team), Value = () => "", Activate = () => CopyFromOther(true, true, true) },
                new SettingDef { Label = "Reset to the official army", Value = () => "", Activate = ResetOfficial },
                new SettingDef { Label = "Load or save a team file (game screen)", Value = () => "", Activate = GameTeamScreen },
            };
            idRows.Set(defs);
            BuildSkins();
            idRows.Rows.Focus(0);
        }

        void BuildSkins()
        {
            Kit.Clear(skinGrid); skinCards.Clear(); skinOrder.Clear(); skinQueue.Clear();
            skinOrder.Add(null);
            try { if (ModManager.instance != null && ModManager.instance.actorSkins != null) skinOrder.AddRange(ModManager.instance.actorSkins.Where(s => s != null)); } catch { }
            var known = Resources.FindObjectsOfTypeAll<SkinEntryObject>();
            foreach (var s in skinOrder)
            {
                var skin = s;
                var go = Kit.Child("RF Skin", skinGrid);
                Kit.MakeCard(go, Kit.Card).onClick.AddListener(() => PickSkin(skin));
                var pic = Kit.Child("Pic", go.transform);
                Kit.Fill(pic, Vector2.zero, Vector2.one, new Vector2(6, 50), new Vector2(-6, -6));
                var raw = pic.AddComponent<RawImage>(); raw.raycastTarget = false;
                Texture2D tex = null;
                foreach (var k in known) { try { if (k != null && k.CastedEntry != null && k.CastedEntry.skin == s && k.CastedEntry.texture != null) { tex = k.CastedEntry.texture; break; } } catch { } }
                if (tex == null) skinThumbs.TryGetValue(s ?? NullSkin, out tex);
                if (tex != null) raw.texture = tex; else { raw.color = new Color(1, 1, 1, 0.04f); skinQueue.Enqueue(new KeyValuePair<RawImage, ActorSkin>(raw, s)); }
                var t = Kit.Label(go.transform, s == null ? "DEFAULT" : s.name.ToUpperInvariant(), 18, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 48));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = 18;
                var check = Kit.Child("Check", go.transform);
                Kit.Fill(check, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-54, -54), new Vector2(-10, -10));
                Kit.Img(check, Kit.Accent, true);
                Kit.Label(check.transform, "✓", 26, FontStyle.Bold, Kit.Dark, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                skinCards[go] = s;
            }
            RefreshSkins();
        }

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
                kv.Key.transform.Find("Check").gameObject.SetActive(on);
                kv.Key.GetComponent<Image>().color = on ? Kit.CardOn : Kit.Card;
            }
        }

        void PickSkin(ActorSkin s)
        {
            Cur.skin = s;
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
            if (skin) Cur.skin = other.skin;
            Dirty();
            Toast.Show("Copied from " + GameManager.instance.GetTeamName(1 - team));
            ShowTab(tab);
        }

        void ResetOfficial()
        {
            Cur.ClearWeaponEntries(); Cur.AddDefaultWeapons();
            Cur.AddOfficialVehicles();
            Cur.skin = null;
            Dirty();
            Toast.Show("Official army restored");
            ShowTab(tab);
        }

        void GameTeamScreen()
        {
            var ia = InstantActionConfigMenu.instance;
            if (ia == null) return;
            MatchScreen.ReopenTab = ArmiesScreen.Instance;
            Kit.CloseAll();
            if (team == 0) ia.DisplayTeamConfigEagle(); else ia.DisplayTeamConfigRaven();
        }

        // ================= weapons =================
        IEnumerable<WeaponManager.WeaponEntry> AllWeapons()
        {
            if (WeaponManager.instance == null) return Enumerable.Empty<WeaponManager.WeaponEntry>();
            return WeaponManager.instance.allWeapons.Where(w => w != null && !w.hidden)
                .OrderBy(w => (int)w.slot).ThenBy(w => w.sortPriority).ThenBy(w => w.name);
        }

        void ShowWeapons()
        {
            Kit.Clear(weaponChips);
            for (int i = 0; i < WeaponCats.Length; i++)
            {
                int idx = i;
                var b = Kit.Button(weaponChips, WeaponCats[i], i == weaponCat ? Kit.Style.Primary : Kit.Style.Ghost, () => { weaponCat = idx; ShowWeapons(); }, 120);
                b.gameObject.name = "RF Chip " + WeaponCats[i];
            }
            Kit.Clear(weaponGrid); weaponCards.Clear();
            GameObject first = null;
            foreach (var w in AllWeapons())
            {
                if (!WeaponShown(w)) continue;
                var e = w;
                var go = Kit.Child("RF Weapon", weaponGrid);
                Kit.MakeCard(go, Kit.Card).onClick.AddListener(() => ToggleWeapon(e));
                go.AddComponent<KitRightClick>().action = () => CycleWeapon(e);
                var im = Kit.Child("Image", go.transform);
                Kit.Fill(im, Vector2.zero, Vector2.one, new Vector2(14, 48), new Vector2(-14, -12));
                var img = Kit.Img(im, Color.white, false); img.preserveAspect = true; img.sprite = w.uiSprite; img.enabled = w.uiSprite != null;
                var t = Kit.Label(go.transform, w.name.ToUpperInvariant(), 17, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 4), new Vector2(-104, 44));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = 17;
                var pill = Kit.Child("Pill", go.transform);
                Kit.Fill(pill, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-100, 10), new Vector2(-10, 38));
                Kit.Img(pill, Color.white, true);
                Kit.Label(pill.transform, "", 13, FontStyle.Bold, Kit.Dark, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).name = "T";
                weaponCards[go] = w;
                BindWeapon(go, w);
                if (first == null) first = go;
            }
            weaponScroll.verticalNormalizedPosition = 1f;
            shownWeapon = null;
            if (first != null) MenuNav.RequestFocus(first); else MenuNav.RequestFocus(weaponChips.GetChild(weaponCat).gameObject);
        }

        bool WeaponShown(WeaponManager.WeaponEntry w)
        {
            switch (weaponCat)
            {
                case 1: return Cur.IsWeaponEntryAvailable(w);
                case 2: return w.slot == WeaponManager.WeaponSlot.Primary;
                case 3: return w.slot == WeaponManager.WeaponSlot.Secondary;
                case 4: return w.slot == WeaponManager.WeaponSlot.Gear || w.slot == WeaponManager.WeaponSlot.LargeGear;
            }
            return true;
        }

        void BindWeapon(GameObject go, WeaponManager.WeaponEntry w)
        {
            bool on = Cur.availableWeapons.IsAvailable(w, out var tier);
            var pill = go.transform.Find("Pill");
            pill.GetComponent<Image>().color = on ? TierColors[(int)tier] : new Color(1, 1, 1, 0.1f);
            var t = pill.Find("T").GetComponent<Text>();
            t.text = on ? TierNames[(int)tier] : "OFF"; t.color = on ? Kit.Dark : Kit.Muted;
            go.transform.Find("Image").GetComponent<Image>().color = on ? Color.white : new Color(1, 1, 1, 0.3f);
            go.GetComponent<Image>().color = on ? Kit.CardOn : Kit.Card;
        }

        void RefreshWeapon(WeaponManager.WeaponEntry w)
        {
            foreach (var kv in weaponCards) if (kv.Value == w) BindWeapon(kv.Key, w);
            shownWeapon = null;
        }

        void ToggleWeapon(WeaponManager.WeaponEntry w)
        {
            if (Cur.IsWeaponEntryAvailable(w)) Cur.RemoveWeaponEntry(w); else Cur.AddWeaponEntry(w);
            Dirty(); RefreshWeapon(w);
        }

        void CycleWeapon(WeaponManager.WeaponEntry w)
        {
            if (!Cur.availableWeapons.IsAvailable(w, out var tier)) Cur.AddWeaponEntry(w, RarityTier.Common);
            else Cur.AddWeaponEntry(w, (RarityTier)(((int)tier + 1) % 3));
            Dirty(); RefreshWeapon(w);
        }

        WeaponManager.WeaponEntry shownWeapon;
        void UpdateWeaponDetails(GameObject focus)
        {
            WeaponManager.WeaponEntry w = null;
            if (focus != null) weaponCards.TryGetValue(focus, out w);
            if (w == null || w == shownWeapon) return;
            shownWeapon = w;
            wImage.sprite = w.uiSprite; wImage.enabled = w.uiSprite != null;
            wName.text = w.name.ToUpperInvariant();
            wMeta.text = WeaponPicker.SlotName(w.slot) + "  ·  " + WeaponPicker.SourceName(w) + (w.tags != null && w.tags.Length > 0 ? "  ·  " + string.Join(", ", w.tags.Take(3).ToArray()) : "");
            bool on = Cur.availableWeapons.IsAvailable(w, out var tier);
            wTier.text = !on ? "<color=#9aa0aa>OFF</color>  ·  " + GameManager.instance.GetTeamName(team) + " won't use it"
                : "<color=#" + ColorUtility.ToHtmlStringRGB(TierColors[(int)tier]) + ">" + TierNames[(int)tier] + "</color>  ·  "
                  + (tier == RarityTier.Common ? "carried normally" : tier == RarityTier.Uncommon ? "fewer soldiers carry it" : "only a few soldiers carry it");
            wStats.text = WeaponPicker.Stats(w);
        }

        void WeaponBulk()
        {
            var shown = weaponCards.Values.ToList();
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Turn on every weapon shown", () => { foreach (var w in shown) if (!Cur.IsWeaponEntryAvailable(w)) Cur.AddWeaponEntry(w); Dirty(); ShowWeapons(); }),
                new KeyValuePair<string, Action>("Turn off every weapon shown", () => { foreach (var w in shown) Cur.RemoveWeaponEntry(w); Dirty(); ShowWeapons(); }),
                new KeyValuePair<string, Action>("Make every weapon shown common", () => { foreach (var w in shown) if (Cur.IsWeaponEntryAvailable(w)) Cur.AddWeaponEntry(w, RarityTier.Common); Dirty(); ShowWeapons(); }),
                new KeyValuePair<string, Action>("Reset to the default weapons", () => { Cur.ClearWeaponEntries(); Cur.AddDefaultWeapons(); Dirty(); ShowWeapons(); }),
                new KeyValuePair<string, Action>("Copy weapons from " + GameManager.instance.GetTeamName(1 - team), () => CopyFromOther(true, false, false)),
            };
            ActionMenu.Show("Weapons  ·  " + GameManager.instance.GetTeamName(team), items);
        }

        // ================= vehicles =================
        IEnumerable<VehicleInfo> SlotVehicles(Slot s)
        {
            var list = new List<VehicleInfo>();
            try
            {
                var am = ActorManager.instance;
                if (s.turret) { int i = Array.IndexOf(TurretSpawner.ALL_TURRET_TYPES, s.t); if (i >= 0 && i < am.defaultTurretPrefabs.Length) list.Add(VehicleInfo.GetFromPrefab(am.defaultTurretPrefabs[i])); }
                else { int i = Array.IndexOf(VehicleSpawner.ALL_VEHICLE_TYPES, s.v); if (i >= 0 && i < am.defaultVehiclePrefabs.Length) list.Add(VehicleInfo.GetFromPrefab(am.defaultVehiclePrefabs[i])); }
                var mm = ModManager.instance;
                foreach (ModManager.SecretVehicleUnlocks u in Enum.GetValues(typeof(ModManager.SecretVehicleUnlocks)))
                {
                    if (!PlayerPrefs.HasKey(u.ToString()) || mm.secretVehicles == null || (int)u >= mm.secretVehicles.Length) continue;
                    var e = mm.secretVehicles[(int)u];
                    if (e != null && e.vehicle != null && e.isTurret == s.turret && (s.turret ? e.turretType == s.t : e.vehicleType == s.v)) list.Add(e.vehicle);
                }
                if (mm.loadedVehicleData != null)
                    foreach (var e in mm.loadedVehicleData)
                        if (e != null && e.vehicle != null && e.isTurret == s.turret && (s.turret ? e.turretType == s.t : e.vehicleType == s.v)) list.Add(e.vehicle);
                // Anything the team already has in this slot (e.g. put there with the game's screen).
                var info = SlotInfo(s);
                foreach (RarityTier tier in RarityTierUtils.AllTiers()) list.AddRange(info.GetVehiclesInTier(tier));
            }
            catch (Exception ex) { Plugin.Log.LogWarning("Team vehicles: " + ex.Message); }
            return list.Where(v => v != null && v.prefab != null).Distinct();
        }

        VehicleSlotInfo SlotInfo(Slot s) => s.turret ? Cur.turretSlot[s.t] : Cur.vehicleSlot[s.v];

        GameObject CreateSlotRow(RectTransform parent)
        {
            var go = Kit.Child("RF Vehicle Slot", parent);
            go.AddComponent<LayoutElement>().preferredHeight = 62;
            var b = Kit.MakeCard(go, Kit.Card);
            var stripe = Kit.Child("Stripe", go.transform);
            Kit.Fill(stripe, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 10), new Vector2(6, -10));
            Kit.Img(stripe, Kit.Accent, true);
            Kit.Label(go.transform, "", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(20, 0), new Vector2(-90, 0)).name = "Name";
            Kit.Label(go.transform, "", 17, FontStyle.Normal, Kit.Muted, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(-18, 0)).name = "Count";
            b.onClick.AddListener(() => { int i = slotList.IndexOf(go); if (i >= 0) { slot = i; ShowVehicles(false); FocusFirstVehicle(); } });
            return go;
        }

        void BindSlotRow(GameObject go, int i)
        {
            var s = Slots[i];
            go.transform.Find("Name").GetComponent<Text>().text = s.name;
            int n = 0;
            try { var info = SlotInfo(s); foreach (RarityTier t in RarityTierUtils.AllTiers()) n += info.GetVehiclesInTier(t).Count; } catch { }
            var c = go.transform.Find("Count").GetComponent<Text>();
            c.text = n == 0 ? "none" : n + " on"; c.color = n == 0 ? new Color(1f, 0.55f, 0.45f) : Kit.Muted;
            go.transform.Find("Stripe").gameObject.SetActive(i == slot);
            go.GetComponent<Image>().color = i == slot ? Kit.CardOn : Kit.Card;
        }

        void ShowVehicles(bool focusSlots)
        {
            slotList.SetCount(Slots.Count);
            var s = Slots[slot];
            vehicleHeading.text = s.name.ToUpperInvariant() + "  ·  A on/off  ·  X how common";
            Kit.Clear(vehicleGrid); vehicleCards.Clear(); renderQueue.Clear();
            foreach (var v in SlotVehicles(s))
            {
                var veh = v;
                var go = Kit.Child("RF Vehicle", vehicleGrid);
                Kit.MakeCard(go, Kit.Card).onClick.AddListener(() => ToggleVehicle(veh));
                go.AddComponent<KitRightClick>().action = () => CycleVehicle(veh);
                var pic = Kit.Child("Pic", go.transform);
                Kit.Fill(pic, Vector2.zero, Vector2.one, new Vector2(6, 48), new Vector2(-6, -6));
                var raw = pic.AddComponent<RawImage>(); raw.raycastTarget = false;
                if (thumbs.TryGetValue(v.prefab, out var tex) && tex != null) raw.texture = tex; else { raw.color = new Color(1, 1, 1, 0.03f); renderQueue.Enqueue(new KeyValuePair<RawImage, VehicleInfo>(raw, v)); }
                var t = Kit.Label(go.transform, (v.name ?? "?").ToUpperInvariant(), 17, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 4), new Vector2(-104, 44));
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = 17;
                var pill = Kit.Child("Pill", go.transform);
                Kit.Fill(pill, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-100, 10), new Vector2(-10, 38));
                Kit.Img(pill, Color.white, true);
                Kit.Label(pill.transform, "", 13, FontStyle.Bold, Kit.Dark, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).name = "T";
                vehicleCards[go] = v;
                BindVehicle(go, v);
            }
            vehicleScroll.verticalNormalizedPosition = 1f;
            shownVehicle = null;
            if (focusSlots) slotList.Focus(slot);
        }

        void FocusFirstVehicle()
        {
            if (vehicleGrid.childCount > 0) MenuNav.RequestFocus(vehicleGrid.GetChild(0).gameObject);
        }

        void BindVehicle(GameObject go, VehicleInfo v)
        {
            bool on = SlotInfo(Slots[slot]).IsAvailable(v, out var tier);
            var pill = go.transform.Find("Pill");
            pill.GetComponent<Image>().color = on ? TierColors[(int)tier] : new Color(1, 1, 1, 0.1f);
            var t = pill.Find("T").GetComponent<Text>();
            t.text = on ? TierNames[(int)tier] : "OFF"; t.color = on ? Kit.Dark : Kit.Muted;
            var raw = go.transform.Find("Pic").GetComponent<RawImage>();
            if (raw.texture != null) raw.color = on ? Color.white : new Color(1, 1, 1, 0.35f);
            go.GetComponent<Image>().color = on ? Kit.CardOn : Kit.Card;
        }

        void RefreshVehicles()
        {
            foreach (var kv in vehicleCards) BindVehicle(kv.Key, kv.Value);
            slotList.Refresh();
            shownVehicle = null;
        }

        void SetVehicle(VehicleInfo v, RarityTier? tier)
        {
            var s = Slots[slot];
            if (s.turret) { Cur.RemoveTurret(s.t, v); if (tier.HasValue) Cur.AddTurret(s.t, tier.Value, v); }
            else { Cur.RemoveVehicle(s.v, v); if (tier.HasValue) Cur.AddVehicle(s.v, tier.Value, v); }
            Dirty(); RefreshVehicles();
        }

        void ToggleVehicle(VehicleInfo v) { bool on = SlotInfo(Slots[slot]).IsAvailable(v, out _); SetVehicle(v, on ? (RarityTier?)null : RarityTier.Common); }

        void CycleVehicle(VehicleInfo v)
        {
            bool on = SlotInfo(Slots[slot]).IsAvailable(v, out var tier);
            SetVehicle(v, on ? (RarityTier)(((int)tier + 1) % 3) : RarityTier.Common);
        }

        VehicleInfo shownVehicle;
        void UpdateVehicleDetails(GameObject focus)
        {
            VehicleInfo v = null;
            if (focus != null) vehicleCards.TryGetValue(focus, out v);
            if (v == null || v == shownVehicle) return;
            shownVehicle = v;
            vImage.texture = thumbs.TryGetValue(v.prefab, out var tex) ? tex : null; vImage.enabled = vImage.texture != null;
            vName.text = (v.name ?? "").ToUpperInvariant();
            bool on = SlotInfo(Slots[slot]).IsAvailable(v, out var tier);
            string src = v.sourceMod != null && !v.sourceMod.isOfficialContent ? v.sourceMod.title : "Official";
            vMeta.text = "<color=#9aa0aa>Slot</color>   " + Slots[slot].name + "\n<color=#9aa0aa>Source</color>   " + src + "\n"
                + (!on ? "<color=#9aa0aa>OFF</color>  ·  won't spawn for " + GameManager.instance.GetTeamName(team)
                       : "<color=#" + ColorUtility.ToHtmlStringRGB(TierColors[(int)tier]) + ">" + TierNames[(int)tier] + "</color>  ·  "
                         + (tier == RarityTier.Common ? "spawns normally" : tier == RarityTier.Uncommon ? "spawns less often" : "spawns rarely"))
                + "\n\nIf a slot has nothing on, maps spawn nothing there for this team.";
        }

        void VehicleBulk()
        {
            var s = Slots[slot];
            var shown = vehicleCards.Values.ToList();
            var items = new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Turn on everything in " + s.name, () => { foreach (var v in shown) if (!SlotInfo(s).IsAvailable(v, out _)) SetVehicle(v, RarityTier.Common); }),
                new KeyValuePair<string, Action>("Turn off everything in " + s.name, () => { foreach (var v in shown) SetVehicle(v, null); }),
                new KeyValuePair<string, Action>("Reset all slots to the official vehicles", () => { Cur.AddOfficialVehicles(); Dirty(); ShowVehicles(false); FocusFirstVehicle(); }),
                new KeyValuePair<string, Action>("Copy vehicles from " + GameManager.instance.GetTeamName(1 - team), () => CopyFromOther(false, true, false)),
            };
            ActionMenu.Show("Vehicles  ·  " + GameManager.instance.GetTeamName(team), items);
        }

        // ================= input =================
        public override bool OnTab(int dir) { ShowTab(((tab + dir) % 3 + 3) % 3); return true; }
        public override bool OnPrimary() { Close(); return true; }
        public override bool OnDirection(Vector2 d) => tab == 0 && idRows.Direction(MenuNav.CurrentFocus, d);

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Y)) { SwitchTeam(); return false; }
            if (tab == 1)
            {
                if (focus != null && weaponCards.TryGetValue(focus, out var w) && pad.Pressed(Btn.X)) CycleWeapon(w);
                if (pad.Pressed(Btn.Back)) WeaponBulk();
            }
            else if (tab == 2)
            {
                if (focus != null && vehicleCards.TryGetValue(focus, out var v) && pad.Pressed(Btn.X)) CycleVehicle(v);
                if (pad.Pressed(Btn.Back)) VehicleBulk();
            }
            return false;
        }

        public override void Tick()
        {
            var f = MenuNav.CurrentFocus;
            if (tab == 1) UpdateWeaponDetails(f);
            if (tab == 0 && skinQueue.Count > 0)
            {
                var kv = skinQueue.Dequeue();
                try
                {
                    var key = kv.Value ?? NullSkin;
                    if (!skinThumbs.TryGetValue(key, out var tex) || tex == null) { tex = RenderSkin(kv.Value); if (tex != null) skinThumbs[key] = tex; }
                    if (tex != null && kv.Key != null) { kv.Key.texture = tex; kv.Key.color = Color.white; }
                    if (tex == null) skinQueue.Clear();
                }
                catch (Exception ex) { Plugin.Log.LogWarning("Skin preview: " + ex.Message); skinQueue.Clear(); }
            }
            if (tab == 2)
            {
                // Highlighting a slot shows its vehicles.
                int si = slotList.IndexOf(f);
                if (si >= 0 && si != slot) { slot = si; ShowVehicles(false); }
                UpdateVehicleDetails(f);
                // Render one vehicle thumbnail per frame.
                if (renderQueue.Count > 0)
                {
                    var kv = renderQueue.Dequeue();
                    try
                    {
                        if (kv.Key != null && kv.Value.prefab != null)
                        {
                            if (!thumbs.TryGetValue(kv.Value.prefab, out var tex) || tex == null)
                            {
                                tex = new Texture2D(512, 512, TextureFormat.ARGB32, false, false);
                                GamePreview.RenderVehiclePreview(kv.Value.prefab, -1, tex);
                                thumbs[kv.Value.prefab] = tex;
                            }
                            kv.Key.texture = tex; kv.Key.color = Color.white;
                            foreach (var c in vehicleCards) if (c.Value == kv.Value) BindVehicle(c.Key, c.Value);
                            shownVehicle = null;
                        }
                    }
                    catch (Exception ex) { Plugin.Log.LogWarning("Vehicle preview: " + ex.Message); renderQueue.Clear(); }
                }
            }
            if (previewAt > 0f && Time.unscaledTime > previewAt) { previewAt = -1f; try { GamePreview.UpdatePreview(); } catch { } }
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (tab == 0)
            {
                var def = idRows.DefOf(focus);
                if (def != null && def.Change != null) p.Add(new KeyValuePair<string, string>("DLR", "Change"));
                else p.Add(new KeyValuePair<string, string>("A", focus != null && skinCards.ContainsKey(focus) ? "Use skin" : "Select"));
            }
            else if (tab == 1 && focus != null && weaponCards.ContainsKey(focus))
            {
                p.Add(new KeyValuePair<string, string>("A", "On/off"));
                p.Add(new KeyValuePair<string, string>("X", "How common"));
            }
            else if (tab == 2 && focus != null && vehicleCards.ContainsKey(focus))
            {
                p.Add(new KeyValuePair<string, string>("A", "On/off"));
                p.Add(new KeyValuePair<string, string>("X", "How common"));
            }
            else p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (tab != 0) p.Add(new KeyValuePair<string, string>("View", "All at once"));
            p.Add(new KeyValuePair<string, string>("Y", "Switch team"));
            p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            p.Add(new KeyValuePair<string, string>("B", "Done"));
        }
    }
}
