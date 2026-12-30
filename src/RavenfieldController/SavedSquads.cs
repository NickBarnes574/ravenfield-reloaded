// The saved squads, behind Y on the squad screen (Nick, 30 Dec 2026, on the row of tabs that was there: "If it's presets, I'd rather do it
// differently"). Each says who comes along, with how many, and what it is for; the one you have now is marked. A takes it, X changes its
// name or deletes it, the last line saves the squad you have now. Files: SquadStore (SquadPlan.cs).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using M = RavenfieldController.SquadPlanModel;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class SavedSquads : KitScreen
    {
        public static readonly SavedSquads Instance = new SavedSquads(); protected override bool Modal => true;

        // A dialog of its own size, no token for it: room for a name, eight roles and the size in one line.
        const float PanelW = 1264f, PanelH = 700f, HeadH = 96f, RowH = 100f, IconsAt = 0.46f, SizeW = 150f;
        readonly Dictionary<GameObject, SquadSetup> rows = new Dictionary<GameObject, SquadSetup>(); RectTransform list; ScrollRect scroll; GameObject save;

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body); var rt = (RectTransform)p.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(PanelW, PanelH); KitHousing.Round(p); float x = Tokens.Space.XXL, m = Tokens.Space.L;
            var t = Kit.Label(p.transform, "SAVED SQUADS", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(x, -HeadH + Tokens.Space.M), new Vector2(0, -Tokens.Space.L)); TitleFont.Apply(t);
            Kit.Label(p.transform, "Who comes, what they carry, and your own weapons", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0.4f, 1), Vector2.one, new Vector2(0, -HeadH + Tokens.Space.M), new Vector2(-x, -Tokens.Space.L));
            list = Kit.VScroll(p.transform, "Squads", out scroll); Kit.Fill(scroll.gameObject, Vector2.zero, Vector2.one, new Vector2(m, m), new Vector2(-m, -HeadH)); Kit.VLayout(list, Tokens.Metrics.CardGap, 4);
        }

        public override void OnShown() { Fill(null); }

        void Fill(SquadSetup to)
        {
            Kit.Clear(list); rows.Clear(); var now = SquadStore.Base; bool changed = SquadStore.Changed; GameObject at = null;
            foreach (var x in SquadStore.All)
            {
                var q = x; bool here = q == now; var go = Kit.Child("RF Saved " + q.Name, list); var le = go.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = RowH; Kit.MakeCard(go, Theme.Interactive).onClick.AddListener(() => Take(q)); go.AddComponent<KitRightClick>().action = () => More(q); rows[go] = q; float l = Tokens.Space.XL;
                KitFitLabel.Attach(Kit.Label(go.transform, q.Name, TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(IconsAt, 1), new Vector2(l, 0), Vector2.zero));
                KitFitLabel.Attach(Kit.Label(go.transform, here && changed ? "Your squad has changed since you saved it" : M.About(q), TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(IconsAt, 0.5f), new Vector2(l, 0), new Vector2(0, -2)));
                float w = Tokens.Metrics.IconSize, step = w + Tokens.Space.L; int n = 0;
                foreach (var s in q.Mates) if (s != null)
                {
                    var i = Kit.Place(Kit.Child("Role", go.transform), new Vector2(IconsAt, 0.5f), new Vector2(IconsAt, 0.5f), new Vector2(n * step, -w / 2), new Vector2(n * step + w, w / 2)).AddComponent<Image>(); i.sprite = Icons.Get("tactical." + M.Icon(s.Kind)); i.enabled = i.sprite != null; i.color = Theme.TextPrimary; i.preserveAspect = true; i.raycastTarget = false; n++;
                }
                Kit.Label(go.transform, M.Places(q.Count), TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(1, 0), Vector2.one, new Vector2(-SizeW - 56f, 0), new Vector2(-64f, 0));      // the check has the end of the line
                Selection.Mark(go, here && !changed, Theme.Interactive, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.L, 0f)); if (q == to || at == null || to == null && here) at = go;
            }
            var it = KitControls.ListItem(list, "Save the squad you have now", null, "plus"); it.Button.onClick.AddListener(() => SaveNew(null)); it.Title.fontStyle = FontStyle.Bold; it.Title.rectTransform.offsetMax = Vector2.zero; save = it.gameObject;
            Canvas.ForceUpdateCanvases(); MenuNav.RequestFocus(at); Kit.ScrollTo(scroll, (RectTransform)at.transform);
        }

        // ---------------------------------------------------------------- taking one
        void Take(SquadSetup q)
        {
            if (q == SquadStore.Base && !SquadStore.Changed) { Close(); return; }
            Action go = () => { int kept = SquadStore.Take(q); if (kept > 0) Toast.Show(kept == 1 ? "1 of your weapons isn't available here, you keep the one you have" : kept + " of your weapons aren't available here, you keep the ones you have"); Close(); };
            if (!SquadStore.Changed) { go(); return; } var old = SquadStore.Base; var l = new List<KeyValuePair<string, Action>>();
            if (old != null) l.Add(new KeyValuePair<string, Action>("Save \"" + old.Name + "\" first", () => { SquadStore.SaveOver(old); if (q == old) Fill(q); else go(); }));
            else l.Add(new KeyValuePair<string, Action>("Save it as a new squad first", () => SaveNew(go)));
            l.Add(new KeyValuePair<string, Action>(q == old ? "Undo my changes" : "Go on without saving", go)); l.Add(new KeyValuePair<string, Action>("Stay here", null)); ActionMenu.Show("Your squad has changed", l);
        }

        void SaveNew(Action then) { RenameBox.Show("Name this squad", M.UniqueName("My squad", SquadStore.All), n => { var s = SquadStore.SaveNew(n); if (s == null) return; Toast.Show("Saved as " + s.Name); if (then != null) then(); else Fill(s); }, M.MaxName); }

        void More(SquadSetup q)
        {
            var l = new List<KeyValuePair<string, Action>>();
            if (q == SquadStore.Base && SquadStore.Changed) l.Add(new KeyValuePair<string, Action>("Save your changes", () => { SquadStore.SaveOver(q); Toast.Show("Saved " + q.Name); Fill(SquadStore.Base); }));
            l.Add(new KeyValuePair<string, Action>("Rename", () => RenameBox.Show("Rename squad", q.Name, n => { SquadStore.Rename(q, n); Fill(q); }, M.MaxName)));
            if (SquadStore.All.Count > 1) l.Add(new KeyValuePair<string, Action>("Delete", () => ActionMenu.Show("Delete " + q.Name + "?", "The soldiers you have now stay until you take another squad.", new List<KeyValuePair<string, Action>> { new KeyValuePair<string, Action>("Keep it", null), new KeyValuePair<string, Action>("Delete it", () => { SquadStore.Delete(q); Fill(null); }) })));
            ActionMenu.Show(q.Name, l);
        }

        SquadSetup Here(GameObject focus) { SquadSetup q; return focus != null && rows.TryGetValue(focus, out q) ? q : null; }
        public override bool OnInput(Gamepad pad, GameObject focus) { if (pad.Pressed(Btn.X) || !UiInput.Typing && Input.GetKeyDown(KeyCode.X)) { var q = Here(focus); if (q != null) More(q); } return false; }
        public override void Tick() { if (IsOpen && !SquadScreen.Instance.IsOpen) Close(); }
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            Action<string, string> add = (k, v) => p.Add(new KeyValuePair<string, string>(k, v)); if (focus == save) add("A", "Save"); else { add("A", "Take this squad"); add("X|X", "Rename or delete"); } add("B", "Back");
        }
    }
}
