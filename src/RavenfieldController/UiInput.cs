// Shared input plumbing for menus (docs/CONTROLLER_UX_SPEC.md):
// - which device the player is using right now (prompts show pad glyphs or keyboard keys to match);
// - keyboard keys that stand in for controller buttons on Reloaded screens (Del = X, F = Y, M = View,
//   arrows = D-pad), so every screen gets keyboard support from its controller handling;
// - the game menus underneath a Reloaded screen don't react to input meant for it (Esc in the main menu,
//   closing the pause menu while Settings is open over it).
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class UiInput
    {
        // True when the controller was used last; false after mouse or keyboard input.
        public static bool UsingPad { get; private set; }
        static Vector3 lastMouse;
        static bool started, hadPad, keysUsed;
        static CursorLockMode lastLock; static float still;      // the game itself moves the pointer when it locks or frees it, and after a load

        // True while a text box has the keyboard.
        public static bool Typing
        {
            get
            {
                var es = EventSystem.current;
                var go = es != null ? es.currentSelectedGameObject : null;
                if (go == null) return false;
                var f = go.GetComponent<InputField>();
                if (f != null) return f.isFocused;
                var t = go.GetComponent<TMPro.TMP_InputField>();
                return t != null && t.isFocused;
            }
        }

        // Game menus under a Reloaded screen ignore their own keys (Esc) while it's open.
        public static bool BlocksGameMenus => Kit.AnyOpen;

        // Called every frame right after the pad is polled, before any menu reads it.
        public static void Tick(Gamepad pad)
        {
            bool connected = pad != null && pad.Connected;
            Vector3 m = Input.mousePosition;
            if (!started) { started = true; lastMouse = m; UsingPad = connected; }

            if (Cursor.lockState != lastLock || Time.unscaledDeltaTime > 0.25f) { lastLock = Cursor.lockState; still = Time.unscaledTime + 0.5f; }
            if (Time.unscaledTime < still) lastMouse = m;

            if (connected && !hadPad && !keysUsed) UsingPad = true;      // the controller answers a moment after the game has started
            hadPad |= connected; keysUsed |= KeyboardUsed() || Input.GetMouseButtonDown(0);

            if (!connected) UsingPad = false;
            else if (pad.AnyInput) UsingPad = true;
            else if ((m - lastMouse).sqrMagnitude > 16f || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)
                     || Input.mouseScrollDelta.y != 0f || KeyboardUsed()) UsingPad = false;
            lastMouse = m;

            if (pad != null && Kit.AnyOpen && MenuNav.MenuMode && !Typing && !KeyCapture.Active) InjectKeys(pad);
            // Deploy screen: M = View (loadout presets), like on Kit screens.
            // 0.82.3/0.82.5: F = Y (loadout), Tab = X (cycle spawn), Z / C = LB / RB (presets), as the deploy footer shows them.
            else if (pad != null && !Kit.AnyOpen && Screens.DeployActive && MenuNav.MenuMode && !Typing)
            {
                if (Input.GetKey(KeyCode.M)) pad.Inject(Btn.Back);
                if (Input.GetKey(KeyCode.F)) pad.Inject(Btn.Y);
                if (Input.GetKey(KeyCode.Tab)) pad.Inject(Screens.Ready ? Btn.RB : Btn.X);   // squad and map tabs before a mission; else 0.82.5: cycle spawn
                if (Input.GetKey(KeyCode.Z)) pad.Inject(Btn.LB);    // previous preset
                if (Input.GetKey(KeyCode.C)) pad.Inject(Btn.RB);    // next preset
            }
            // Startup screen (v0.62.1): M = View (loading details).
            else if (pad != null && !Kit.AnyOpen && Startup.Showing && Input.GetKey(KeyCode.M)) pad.Inject(Btn.Back);
        }

        // UX-01 region switching: LT / RT on the pad, Q / E on the keyboard (the keys spec section 1 gives LT/RT).
        // -1, +1 or 0. Screens call this themselves (Q/E are not injected, so nothing acts twice).
        public static int RegionStep(Gamepad pad)
        {
            if (pad != null && pad.LTPressed) return -1;
            if (pad != null && pad.RTPressed) return 1;
            if (Typing || RenameBox.IsTyping || KeyCapture.Active) return 0;
            if (Input.GetKeyDown(KeyCode.Q)) return -1;
            if (Input.GetKeyDown(KeyCode.E)) return 1;
            return 0;
        }

        static bool KeyboardUsed()
        {
            if (!Input.anyKeyDown) return false;
            for (int i = 0; i < 20; i++) if (Input.GetKeyDown(KeyCode.JoystickButton0 + i)) return false;   // the pad, seen by Unity
            return !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2);
        }

        // Held keys count as held buttons, so hold-to-repeat and hold actions (hold X) work the same.
        static void InjectKeys(Gamepad pad)
        {
            if (Input.GetKey(KeyCode.Delete)) pad.Inject(Btn.X);
            if (!RenameBox.IsTyping)   // letters type in the on-screen keyboard
            {
                if (Input.GetKey(KeyCode.F)) pad.Inject(Btn.Y);
                if (Input.GetKey(KeyCode.M)) pad.Inject(Btn.Back);
            }
            // Ctrl+arrows are screen shortcuts (reorder in map lists), not navigation.
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return;
            if (Input.GetKey(KeyCode.UpArrow)) pad.Inject(Btn.DUp);
            else if (Input.GetKey(KeyCode.DownArrow)) pad.Inject(Btn.DDown);
            else if (Input.GetKey(KeyCode.LeftArrow)) pad.Inject(Btn.DLeft);
            else if (Input.GetKey(KeyCode.RightArrow)) pad.Inject(Btn.DRight);
        }
    }

    [HarmonyPatch]
    internal static class UiInputPatches
    {
        // Esc belongs to the Reloaded screen on top, not to the main menu under it.
        [HarmonyPatch(typeof(MainMenu), "Update")]
        [HarmonyPrefix]
        static bool MainMenuUpdate() => !UiInput.BlocksGameMenus;

        // A Reloaded screen over the pause menu (Settings, a confirmation): Esc / Start close that screen,
        // not the pause menu under it.
        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Hide))]
        [HarmonyPrefix]
        static bool KeepPauseUnderScreens() => PauseConfirmPatches.Running || !(Kit.AnyOpen || Kit.JustClosed || SettingsTab.BlocksPauseClose);

        // A Reloaded screen in a match without the pause menu (the equipment browser, the respawn confirm):
        // Esc closes that screen; the game must not open the pause menu with the same key press.
        [HarmonyPatch(typeof(IngameMenuUi), nameof(IngameMenuUi.Show))]
        [HarmonyPrefix]
        static bool NoPauseOverScreens() => !(Kit.AnyOpen || Kit.JustClosed);
    }
}
