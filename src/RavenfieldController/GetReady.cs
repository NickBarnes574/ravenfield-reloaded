// GET READY (menu rebuild step 3, Nick 2 Jan 2027, picture docs/ux/menus-2027/3-prep.jpg): before a mission starts, the squad
// (SquadScreen) and the map (Deploy.cs) are two tabs of one page with the same header. LB/RB (Tab) changes the tab, Menu (Enter)
// deploys from either, B is the pause menu on both. Only while you can still choose the squad; after that the map is the deploy
// screen it was. This part draws the header on the game's canvas and carries out what the squad tab asks for once it has closed.
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        enum ReadyStep { None, Deploy, Pause, Paused }
        static ReadyStep readyStep; static float readyAt, readySwitched;
        static GameObject readyTabs; static CanvasGroup readyPill;
        static bool readyShown, readyButton;
        const float ReadyBottom = 132f, ReadyButtonW = 244f;     // the footer and the button of the squad tab (Kit.Create, SquadScreen)
        const float ReadyWait = 1.5f;                            // seconds: a step that can't be done by then is dropped, the map stays

        // Squad and map are one page now.
        internal static bool Ready { get { return deployBuilt && SquadPlan.Can; } }
        // Both tabs say the same under the title.
        internal static string ReadyLine() { return SpawnModel.ReadyLine(ReadFacts(), SquadStealth.Brief(SquadStore.Now.Count), DroneJammers.Brief); }

        // One press of Tab reaches both the page that closes and the one that opens: only the first counts.
        static bool ReadySwitch() { if (Time.unscaledTime - readySwitched < 0.2f) return false; readySwitched = Time.unscaledTime; return true; }
        internal static void ReadyMap() { if (ReadySwitch()) { SquadStore.Remember(); SquadScreen.Instance.Close(); } }
        internal static bool ReadySquad()
        {
            if (!Ready || Kit.AnyOpen || DeployTour.Active) return false;
            if (ReadySwitch()) SquadScreen.Show(); return true;
        }

        // From the squad tab: it closes first, because the game's own deploy and pause only work on its screen.
        internal static void ReadyDeploy() { SquadStore.Remember(); ReadyDo(ReadyStep.Deploy); }
        internal static void ReadyPause() { ReadyDo(ReadyStep.Pause); }
        static void ReadyDo(ReadyStep s) { readyStep = s; readyAt = Time.unscaledTime; SquadScreen.Instance.Close(); }

        static void ReadyBuild(Canvas cv)
        {
            float edge = Kit.HeaderEdge;
            var strip = Make("RF Header Strip", cv.transform); header.Add(strip);
            Stretch((RectTransform)strip.transform, new Vector2(0, 1), Vector2.one, new Vector2(edge, -118), new Vector2(-edge, -24));
            KitHousing.Strip(strip); var back = cv.transform.Find("RF Deploy Backdrop"); strip.transform.SetSiblingIndex(back != null ? back.GetSiblingIndex() + 1 : 0);
            readyTabs = Make("RF Ready Tabs", cv.transform);
            Stretch((RectTransform)readyTabs.transform, Vector2.one, Vector2.one, new Vector2(-edge - Tokens.Space.L - 700f, -100), new Vector2(-edge - Tokens.Space.L, -42));
            var hl = readyTabs.AddComponent<HorizontalLayoutGroup>(); hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = 6; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            ReadyTabs((RectTransform)readyTabs.transform, false);
            readyTabs.SetActive(false);
            if (pill != null) { readyPill = pill.GetComponent<CanvasGroup>() ?? pill.AddComponent<CanvasGroup>(); readyPill.blocksRaycasts = false; }
        }

        // The tab row of both pages.
        internal static void ReadyTabs(RectTransform row, bool squad)
        {
            Kit.Glyph(row, "LB"); Kit.Tab(row, "SQUAD", squad, squad ? (System.Action)null : () => ReadySquad()); Kit.Tab(row, "MAP", !squad, squad ? ReadyMap : (System.Action)null); Kit.Glyph(row, "RB");
            foreach (var b in row.GetComponentsInChildren<Button>()) b.gameObject.AddComponent<NoNavStop>();
        }

        static void ReadyTick(bool open)
        {
            bool on = Ready; if (readyTabs != null && readyTabs.activeSelf != (on && !pickerOpen)) readyTabs.SetActive(on && !pickerOpen);
            if (loadoutTitle != null) { string t = on ? "GET READY" : "DEPLOYMENT"; if (loadoutTitle.text != t) loadoutTitle.text = t; }
            if (teamLbl != null && teamLbl.enabled == on) teamLbl.enabled = !on;
            if (readyPill != null) readyPill.alpha = on ? 0f : 1f;       // nothing has happened yet: no time, no progress
            if (readyStep == ReadyStep.None) return;
            bool paused = IngameMenuUi.instance != null && IngameMenuUi.IsOpen();
            // Not in the frame of the Escape that closed the pause menu: the squad tab would read it too and open the menu again.
            if (readyStep == ReadyStep.Paused) { if (!paused && !Kit.AnyOpen && !Input.GetKeyDown(KeyCode.Escape)) { readyStep = ReadyStep.None; if (open && on) SquadScreen.Show(); } return; }
            if (!open || !on || Time.unscaledTime - readyAt > ReadyWait) { readyStep = ReadyStep.None; return; }
            if (Kit.AnyOpen || Kit.JustClosed) return;
            if (readyStep == ReadyStep.Pause) { IngameMenuUi.Show(); readyStep = ReadyStep.Paused; return; }
            if (DeployStart(false)) readyStep = ReadyStep.None;
        }

        static void ReadyReset() { readyTabs = null; readyPill = null; readyStep = ReadyStep.None; }
    }
}
