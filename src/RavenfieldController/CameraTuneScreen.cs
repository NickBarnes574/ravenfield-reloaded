// Pause > CAMERA (CAM-5, wireframes "Per-vehicle camera tuning", Nick 11 Dec): tune the camera of the vehicle you're
// in while the game keeps rendering beside the panel. "Applies to" picks this vehicle (an override saved in
// RavenfieldReloaded.vehicle-cameras.json, see CameraOverrides) or the whole vehicle type (the same values as
// Settings > VEHICLES). Hold LT to preview the aim view (aim rows appear), Y toggles first / third person, X resets
// the row, B closes. Local only.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class CameraTuneScreen : KitScreen
    {
        public static readonly CameraTuneScreen Instance = new CameraTuneScreen();
        public static void Show() { if (!Instance.IsOpen && Seated() != null) Instance.Open(); }

        protected override bool Modal => true;
        protected override bool HasFooter => false;

        const float Gap = Tokens.Space.XXL, Pad = Tokens.Space.XL, PanelW = 760f, HeadH = 130f, FootH = 120f;

        RectTransform panel;
        Text title, sub, note;
        SettingsPanel rows;
        bool built, thisVehicle = true, aimRows;
        Vehicle veh;

        static Vehicle Seated()
        {
            var a = LocalPlayer.actor;
            return a != null && !a.dead && a.IsSeated() && a.seat != null ? a.seat.vehicle : null;
        }

        protected override void Build()
        {
            var bd = Root.transform.Find("Backdrop");
            if (bd != null) bd.GetComponent<Image>().color = Theme.Clear;   // the game view stays visible (live preview)
            Kit.Fill(Body.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var p = Kit.Child("Camera Panel", Body);
            panel = (RectTransform)p.transform;
            Kit.Fill(p, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-PanelW - Gap, Gap), new Vector2(-Gap, -Gap));
            Kit.Img(p, Theme.Background, true).raycastTarget = true; KitHousing.Round(p);

            Kit.Label(panel, "CAMERA", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 22), new Vector2(-Pad, -Pad));
            title = Kit.Label(panel, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - 66), new Vector2(-Pad, -Pad - 26));
            sub = Kit.Label(panel, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -HeadH), new Vector2(-Pad, -Pad - 70));

            var r = Kit.Child("Rows", panel);
            Kit.Fill(r, Vector2.zero, Vector2.one, new Vector2(Pad, FootH), new Vector2(-Pad, -HeadH - 8));
            rows = new SettingsPanel(r.transform);
            Kit.Fill(rows.Rows.Rect.gameObject, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            note = Kit.Label(panel, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(Pad, 64), new Vector2(-Pad, FootH - 4));
            note.horizontalOverflow = HorizontalWrapMode.Wrap;

            var foot = Kit.Child("Footer Prompts", panel);
            Kit.Fill(foot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Pad, Pad - 8), new Vector2(-Pad, Pad - 8 + 40));
            var fl = foot.AddComponent<HorizontalLayoutGroup>();
            fl.childAlignment = TextAnchor.MiddleRight; fl.spacing = Tokens.Space.L; fl.childControlWidth = true; fl.childControlHeight = true;
            fl.childForceExpandWidth = false; fl.childForceExpandHeight = false;
            Kit.Prompt((RectTransform)foot.transform, "A|Enter", "Change", false);
            Kit.Prompt((RectTransform)foot.transform, "Y|V", "View", false);
            Kit.Prompt((RectTransform)foot.transform, "X|R", "Reset", false);
            Kit.Prompt((RectTransform)foot.transform, "LT|Mouse1", "Preview aim", false);
            Kit.Prompt((RectTransform)foot.transform, "B|Esc", "Done", false);
            built = true;
        }

        public override void OnShown()
        {
            veh = Seated();
            thisVehicle = true; aimRows = false;
            Screens.ShowPauseScrim(false);   // the pause scrim darkens the live view; clear it while tuning
            Rebuild();
            int first = rows.Defs.FindIndex(x => !x.Header);
            if (first >= 0) rows.Rows.Focus(first);
        }

        public override void OnHidden()
        {
            CamAim.Preview = false;
            Screens.ShowPauseScrim(true);
            CameraOverrides.Save();
        }

        VehCategory Type => CameraSettings.CategoryOf(veh);

        void Rebuild()
        {
            if (!built || veh == null) return;
            var t = Type;
            title.text = veh.name.Replace("(Clone)", "").Trim().ToUpperInvariant();
            string key = VehicleFrame.KeyOf(veh);
            string src = key.StartsWith("vanilla/") ? "Ravenfield" : "Workshop " + key.Substring(0, Mathf.Max(0, key.IndexOf('/')));
            sub.text = CameraModel.TypeName(t) + "  ·  " + src + "  ·  framing " + CameraSettings.Framing;
            note.text = thisVehicle
                ? "Rows marked ● are saved for this vehicle only (BepInEx/config/RavenfieldReloaded.vehicle-cameras.json). Rows reading Type follow Settings > VEHICLES. Local only: never sent in co-op."
                : "Changes here are the " + CameraModel.TypeName(t) + " settings, the same as Settings > VEHICLES > Editing: " + CameraModel.TypeName(t) + ".";

            var defs = new List<SettingDef>();
            defs.Add(new SettingDef
            {
                Label = "Applies to",
                Value = () => thisVehicle ? "This vehicle" : "All " + CameraModel.TypeName(Type).ToLowerInvariant() + "s",
                Change = d => { thisVehicle = !thisVehicle; pending = true; },
            });
            var fields = new List<CamField> { CamField.Distance, CamField.Height };
            if (thisVehicle) fields.Add(CamField.Side);
            fields.Add(CamField.ThirdFov); fields.Add(CamField.AimZoom); fields.Add(CamField.ThirdMotion); fields.Add(CamField.FirstFov); fields.Add(CamField.FirstAimZoom); fields.Add(CamField.Motion);
            if (aimRows) { fields.Add(CamField.AimDistance); fields.Add(CamField.AimHeight); fields.Add(CamField.AimAngle); }
            foreach (var f in fields) defs.Add(Row(f));
            rows.Set(defs);
        }

        bool pending;

        SettingDef Row(CamField f)
        {
            int i = (int)f;
            return new SettingDef
            {
                Label = CamOverrideModel.Labels[i],
                Value = () => Text(f),
                Change = d => Step(f, d),
                Reset = () => ResetField(f),
                IsOverridden = () => thisVehicle && Over() != null && Over().Has(f),
            };
        }

        CamOverride Over() => CameraOverrides.For(veh);

        string Fmt(CamField f, float v) => ModSettings.FormatFloat(CamOverrideModel.FormatKeys[(int)f], v);

        string Text(CamField f)
        {
            var typeVal = CamOverrideModel.Value(CameraSettings.Of(Type), f);
            if (!thisVehicle) return Fmt(f, typeVal);
            var o = Over();
            if (o != null && o.Has(f)) return Fmt(f, o.Get(f));
            return f == CamField.Side ? Fmt(f, 0f) : "Type (" + Fmt(f, typeVal) + ")";
        }

        float GameHFov()
        {
            var ctrl = LocalPlayer.controller;
            var c = ctrl != null ? ctrl.GetActiveCamera() : null;
            return c != null ? CameraModel.HFromV(c.fieldOfView, c.aspect) : 90f;
        }

        void Step(CamField f, int dir)
        {
            float cur = CamOverrideModel.Value(CameraSettings.Of(veh), f);
            float next = CamOverrideModel.Stepped(f, cur, dir, GameHFov());
            if (thisVehicle)
            {
                CameraOverrides.Edit(veh).Set(f, next);
            }
            else
            {
                CameraSettings.SetType(Type, f, next);
            }
        }

        void ResetField(CamField f)
        {
            if (thisVehicle)
            {
                var o = Over();
                if (o != null && o.Has(f)) { o.Clear(f); CameraOverrides.Touch(); }
            }
            else
            {
                CameraSettings.ResetType(Type, f);
            }
        }

        public override bool OnInput(Gamepad pad, GameObject focus)
        {
            if (pad.Pressed(Btn.Y)) { ToggleView(); return true; }
            if (pad.Pressed(Btn.X)) { rows.Reset(focus); return true; }
            return false;
        }

        // Y / V: the seat's first / third-person view, as the game's own toggle does it.
        static readonly System.Reflection.FieldInfo tpField = HarmonyLib.AccessTools.Field(typeof(FpsActorController), "vehicleThirdPersonCamera");
        void ToggleView()
        {
            var a = LocalPlayer.actor; var ctrl = LocalPlayer.controller;
            if (a == null || !a.IsSeated() || a.seat == null || ctrl == null || a.seat.thirdPersonCamera == null || tpField == null) return;
            bool tp = !(bool)tpField.GetValue(ctrl);
            tpField.SetValue(ctrl, tp);
            if (tp) a.seat.SwitchToThirdPersonCamera(); else a.seat.SwitchToDefaultCamera();
        }

        public override void Tick()
        {
            if (Seated() != veh) { Close(); return; }   // got out or died
            if (Input.GetKeyDown(KeyCode.V)) ToggleView();
            if (Input.GetKeyDown(KeyCode.R)) rows.Reset(MenuNav.CurrentFocus);
            bool aim = (Plugin.Pad != null && Plugin.Pad.LeftTrigger > 0.5f) || Input.GetMouseButton(1);
            CamAim.Preview = aim;
            if (aim != aimRows) { aimRows = aim; pending = true; }
            if (pending) { pending = false; Rebuild(); }
            rows.Refresh();
        }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus) { }
    }
}
