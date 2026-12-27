// UX-V01c single-player vehicle spawner: the pause entry (SANDBOX > VEHICLE SPAWNER, placed by PauseModel's extra
// section hook agreed with UX-05) and the spawn confirmation. The browser is the accepted vehicle browser in its
// SPAWN context (VehicleBrowser.ShowSpawn). Rules: VehicleSpawnModel; game work: SandboxSpawner.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class SandboxPause
    {
        public const string Key = "Vehicle Spawner Button", Section = "SANDBOX";
        static GameObject button; static Text label;
        static string lastReason = "~";

        // From Plugin start-up, before any pause menu is built (the caption is made from the registered section).
        public static void Register() => PauseModel.RegisterExtra(new PauseExtra { Key = Key, Section = Section });

        // Every frame while a pause menu exists (from Extras.EnsurePauseButton): create once, then keep the state true.
        public static void Ensure(Transform container, GameObject template)
        {
            SandboxSpawner.Tick();
            if (container == null) return;
            if (button == null)
            {
                if (template == null) return;
                button = UnityEngine.Object.Instantiate(template, container);
                button.name = Key;
                foreach (var t in button.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.text = "VEHICLE SPAWNER";
                foreach (var u in button.GetComponentsInChildren<Text>(true)) u.text = "VEHICLE SPAWNER";
                label = button.GetComponentInChildren<Text>(true);
                var b = button.GetComponent<Button>();
                b.onClick = new Button.ButtonClickedEvent();
                b.onClick.AddListener(Open);
                lastReason = "~";
            }
            if (!IngameMenuUi.IsOpen()) return;
            var why = SandboxSpawner.Unavailable();
            Screens.SetPauseSectionNote(PauseModel.SandboxGroup, why);   // every frame: the caption is rebuilt with the pause layout
            if (why == lastReason) return;
            lastReason = why;
            var btn = button.GetComponent<Button>();
            btn.interactable = why == null;
            if (label != null) label.color = why == null ? Theme.TextPrimary : Theme.TextDisabled;
        }

        static void Open()
        {
            var why = SandboxSpawner.Unavailable();
            if (why != null) { Toast.Show(why); return; }
            if (Plugin.Pad != null) Plugin.Pad.Consume(Btn.A);   // UX-05: the press that opened the browser must not pick a row
            VehicleBrowser.Instance.ShowSpawn(() => { if (button != null && IngameMenuUi.IsOpen()) MenuNav.RequestFocus(button); });
        }
    }

    // Confirmation (Nick's V01c brief): vehicle + art, actual location and distance, validity or the blocking reason,
    // neutral until occupied, no crew, the spawner limits, Confirm / Cancel. One SPAWN press creates at most one vehicle.
    internal class SpawnConfirmDialog : KitScreen
    {
        public static readonly SpawnConfirmDialog Instance = new SpawnConfirmDialog();
        protected override bool Modal => true;
        protected override bool CoversFooter => true;
        EquipItem item; SpawnPlan plan; Action<Vehicle> spawned;
        Text heading, source, where, whereNote, owner, crew, limits;
        Image art, artBack; Button spawnBtn, cancelBtn;
        bool busy;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            var rt = (RectTransform)p.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(1180, 640);
            Kit.Round(Kit.Img(p, Theme.Surface, true), Kit.Radius.Modal);
            float pad = Tokens.Space.XL;
            Kit.Label(p.transform, "SPAWN VEHICLE", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(pad, -60), new Vector2(-pad, -Tokens.Space.L));

            // picture (left)
            var box = Kit.Child("Art", p.transform);
            Kit.Fill(box, new Vector2(0, 0), new Vector2(0, 1), new Vector2(pad, 112), new Vector2(pad + 600, -72));
            artBack = Kit.Img(box, Theme.Thumbnail, true);
            var im = Kit.Child("Sprite", box.transform);
            Kit.Fill(im, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            art = Kit.Img(im, Theme.White(), false); art.preserveAspect = true;

            // facts (right)
            var col = Kit.Child("Column", p.transform);
            Kit.Fill(col, new Vector2(0, 0), new Vector2(1, 1), new Vector2(pad + 600 + Tokens.Space.XL, 112), new Vector2(-pad, -72));
            var v = col.AddComponent<VerticalLayoutGroup>(); v.spacing = Tokens.Space.S;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            heading = Line(col, 44, TS.Heading, FontStyle.Bold, Theme.TextPrimary);
            source = Line(col, 28, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            Gap(col, Tokens.Space.M);
            Line(col, 24, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary).text = "LOCATION";
            where = Line(col, 32, TS.Body, FontStyle.Bold, Theme.TextPrimary);
            whereNote = Line(col, 28, TS.Secondary, FontStyle.Normal, Theme.TextSecondary);
            Gap(col, Tokens.Space.M);
            Line(col, 24, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary).text = "WHEN IT ARRIVES";
            owner = Line(col, 28, TS.Secondary, FontStyle.Normal, Theme.TextPrimary);
            crew = Line(col, 28, TS.Secondary, FontStyle.Normal, Theme.TextPrimary);
            Gap(col, Tokens.Space.M);
            Line(col, 24, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary).text = "SPAWNER LIMITS";
            limits = Line(col, 28, TS.Secondary, FontStyle.Normal, Theme.TextPrimary);

            var act = Kit.Child("Actions", p.transform);
            Kit.Fill(act, new Vector2(0, 0), new Vector2(1, 0), new Vector2(pad, Tokens.Space.L), new Vector2(-pad, 88));
            var al = act.AddComponent<HorizontalLayoutGroup>(); al.spacing = Tokens.Space.M; al.childAlignment = TextAnchor.MiddleRight;
            al.childControlWidth = true; al.childControlHeight = true; al.childForceExpandWidth = false; al.childForceExpandHeight = true;
            cancelBtn = Kit.Button(act.transform, "CANCEL", Kit.Style.Secondary, Cancel, 220);
            spawnBtn = Kit.Button(act.transform, "SPAWN", Kit.Style.Primary, Spawn, 300);
        }

        static Text Line(GameObject col, float h, int size, FontStyle style, Color c)
        {
            var go = Kit.Child("Line", col.transform);
            var le = go.AddComponent<LayoutElement>(); le.minHeight = h; le.preferredHeight = -1;
            var t = Kit.Txt(go, "", size, style, c, TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
        static void Gap(GameObject col, float h) => Kit.Child("Gap", col.transform).AddComponent<LayoutElement>().preferredHeight = h;

        public static void Show(EquipItem it, SpawnPlan p, Action<Vehicle> onSpawned)
        {
            var d = Instance;
            d.item = it; d.plan = p; d.spawned = onSpawned; d.busy = false;
            d.Open();
            d.Bind();
            MenuNav.RequestFocus((p.Ok ? d.spawnBtn : d.cancelBtn).gameObject);
        }

        void Bind()
        {
            heading.text = item.Name;
            source.text = item.Pack + (item.Tags.Count > 0 ? "  ·  " + item.Tags[0] : "");
            var prefab = plan.Prefab;
            var spr = VehicleArt.Detail(prefab) ?? VehicleArt.Thumb(prefab);
            if (spr == null) VehicleArt.Want(prefab, true);
            art.sprite = spr; art.enabled = spr != null; artBack.enabled = spr == null;
            if (plan.Ok)
            {
                where.text = plan.Where; where.color = Theme.TextPrimary;
                whereNote.text = plan.Site != null ? "At an existing " + (plan.Kind == SpawnKind.Plane ? "airfield" : "boat") + " spawn of your team" : "Checked: ground, slope, water, room, soldiers and vehicles";
            }
            else
            {
                where.text = plan.Reason; where.color = Theme.Warning;
                whereNote.text = "Nothing will be created";
            }
            owner.text = VehicleSpawnModel.Ownership;
            crew.text = VehicleSpawnModel.Crew;
            SandboxSpawner.Counts(out var u, out var t);
            string lim = VehicleSpawnModel.LimitReason(u, t);
            limits.text = VehicleSpawnModel.LimitsLine(u, t) + (lim != null ? "\n" + lim : "");
            limits.color = lim != null ? Theme.Warning : Theme.TextPrimary;
            spawnBtn.interactable = plan.Ok && lim == null;
        }

        public override void Tick()
        {
            if (art != null && !art.enabled && plan != null)
            {
                var spr = VehicleArt.Detail(plan.Prefab);
                if (spr != null) { art.sprite = spr; art.enabled = true; artBack.enabled = false; }
            }
            VehicleArt.Tick();
        }

        void Spawn()
        {
            if (busy || !spawnBtn.interactable) return;
            busy = true;   // one press = one vehicle, even if the click and Start arrive in the same frame
            var v = SandboxSpawner.Spawn(plan, out var reason);
            if (v == null)
            {
                plan.Ok = false; plan.Reason = reason ?? "Nothing was created";
                Bind(); busy = false;
                MenuNav.RequestFocus(cancelBtn.gameObject);
                return;
            }
            Toast.Show("Spawned " + item.Name + " (" + plan.Where + "). Neutral until someone gets in.");
            var cb = spawned; Close(); cb?.Invoke(v);
        }

        void Cancel() { Close(); }
        public override bool OnBack() { Cancel(); return true; }
        public override bool OnPrimary() { Spawn(); return true; }
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (spawnBtn != null && spawnBtn.interactable) p.Add(new KeyValuePair<string, string>("Start", "Spawn"));
            p.Add(new KeyValuePair<string, string>("B", "Cancel"));
        }
    }
}
