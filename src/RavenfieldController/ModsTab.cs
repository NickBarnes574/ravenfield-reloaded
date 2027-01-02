// MODS (v0.68.0, mock 09): the installed-mod manager, Workshop and Map Editor. Opened from Settings > Support
// (menu rebuild step 2); it was a tab of the main menu before.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal class ModsTab : KitScreen
    {
        public static readonly ModsTab Instance = new ModsTab();
        ModsView modsView;
        internal void ReviewLongestName() { if (modsView != null) modsView.FocusLongestName(); }
        bool ltWas, rtWas;
        const float DetailsW = 440f, ToolH = 48f;   // ModsView's details width and toolbar height

        protected override void Build()
        {
            TitleText.text = "MODS";
            SubText.text = "Workshop content, and the map editor";
            modsView = new ModsView(this, Body, 0f, DetailsW, Tokens.Metrics.ColumnGap);
            // Workshop and Map Editor sit above the details pane, level with the search / filter toolbar (mock 09).
            ((RectTransform)modsView.Details.transform).offsetMax = new Vector2(0, -(ToolH + Tokens.Metrics.CardGap + HudFrameModel.Top(HousingKind.Frame)));
            var acts = Kit.Child("Mod Actions", Body);
            Kit.Fill(acts, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-DetailsW, -ToolH), Vector2.zero);
            var hl = acts.AddComponent<HorizontalLayoutGroup>(); hl.spacing = Tokens.Space.S; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            // UX-03d: Lucide icons on centered icon buttons instead of a text arrow (secondary routes, visual 13).
            Kit.Button(acts.transform, "WORKSHOP", Kit.Style.Secondary, Frontend.Workshop, 200, IconId.ExternalLink, true).gameObject.name = "RF Workshop";
            Kit.Button(acts.transform, "MAP EDITOR", Kit.Style.Secondary, Frontend.MapEditor, 200, IconId.Map, true).gameObject.name = "RF Map Editor";
        }

        public override void OnShown() { modsView.SetActive(true); modsView.Load(true); }

        // v0.65.3: Menu reloads content while changes wait (board Mods 2); else nothing.
        public override bool OnPrimary()
        {
            if (ModsView.Changes.Count > 0) { ModsView.ReloadContent(); return true; }
            return false;
        }

        public override void OnHidden() { ModsView.AskAfterLeave(); }
        public override bool OnInput(Gamepad pad, GameObject focus) => modsView.OnInput(pad, focus, ref ltWas, ref rtWas);
        public override void Tick() => modsView.Tick();

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            if (modsView == null) return;
            modsView.Prompts(p, focus);
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }
}
