// UX-05a audit tooling (0.84.1.1, developer-only; Nick 13 Dec: automate capture runs, never click through by hand).
// Nothing here changes gameplay, bindings or saved files. Three parts:
//
// 1. GameplayTour: Shift + review key (Shift+F6) in a match while you are alive and the deploy screen is closed walks
//    the in-game interaction surfaces at each Debug.ReviewResolutions size and saves one review shot per state: live
//    HUD, weapon wheel (plain + highlighted), squad wheel, seat wheels (the real one when seated, plus labelled
//    2 / 4 / 7 seat fixtures), the game's full map, the tactical map (list, map cursor, order wheel, objectives tab in
//    Spec Ops), the Spec Ops objectives panel (hold View), the death card (fixture facts, shown over the live game),
//    the pause menu and every CONTROLS reference tab, then one glyph pass (Xbox / PlayStation / keyboard) over the
//    wheel, tactical map, death card and controls reference. Wheels opened by the tour never run an action: they are
//    closed with Close(), never Confirm(), and the live stick is ignored while the tour holds them. The pause menu is
//    opened and closed with the game's own Show / Hide. The original resolution, glyph family and screens come back.
// 2. Bindings dump: the tour first writes BepInEx/ux05a/bindings-<version>.txt (every game key bind with the player's
//    keyboard key, the Reloaded pad layout per context, and the Controls / Sticks settings).
// 3. Input trace (Debug.InputTrace): pad button and trigger edges with held time and context, plus wheel, tactical map,
//    loadout and seat events, appended to BepInEx/ux05a/input-trace.txt. Used to measure tap / hold timing and find
//    input leaks (a release acting on a screen the press didn't start on).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenfieldController
{
    internal static class GameplayTour
    {
        static int startW, startH;
        static FullScreenMode startMode;
        static bool running;
        public static bool Active => running;
        // A wheel the tour opened: the live stick and the hold-button logic leave it alone.
        public static bool HoldsWheel;

        static void Step(List<KeyValuePair<string, Action>> p, string name, Action a) { p.Add(new KeyValuePair<string, Action>(name, a)); }

        static Wheel W => Plugin.Instance != null ? Plugin.Instance.GameWheel : null;

        public static bool TryStart()
        {
            if (ReviewShots.Running) return true;
            var gm = GameManager.instance;
            var a = LocalPlayer.actor;
            if (gm == null || !gm.ingame || a == null || a.dead) { Toast.Show("Gameplay tour: be alive in a match"); return false; }
            if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) { Toast.Show("Gameplay tour: close the pause menu first"); return false; }
            if (Kit.AnyOpen) { Toast.Show("Gameplay tour: close the open screen first"); return false; }
            startW = Screen.width; startH = Screen.height; startMode = Screen.fullScreenMode;
            running = true;
            try { WriteBindings(); } catch (Exception e) { Plugin.Log.LogWarning("[GameplayTour] bindings dump: " + e.Message); }

            var mode = GameModeBase.activeGameMode;
            bool specOps = Objectives.Active;
            string tag = (specOps ? "specops" : mode != null ? mode.GetType().Name.Replace("Mode", "").ToLowerInvariant() : "match") + "-";
            bool seated = a.IsSeated() && a.seat != null && a.seat.vehicle != null;
            if (seated) tag += "seated-";
            GameplayTrace.Note("tour", "start " + tag + " seats " + (seated ? a.seat.vehicle.seats.Count.ToString() : "-"));

            var p = new List<KeyValuePair<string, Action>>();
            var sizes = CaptureTour.Sizes();
            for (int si = 0; si < sizes.Count; si++)
            {
                int w = sizes[si].Key, h = sizes[si].Value;
                Step(p, ReviewShots.NoShot + "resolution " + w + "x" + h, () => { Base(); Screen.SetResolution(w, h, startMode); ReviewShots.Hold(2.5f); });
                Step(p, tag + "hud-live", Base);
                // Lucide Tactical 2.0 (0.85.20.12): the overlay art card; seated, the live reticle zoomed (LT preview) and
                // with [Reticles] ThirdPersonUnzoomed off (tour override, the config is not touched).
                Step(p, tag + "tactical-art-card", () => { Base(); Reticles.TourCard = true; });
                if (seated)
                {
                    Step(p, tag + "reticle-zoomed", () => { Base(); CamAim.Preview = true; ReviewShots.Hold(1.0f); });
                    Step(p, tag + "reticle-unzoomed-off", () => { Base(); Reticles.TourHideUnzoomed = true; ReviewShots.Hold(1.0f); });
                }
                Step(p, tag + "wheel-weapons", () => { Base(); OpenWheel("weapons", -1); });
                Step(p, tag + "wheel-weapons-highlight", () => { if (W != null && W.IsOpen) W.Selected = W.FirstEnabledFrom(1); });
                Step(p, tag + "wheel-squad", () => { Base(); OpenWheel("squad", -1); });
                Step(p, tag + "wheel-squad-highlight", () => { if (W != null && W.IsOpen) W.Selected = W.FirstEnabledFrom(1); });
                if (seated) Step(p, tag + "wheel-seats-live", () => { Base(); OpenWheel("weapons", 0); });
                foreach (int n in new[] { 2, 4, 7 })
                {
                    int k = n;
                    Step(p, tag + "wheel-seats-fixture" + k, () => { Base(); Wheels.TourSeatFixture(W, k); if (W != null) { HoldsWheel = true; W.Selected = W.FirstEnabledFrom(k > 2 ? 2 : 1); } });
                }
                Step(p, tag + "fullmap", () => { Base(); if (Plugin.Instance != null && !Plugin.Instance.GameMapOpen) Plugin.Instance.ToggleGameMap(); ReviewShots.Hold(0.6f); });
                Step(p, tag + "tactical-list", () => { Base(); Tactical.Request(); ReviewShots.Hold(0.5f); });
                Step(p, tag + "tactical-cursor", () => TacticalScreen.Instance.TourState("map"));
                Step(p, tag + "tactical-orderwheel", () => TacticalScreen.Instance.TourState("wheel"));
                if (specOps)
                {
                    Step(p, tag + "tactical-objectives", () => TacticalScreen.Instance.TourState("objectives"));
                }
                Step(p, tag + "vehicles-window", () => { Base(); VehiclesScreen.Request(); ReviewShots.Hold(0.5f); });
                // UX-05b: the transient hold hint, frozen halfway (D6).
                Step(p, tag + "view-hold-hint", () => { Base(); Plugin.TourViewHold = 0.5f; });
                Step(p, tag + "deathcard-fixture", () => { Base(); Death.TourPreview(true); ReviewShots.Hold(0.4f); });
                Step(p, tag + "pause", () => { Base(); IngameMenuUi.Show(); ReviewShots.Hold(0.6f); });
                foreach (RefTab t in Enum.GetValues(typeof(RefTab)))
                {
                    RefTab tt = t;
                    Step(p, tag + "pause-controls-" + tt.ToString().ToLowerInvariant(), () => { if (!PauseOpen()) IngameMenuUi.Show(); ControlsScreen.Show(); ControlsScreen.Instance.TourTab(tt); ReviewShots.Hold(0.3f); });
                }
                // Glyph pass at the first resolution only (Nick 13 Dec: one pass on key screens is enough).
                if (si == 0)
                    foreach (var dev in new[] { PromptDevice.Xbox, PromptDevice.PlayStation, PromptDevice.Keyboard })
                    {
                        var d = dev;
                        string g = d == PromptDevice.Xbox ? "xbox" : d == PromptDevice.PlayStation ? "ps4" : "pc";
                        Step(p, tag + "glyphs-" + g + "-hud", () => { Base(); Glyphs.ForceDevice = d; });
                        Step(p, tag + "glyphs-" + g + "-view-hold-hint", () => { Base(); Glyphs.ForceDevice = d; Plugin.TourViewHold = 0.5f; });
                        Step(p, tag + "glyphs-" + g + "-wheel-squad", () => { Base(); Glyphs.ForceDevice = d; OpenWheel("squad", 0); });
                        Step(p, tag + "glyphs-" + g + "-tactical", () => { Base(); Glyphs.ForceDevice = d; Tactical.Request(); ReviewShots.Hold(0.5f); });
                        Step(p, tag + "glyphs-" + g + "-deathcard", () => { Base(); Glyphs.ForceDevice = d; Death.TourPreview(true); ReviewShots.Hold(0.4f); });
                        Step(p, tag + "glyphs-" + g + "-controls", () => { Base(); Glyphs.ForceDevice = d; IngameMenuUi.Show(); ControlsScreen.Show(); ControlsScreen.Instance.TourTab(RefTab.Infantry); ReviewShots.Hold(0.6f); });
                    }
                Step(p, ReviewShots.NoShot + "close", () => { Base(); Glyphs.ForceDevice = null; });
            }
            Step(p, ReviewShots.NoShot + "restore", Restore);
            ReviewShots.Run(p, Restore);
            Plugin.Log.LogInfo("[GameplayTour] start: " + p.Count + " steps, " + tag);
            return true;
        }

        static bool PauseOpen() => IngameMenuUi.instance != null && IngameMenuUi.IsOpen();

        static void OpenWheel(string which, int selected)
        {
            var w = W;
            if (w == null) return;
            if (w.IsOpen) w.Close();
            HoldsWheel = true;
            if (which == "squad") Wheels.BuildSquadWheel(w, "LB");
            else Wheels.BuildWeaponWheel(w, LocalPlayer.actor != null && LocalPlayer.actor.IsSeated() ? "DUp" : "Y");
            if (w.IsOpen) w.Selected = w.FirstEnabledFrom(selected);
        }

        // Back to plain gameplay: tour wheels closed without running anything, maps and screens closed, fixtures off.
        static void Base()
        {
            var w = W;
            if (w != null && w.IsOpen) w.Close();
            HoldsWheel = false;
            Reticles.TourCard = false; Reticles.TourHideUnzoomed = false;
            if (CamAim.Preview) { CamAim.Preview = false; }
            if (Plugin.Instance != null && Plugin.Instance.GameMapOpen) Plugin.Instance.ToggleGameMap();
            Plugin.TourViewHold = 0f;
            Death.TourPreview(false);
            int guard = 0;
            while (Kit.AnyOpen && Kit.Top != null && guard++ < 10) Kit.Top.Close();
            if (PauseOpen()) IngameMenuUi.Hide();
            var a = LocalPlayer.actor;
            if (a == null || a.dead) { Plugin.Log.LogWarning("[GameplayTour] player not alive, stopping"); ReviewShots.Stop(); }
        }

        static void Restore()
        {
            if (!running) return;
            running = false;
            try
            {
                Base();
                Glyphs.ForceDevice = null;
                if (Screen.width != startW || Screen.height != startH || Screen.fullScreenMode != startMode) Screen.SetResolution(startW, startH, startMode);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[GameplayTour] restore: " + e.Message); }
            GameplayTrace.Note("tour", "end");
        }

        // ---------- bindings dump ----------
        static void WriteBindings()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Ravenfield: Reloaded " + Plugin.Version + " bindings dump, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Scene " + SceneManager.GetActiveScene().name + ", mode " + (GameModeBase.activeGameMode != null ? GameModeBase.activeGameMode.GetType().Name : "?") + ", pad " + (Plugin.Pad != null && Plugin.Pad.Connected ? Plugin.Pad.Name : "none") + ", glyphs " + Glyphs.Device);
            sb.AppendLine();
            sb.AppendLine("== Game key binds (SteelInput.KeyBinds -> the player's keyboard/mouse binding) ==");
            foreach (SteelInput.KeyBinds b in Enum.GetValues(typeof(SteelInput.KeyBinds)))
            {
                string k1 = Hud.KeyFor(b), k2 = null;
                try { var g = SteelInput.GetBindingGlyph(b, true); k2 = g.isKeyCode ? g.keyCode.ToString() : g.label; } catch { }
                sb.AppendLine("  " + b + " = " + (k1 ?? "-") + (string.IsNullOrEmpty(k2) || k2 == k1 || k2 == "None" ? "" : "  /  " + k2));
            }
            sb.AppendLine();
            sb.AppendLine("== Reloaded pad layout (Layouts.For) ==");
            foreach (Layouts.Ctx c in Enum.GetValues(typeof(Layouts.Ctx)))
            {
                sb.AppendLine("[" + c + "]");
                foreach (var kv in Layouts.For(c)) sb.AppendLine("  " + kv.Key + " = " + kv.Value);
            }
            sb.AppendLine();
            sb.AppendLine("== Settings (Controls, Sticks, Hud prompts) ==");
            var cfg = Plugin.Cfg;
            if (cfg != null)
                foreach (var d in cfg.Keys)
                    if (d.Section == "Controls" || d.Section == "Sticks")
                        sb.AppendLine("  " + d.Section + "." + d.Key + " = " + cfg[d].BoxedValue);
            string dir = Path.Combine(Paths.BepInExRootPath, "ux05a");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "bindings-" + Plugin.Version + ".txt");
            File.WriteAllText(path, sb.ToString());
            Plugin.Log.LogInfo("[GameplayTour] bindings -> " + path);
        }
    }

    // Input trace for the UX-05a audit (developer-only, Debug.InputTrace).
    internal static class GameplayTrace
    {
        static ConfigEntry<bool> on;
        static readonly float[] downAt = new float[(int)Btn.Count];
        static readonly bool[] consumedAtLast = new bool[(int)Btn.Count];
        static bool lt, rt;
        static float ltAt, rtAt;
        static readonly StringBuilder buf = new StringBuilder();
        static float flushAt;
        static string path;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Debug", "InputTrace", true, "Developer (UX-05a/b): log controller button and trigger presses with hold times and context, plus wheel, tactical map, loadout and seat events, to BepInEx/ux05a/input-trace.txt. Turn off after the audit.");
        }

        static bool On => on != null && on.Value;

        static string Ctx()
        {
            var a = LocalPlayer.actor;
            string s = a == null ? "noactor" : a.dead ? "dead" : a.IsSeated() ? "seated" : "foot";
            if (MenuNav.MenuMode) s += ",menu";
            if (LoadoutUi.instance != null && LoadoutUi.IsOpen()) s += ",deploy";
            if (IngameMenuUi.instance != null && IngameMenuUi.IsOpen()) s += ",pause";
            if (TacticalScreen.Instance.IsOpen) s += ",tactical";
            else if (Kit.AnyOpen && Kit.Top != null) s += "," + Kit.Top.GetType().Name;
            if (Plugin.Instance != null && Plugin.Instance.GameWheel != null && Plugin.Instance.GameWheel.IsOpen) s += ",wheel";
            if (Death.Replacing) s += ",deathcard";
            return s;
        }

        // Every poll (Plugin.PollAndMap, once per frame).
        public static void Tick(Gamepad pad)
        {
            if (!On || pad == null || !pad.Connected) return;
            float t = Time.unscaledTime;
            for (int i = 0; i < (int)Btn.Count; i++)
            {
                var b = (Btn)i;
                // Physical edges (UX-05b): a consumed press still logs its release, marked "consumed" (no screen saw it).
                if (pad.RawPressed(b)) { downAt[i] = t; Line("down " + b + (pad.IsConsumed(b) ? " (consumed)" : "")); }
                else if (pad.RawReleased(b)) Line("up " + b + " held " + ((t - downAt[i]) * 1000f).ToString("0") + " ms" + (pad.IsConsumed(b) || consumedAtLast[i] ? " (consumed, swallowed)" : ""));
                consumedAtLast[i] = pad.IsConsumed(b);
            }
            if (pad.LTHeld != lt) { lt = pad.LTHeld; if (lt) { ltAt = t; Line("down LT"); } else Line("up LT held " + ((t - ltAt) * 1000f).ToString("0") + " ms"); }
            if (pad.RTHeld != rt) { rt = pad.RTHeld; if (rt) { rtAt = t; Line("down RT"); } else Line("up RT held " + ((t - rtAt) * 1000f).ToString("0") + " ms"); }
            if (t > flushAt) Flush();
        }

        public static void Note(string kind, string what)
        {
            if (!On) return;
            Line("[" + kind + "] " + what);
        }

        static void Line(string s)
        {
            string ctx;
            try { ctx = Ctx(); } catch { ctx = "?"; }
            buf.Append(Time.unscaledTime.ToString("0.000")).Append(" rt").Append(Time.realtimeSinceStartup.ToString("0.000")).Append(" dt").Append((Time.unscaledDeltaTime * 1000f).ToString("0")).Append(" f").Append(Time.frameCount).Append(' ').Append(s).Append("  {").Append(ctx).Append("}\n");
        }

        static void Flush()
        {
            flushAt = Time.unscaledTime + 1f;
            if (buf.Length == 0) return;
            try
            {
                if (path == null)
                {
                    string dir = Path.Combine(Paths.BepInExRootPath, "ux05a");
                    Directory.CreateDirectory(dir);
                    path = Path.Combine(dir, "input-trace.txt");
                    File.AppendAllText(path, "\n=== session " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " Reloaded " + Plugin.Version + " ===\n");
                }
                File.AppendAllText(path, buf.ToString());
            }
            catch (Exception e) { Plugin.Log.LogWarning("[InputTrace] " + e.Message); on.Value = false; }
            buf.Length = 0;
        }
    }
}
