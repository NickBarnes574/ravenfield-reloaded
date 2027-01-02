// Reloaded frontend: replaces the game's main menu and PLAY page with one Home screen (HomeScreen.cs, menu rebuild
// step 2, Nick 2 Jan 2027; before that three tabs PLAY / MODS / SETTINGS). This file routes between the game's pages and ours.
// It opens whenever the game's menu sits on its MENU or PLAY page, and closes when a route leaves it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Frontend
    {
        static ConfigEntry<bool> enabled, animations;
        static ConfigEntry<int> menuScale;
        static readonly FieldInfo fPage = AccessTools.Field(typeof(MainMenu), "page");
        static Func<bool> pending; static float pendingAt;

        public static void Bind(ConfigFile c)
        {
            animations = c.Bind("Interface", "MenuAnimations", true, "Motion in the menus and on the HUD: sliding pages and highlight, fades between screens, draining health bar. Off shows every change at once.");
            enabled = c.Bind("Interface", "ReloadedFrontend", true, "Replace the game's main menu with the Reloaded Home screen.");
            menuScale = c.Bind("Interface", "MenuScale", 100, new ConfigDescription("Size of the Reloaded menus and Settings (bigger for a TV across the room).", new AcceptableValueRange<int>(85, 115)));
            menuScale.SettingChanged += (s, e) => Kit.SetMenuScale(menuScale.Value);
            Kit.SetMenuScale(menuScale.Value);
        }

        public static bool Enabled => enabled.Value && Skin.RebuiltScreens;

        static int Page(MainMenu m) { try { return (int)fPage.GetValue(m); } catch { return -1; } }

        static bool hadMenu;
        public static void Tick()
        {
            Kit.Animations = animations.Value;
            var menu = MainMenu.instance;
            // Leaving the menu for a level: close what the menu had open (Kit canvases survive the load).
            // Only on that change, so screens opened in a match (Settings from the pause menu) stay open.
            if (menu == null) { pending = null; CoopEntry.AfterHub = CoopEntry.Resume.None; if (hadMenu && Kit.AnyOpen) Kit.CloseAll(); hadMenu = false; return; }
            hadMenu = true;
            if (!Enabled || Reloaded.SplashShowing || Startup.HoldHome || !menu.isActiveAndEnabled) return;
            bool loaded = ModManager.instance != null && ModManager.instance.contentHasFinishedLoading;
            int page = Page(menu);

            if (pending != null)
            {
                var ia = InstantActionConfigMenu.instance;
                if (Time.unscaledTime > pendingAt + 10f) pending = null;
                else if (ia != null && ia.isActiveAndEnabled && Time.unscaledTime > pendingAt + 0.5f)
                {
                    var a = pending; pending = null;
                    bool started = false;
                    try { started = a(); } catch (Exception e) { Plugin.Log.LogWarning("Frontend: " + e); }
                    // Nothing started (e.g. the map is gone): show the hub rather than the game's form.
                    // (When something did start, the level is loading: opening a screen now would sit on top of it.)
                    if (!started && !Kit.AnyOpen) MatchScreen.Setup.Open();
                }
                return;
            }

            // "Press any key" is skipped: the frontend is the first thing after the splash.
            if (page == 0 && loaded) { menu.OpenPageIndex(1); return; }
            // Options closed (B saves and hides it but leaves the menu on its empty page): back to the tabs.
            if (page == 5 && loaded && !Options.IsOpen()) { menu.OpenPageIndex(1); return; }
            // MENU, or PLAY (where backing out of Instant Action or Campaign lands): Home.
            if ((page == 1 || page == 2) && loaded && !Kit.AnyOpen && !Plugin.SettingsOpen)
                { Backup.Once(); HomeScreen.Instance.Open(); }
        }

        // ---------- cover: our background over the game's menu between screens ----------
        // Routing closes our screens in one frame and the next screen opens a frame (or, for Instant
        // Action, half a second) later; without this the game's own menu shows in between.
        static GameObject cover;
        static Text coverText;
        static float hubWaitUntil;
        internal static bool CoverOn;

        public static void LateTick()
        {
            bool on = false;
            string text = "";
            var menu = MainMenu.instance;
            if (menu != null && Enabled && menu.isActiveAndEnabled && !Plugin.SettingsOpen)
            {
                int page = Page(menu);
                bool loaded = ModManager.instance != null && ModManager.instance.contentHasFinishedLoading;
                if (!Kit.AnyOpen)
                {
                    if (loaded && (page == 0 || page == 1 || page == 2)) on = true;
                    else if (page == 3 && pending != null) { on = true; text = "STARTING"; }
                    else if (page == 3 && Time.unscaledTime < hubWaitUntil) on = true;
                    else if (page == 3 && Blackout.Pending) { on = true; text = "STARTING"; }   // Quick Play: the start waits for the fade
                    else if (page == 5 && !Options.IsOpen()) on = true;
                }
            }
            if (on && cover == null)
            {
                cover = Kit.MakeCanvas("RF Cover", 19);
                var bg = Kit.Child("Backdrop", cover.transform);
                Kit.Fill(bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Kit.Img(bg, Kit.Bg, false).raycastTarget = true;
                coverText = Kit.Label(cover.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
            if (cover != null)
            {
                if (cover.activeSelf != on) cover.SetActive(on);
                if (on) coverText.text = text;
            }
            if (on && !CoverOn) Kit.HideGameOverlays(true);
            CoverOn = on;
        }

        // ---------- routes ----------
        public static void Go(int page)
        {
            var menu = MainMenu.instance;
            if (menu == null) return;
            Kit.CloseAll();
            menu.OpenPageIndex(page);
        }

        // Opens one of the match setup screens (null = Missions, or Match without missions of our own), optionally with a map picked.
        public static void OpenHub(KitScreen tab, string map = null)
        {
            MatchScreen.ReopenTab = tab ?? (CoopBridge.Active ? (KitScreen)LobbyScreen.Instance : MissionsScreen.Any ? MissionsScreen.Instance : (KitScreen)MatchScreen.Instance);
            MatchScreen.PendingMap = map;
            hubWaitUntil = Time.unscaledTime + 2f;
            Go(3);
        }

        // Runs an action once Instant Action is loaded (presets, defaults), without showing its screens.
        public static void RunInInstantAction(Func<bool> a)
        {
            pending = a; pendingAt = Time.unscaledTime;
            MatchScreen.SuppressAutoOpen();
            Go(3);
        }

        public static void QuickPlay()
        {
            // Home's START MISSION: the last match again, or our first mission.
            // COOP-01b: solo only; it must not launch a local match inside a co-op session.
            if (!CoopEntryModel.QuickPlayAllowed(CoopBridge.Present ? CoopBridge.Phase : null)) { Toast.Show("Leave the co-op session first.", 3f); return; }
            string last; MatchScreen.PeekLast(out last);
            bool have = last != null && Lookup.Map(last) != null;
            string first = !have ? MissionsScreen.Scenes().FirstOrDefault() : OwnMaps.Is(last) ? last : null;
            if (have || first != null) RunInInstantAction(() => { MatchScreen.EnsureLoaded(); if (first != null) MissionsScreen.Use(first); return MatchScreen.StartMatch(); });
            else OpenHub(null);
        }

        public static void PlayList(string name)
        {
            RunInInstantAction(() =>
            {
                var l = MapLists.LoadAll().FirstOrDefault(x => x.Name == name);
                if (l != null) MapLists.Start(l); else Toast.Show("Map list not found: " + name);
                return MapLists.Running;
            });
        }

        public static void Quit()
        {
            ActionMenu.Show("Quit Ravenfield?", new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Cancel", null),
                new KeyValuePair<string, Action>("Quit game", () => { if (MainMenu.instance != null) MainMenu.instance.Shutdown(); }),
            });
        }

        public static void Workshop()
        {
            var page = Resources.FindObjectsOfTypeAll<ModPage>().FirstOrDefault();
            if (page != null) page.OpenWorkshopInSteam(); else Application.OpenURL("steam://url/SteamWorkshopPage/636480");
        }

        public static void MapEditor()
        {
            var menu = MainMenu.instance;
            if (menu == null) return;
            Kit.CloseAll();
            menu.StartMapEditor();
        }

        public static RectTransform Row(Transform parent, string name, float spacing)
        {
            var go = Kit.Child(name, parent);
            var hl = go.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = spacing; hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            return (RectTransform)go.transform;
        }

    }

    // One-time copy of the files Milestone 01 changes how they're written (map lists, match presets, last match).
    internal static class Backup
    {
        static bool done;
        public static void Once()
        {
            if (done) return;
            done = true;
            try
            {
                string to = System.IO.Path.Combine(Reloaded.Folder, "backup-before-v0.68");
                if (System.IO.Directory.Exists(to)) return;
                System.IO.Directory.CreateDirectory(to);
                CopyDir(System.IO.Path.Combine(Reloaded.Folder, "MapLists"), System.IO.Path.Combine(to, "MapLists"));
                CopyDir(System.IO.Path.Combine(Reloaded.Folder, "MatchPresets"), System.IO.Path.Combine(to, "MatchPresets"));
                string last = System.IO.Path.Combine(Reloaded.Folder, "last-match.txt");
                if (System.IO.File.Exists(last)) System.IO.File.Copy(last, System.IO.Path.Combine(to, "last-match.txt"));
                Plugin.Log.LogInfo("Backed up map lists, match presets and last match to " + to);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Backup before v0.68: " + e.Message); }
        }

        static void CopyDir(string from, string to)
        {
            if (!System.IO.Directory.Exists(from)) return;
            System.IO.Directory.CreateDirectory(to);
            foreach (var f in System.IO.Directory.GetFiles(from)) System.IO.File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)), true);
            foreach (var d in System.IO.Directory.GetDirectories(from)) CopyDir(d, System.IO.Path.Combine(to, System.IO.Path.GetFileName(d)));
        }
    }


}
