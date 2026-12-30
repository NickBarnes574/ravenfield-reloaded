// The deploy menu's infil choice in Spec Ops: on foot, vehicle, helicopter or parachute, over the objectives in the right panel
// (Nick, 29 Dec 2026). Shown while you can still choose (ImInsertion.Choosable); after that the panel is the briefing alone.
// A way in that this map or the enemy closes stays in the list, dimmed, with the reason.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using M = RavenfieldController.ImInsertionModel;
using Tac = RavenfieldController.Theme.Tactical;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        class InfilRow { public int Method; public GameObject Go; public Image Icon; public Text Name, Line; }
        static readonly List<InfilRow> infilRows = new List<InfilRow>();
        static GameObject infilRoot, infilGoals; static bool infilShown; static float infilAt;
        const float InfilIconW = 30f, InfilTextX = 62f, HeliExtra = 12f;      // the icon's column, one step wider than the objectives' small state marks; the helicopter is a wide, thin drawing and needs more

        static string InfilIcon(int m) { return m == M.Vehicle ? "car" : m == M.Helicopter ? "tactical.vehicle-transport-helicopter-large" : m == M.Parachute ? "plane" : "user"; }

        static void BuildInfil(Font font)
        {
            infilRows.Clear(); infilShown = false; infilAt = 0f;
            infilRoot = Make("Infil", briefRoot.transform, false);
            var v = infilRoot.AddComponent<VerticalLayoutGroup>(); v.spacing = SpawnRowGap; v.padding = new RectOffset(4, 4, 4, 4);      // room for the focus ring, as in the objectives
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            infilRoot.AddComponent<LayoutElement>().flexibleHeight = 0f;
            foreach (int m in M.Offered)
            {
                int way = m; var r = new InfilRow { Method = m, Go = Make("Infil " + M.Methods[m], infilRoot.transform, false) }; FixedHeight(r.Go, BriefRowH);
                Kit.MakeCard(r.Go, Tac.Card).onClick.AddListener(() => { if (ImInsertion.Choose(way)) infilAt = briefReadAt = 0f; });
                r.Icon = Icons.Place(r.Go.transform, InfilIcon(m), new Vector2(0, 0.5f), new Vector2(Tokens.Space.L - (m == M.Helicopter ? HeliExtra / 2 : 0f), 0), InfilIconW + (m == M.Helicopter ? HeliExtra : 0f), Tac.TextSecondary);
                r.Name = InfilText(r.Go, font, "Name", TS.Secondary, FontStyle.Bold, Tac.Text, new Vector2(0, 1), new Vector2(1, 1), new Vector2(InfilTextX, -32), new Vector2(-48, -6)); r.Name.text = M.Methods[m];
                r.Line = InfilText(r.Go, font, "Line", TS.SmallStatus, FontStyle.Normal, Tac.TextSecondary, new Vector2(0, 0), new Vector2(1, 0), new Vector2(InfilTextX, 5), new Vector2(-48, 29)); KitFitLabel.Attach(r.Line);
                infilRows.Add(r);
            }
            infilRoot.SetActive(false);
            infilGoals = Make("Objectives Caption", briefRoot.transform, false); FixedHeight(infilGoals, CapRowH - 8);
            InfilText(infilGoals, font, "Text", TS.SectionLabel, FontStyle.Bold, Tac.TextSecondary, Vector2.zero, Vector2.one, new Vector2(4, 0), Vector2.zero).text = "OBJECTIVES";
            infilGoals.SetActive(false);
        }

        static Text InfilText(GameObject on, Font font, string name, int size, FontStyle style, Color c, Vector2 a, Vector2 b, Vector2 min, Vector2 max)
        {
            var g = Make(name, on.transform, false); Stretch((RectTransform)g.transform, a, b, min, max); return AddText(g, font, "", size, style, c, TextAnchor.MiddleLeft);
        }

        static void InfilTick()
        {
            if (infilRoot == null || Time.unscaledTime < infilAt) return; infilAt = Time.unscaledTime + 0.2f;
            bool on = ImInsertion.Choosable;
            if (on != infilShown) { infilShown = on; infilRoot.SetActive(on); infilGoals.SetActive(on); if (briefIns != null) briefIns.SetActive(!on); focusOnOpen = true; }
            SetText(spawnCap, on ? "HOW YOU GO IN" : "MISSION OBJECTIVES");
            if (!on) return;
            string closed = ImInsertion.Problem(ImInsertion.Method); if (closed != null && ImInsertion.Choose(M.OnFoot, false)) { Toast.Show(closed + ". You start on foot"); briefReadAt = 0f; }
            foreach (var r in infilRows)
            {
                string why = ImInsertion.Problem(r.Method); bool ok = why == null; var c = ok ? Tac.Text : Tac.TextSecondary;
                KitFitLabel.SetText(r.Line, why ?? M.Short[r.Method]); if (r.Name.color != c) r.Name.color = c; r.Line.color = ok ? Tac.TextSecondary : Tac.Warning; if (r.Icon != null) r.Icon.color = c;
                Selection.Mark(r.Go, r.Method == ImInsertion.Method, Tac.Card, new Vector2(1f, 0.5f), new Vector2(-Tokens.Space.M, 0f));
            }
        }

        internal static bool InfilFocused { get { if (infilShown) foreach (var r in infilRows) if (r.Go != null && MenuNav.CurrentFocus == r.Go) return true; return false; } }
        static GameObject InfilFocus() { if (infilShown) foreach (var r in infilRows) if (r.Method == ImInsertion.Method && r.Go != null && r.Go.activeInHierarchy) return r.Go; return null; }
    }
}
