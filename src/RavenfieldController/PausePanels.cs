// Beside the pause menu (Nick 27 Dec 2026): the mission's objectives, the squad and this match's numbers, in the HUD's own
// housings and cells. Read only: OBJECTIVES in the menu changes what is tracked. Panels with nothing to say stay away.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static partial class Hud
    {
        internal static class PausePanels
        {
            const float W = 560f, StatH = 72f, Gap = Tokens.Space.M;   // approved picture: one column right of the menu
            static GameObject root;
            static HudHousing mission, squad, match;
            static readonly HudCell[] objectives = new HudCell[6];
            static readonly SquadCell[] members = new SquadCell[HudModel.MaxSquadShown];
            static readonly GameObject[] lines = new GameObject[squadLines.Length];
            static readonly Text[] stats = new Text[3];
            static Text done, more, extra;
            static int shown = -1;
            static float readAt;

            // left = the column's outer left edge, top = its outer upper edge (canvas units, from the upper left corner).
            public static GameObject Build(Transform parent, float leftEdge, float top)
            {
                root = Kit.Child("RF Pause Panels", parent);
                Kit.Fill(root, Vector2.zero, Vector2.one, new Vector2(leftEdge, 0), new Vector2(0, -top));
                Color glass = Theme.Alpha(Theme.Background, Tokens.Opacity.MenuGlass);
                mission = HudHousing.Make("Mission", root.transform, HousingKind.Housing, new Vector2(0, 1), Vector2.zero, glass, "MISSION");
                done = Kit.Txt(Kit.Child("Done", mission.Band), "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);
                for (int i = 0; i < objectives.Length; i++)
                {
                    var c = objectives[i] = HudCell.Make("Objective " + (i + 1), mission.Face, 24f, true);
                    HudCell.At(c.Go, 0f, i * HudCell.H, W, HudCell.H);
                    if (i > 0) HudCell.Line1(c.Go.transform, 6f, 0f, W - 12f, 1f);
                }
                more = Kit.Label(mission.Face, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(1, 0), new Vector2(HudCell.TextX, 2f), new Vector2(-HudCell.Right, 24f));

                squad = HudHousing.Make("Squad", root.transform, HousingKind.Housing, new Vector2(0, 1), Vector2.zero, glass, "SQUAD");
                extra = Kit.Txt(Kit.Child("More", squad.Band), "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight);
                squad.AddLamp(Theme.Warning);
                float cw = W / HudModel.SquadPerRow;
                for (int i = 0; i < members.Length; i++)
                {
                    var c = members[i] = new SquadCell { C = HudCell.Make("Member " + (i + 1), squad.Face, 22f, false) };
                    HudCell.At(c.C.Go, i % HudModel.SquadPerRow * cw, i / HudModel.SquadPerRow * HudCell.H, cw, HudCell.H);
                }
                for (int i = 0; i < lines.Length; i++) lines[i] = HudCell.Line1(squad.Face, 0f, 0f, 1f, 1f);

                match = HudHousing.Make("Match", root.transform, HousingKind.Housing, new Vector2(0, 1), Vector2.zero, glass, "");
                string[] names = { "Time", "Your kills", "Your deaths" };
                for (int i = 0; i < stats.Length; i++)
                {
                    var cell = Kit.Child(names[i], match.Face);
                    HudCell.At(cell, i * cw, 0f, cw, StatH);
                    if (i > 0) HudCell.Line1(match.Face, i * cw, 10f, 1f, StatH - 20f);
                    Kit.Label(cell.transform, names[i], TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), Vector2.one, new Vector2(Tokens.Space.L, 2f), Vector2.zero);
                    stats[i] = Kit.Label(cell.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, Vector2.zero, new Vector2(1, 0.5f), new Vector2(Tokens.Space.L, 0f), new Vector2(0, 2f));
                }
                match.Size(W, StatH);
                shown = -1; readAt = 0f;
                return root;
            }

            // While the pause menu is up. on = nothing of ours is open beside it (CONTROLS and CAMERA take this space).
            public static void Tick(bool on)
            {
                if (root == null) return;
                if (root.activeSelf != on) { root.SetActive(on); readAt = 0f; }
                if (!on || Time.unscaledTime < readAt) return;
                readAt = Time.unscaledTime + 0.5f;   // the game stands still; co-op does not
                try { Refresh(); } catch (Exception e) { readAt = float.MaxValue; root.SetActive(false); Plugin.Log.LogWarning("Pause panels: " + e); }
            }

            static void Refresh()
            {
                float y = 0f;
                var tr = Objectives.Tracker;
                bool spec = GameModeBase.activeGameMode is SpecOpsMode;
                var pick = spec ? ObjectiveModel.Fit(tr.Items, objectives.Length, tr.TrackedKey) : null;
                int n = pick != null ? pick.Count : 0;
                Active(mission.Go, n > 0);
                if (n > 0)
                {
                    done.text = ObjectiveModel.DoneText(tr.Done, tr.Items.Count);
                    for (int i = 0; i < objectives.Length; i++)
                    {
                        Active(objectives[i].Go, i < n);
                        if (i >= n) continue;
                        var o = tr.Items[pick[i]];
                        objectives[i].Back.color = Objectives.Bind(objectives[i], o, o.Text) == ObjState.Tracked ? Theme.InteractiveSelected : Theme.Clear;
                    }
                    int rest = tr.Items.Count - n;
                    more.text = rest > 0 ? "+" + rest + " more" : "";
                    mission.Size(W, n * HudCell.H + (rest > 0 ? 26f : 0f));
                    y -= mission.OuterHeight + Gap;
                }

                ReadSquad(facts);
                int m = HudModel.SquadShown(facts);
                Active(squad.Go, m > 0);
                if (m > 0)
                {
                    if (m != shown)
                    {
                        shown = m;
                        for (int i = 0; i < members.Length; i++) Active(members[i].C.Go, i < m);
                        SquadHairlines(lines, m, W);
                    }
                    bool hurt = false;
                    for (int i = 0; i < m; i++) hurt |= BindMember(members[i], facts, i, squadActors[i]);
                    Active(squad.Lamp.gameObject, hurt);
                    extra.text = HudModel.SquadExtra(facts) ?? "";
                    squad.Size(W, HudModel.SquadRows(facts) * HudCell.H);
                    squad.Rt.anchoredPosition = new Vector2(0, y);
                    y -= squad.OuterHeight + Gap;
                }

                var mode = GameModeBase.activeGameMode; var res = GameManager.gameResultsTracker;
                match.Title.text = spec ? "THIS MISSION" : "THIS MATCH";
                stats[0].text = PauseModel.Time(mode != null ? mode.ElapsedTime() : -1f) ?? "-";
                stats[1].text = res != null ? res.playerKills.ToString() : "-";
                stats[2].text = res != null ? res.playerDeaths.ToString() : "-";
                match.Rt.anchoredPosition = new Vector2(0, y);
            }
        }
    }
}
