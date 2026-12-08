// Who owns UI input right now (v0.61.1, Nick 8 Dec: "only the topmost active interface owns UI input").
// One place that answers it, used by MenuNav (navigation, A/B, tabs) and by screens with their own shortcuts
// (deploy zoom, Enter to deploy, X / Y / View jumps). Layers, top first:
//   a modal Reloaded screen (confirmations, rename, pickers drawn as dialogs)  -> its own root
//   a full-screen Reloaded screen (Settings, weapon picker, presets)           -> no scope needed: its backdrop
//                                                                                  hides and blocks everything behind
//   the game's pause menu                                                      -> its button column only
//   the deploy screen / gameplay                                               -> everything
using UnityEngine;

namespace RavenfieldController
{
    internal static class InputScope
    {
        public static bool Paused => IngameMenuUi.instance != null && IngameMenuUi.IsOpen();

        // Navigation root for MenuNav, null = everything on screen.
        public static Transform Root()
        {
            var top = Kit.Top;
            if (top != null && top.IsOpen)
                return top.IsModalScreen && top.Root != null ? top.Root.transform : null;
            if (Paused)
            {
                var ui = IngameMenuUi.instance;
                if (ui.surrenderMenuContainer != null && ui.surrenderMenuContainer.activeInHierarchy) return ui.surrenderMenuContainer.transform;
                if (ui.pauseMenuContainer != null && ui.pauseMenuContainer.activeInHierarchy) return ui.pauseMenuContainer.transform;
            }
            return null;
        }

        // The deploy screen's own shortcuts (zoom, Enter, X / Y / View) only when nothing sits on top of it.
        public static bool DeployOwnsInput => !Kit.AnyOpen && !Paused && !(Options.instance != null && Options.IsOpen());
    }
}
