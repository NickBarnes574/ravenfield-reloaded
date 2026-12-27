// UX-03 capture tour (0.79.1, developer-only visual regression tool; Nick 12 Dec: keep it while it restores state safely). Nick, 12 Dec: "make a temporary button that
// automates that, so that I don't have to manually click every thing". Shift + review key (Shift+F6) on any Instant
// Action workspace screen (Match / Rotation / Armies & Mutators) walks every UX-03 screen and the F9 gallery at each
// resolution in Debug.ReviewResolutions, saves one review shot per state (ReviewShots folders), then restores the
// original resolution, the screen it started on and the working rotation.
// It never saves files: an empty working rotation gets two sample matches for the pictures and is cleared again
// afterwards; a rotation that already had matches is only read. Pickers are closed without confirming.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class CaptureTour
    {
        static ConfigEntry<string> resolutions;
        static int startW, startH;
        static FullScreenMode startMode;
        static KitScreen startHub;
        static bool addedSamples;
        static FrontTab startFront;
        static bool live;   // a real co-op session: capture its lobby only
        static int playIndex = -2;   // -2 = PLAY not raised by the tour
        static CoopEntry.Resume keepResume;
        static FrontTab keepFront;

        static void PlayBack()
        {
            if (playIndex == -2) return;
            if (playIndex < 0) PlayTab.Instance.Close(); else Kit.MoveTo(PlayTab.Instance, playIndex);
            CoopEntry.AfterHub = keepResume; Frontend.Last = keepFront;
            playIndex = -2;
        }

        static WorkingQueue Q => MatchScreen.Queue;

        public static void Bind(ConfigFile c)
        {
            resolutions = c.Bind("Debug", "ReviewResolutions", "1920x1080,1280x800", "Developer (UX-03 capture tour, Shift + review key on an Instant Action screen): resolutions the tour captures, comma separated WIDTHxHEIGHT. The original resolution is restored at the end.");
        }

        static KitScreen OpenHub()
        {
            if (live) return LobbyScreen.Instance.IsOpen ? LobbyScreen.Instance : null;
            if (MatchScreen.Instance.IsOpen) return MatchScreen.Instance;
            if (RotationScreen.Instance.IsOpen) return RotationScreen.Instance;
            if (ArmiesScreen.Instance.IsOpen) return ArmiesScreen.Instance;
            return null;
        }

        // Closes whatever is stacked over the workspace screen, then swaps the workspace to want.
        static void Hub(KitScreen want)
        {
            var cur = OpenHub();
            if (cur == null) return;
            int guard = 0;
            while (Kit.Top != null && Kit.Top != cur && guard++ < 10) Kit.Top.Close();
            if (cur != want) Kit.Swap(cur, want);
        }

        internal static List<KeyValuePair<int, int>> Sizes()
        {
            var l = new List<KeyValuePair<int, int>>();
            foreach (var part in (resolutions != null ? resolutions.Value : "").Split(','))
            {
                var wh = part.Trim().ToLowerInvariant().Split('x');
                int w, h;
                if (wh.Length == 2 && int.TryParse(wh[0], out w) && int.TryParse(wh[1], out h) && w >= 640 && h >= 480) l.Add(new KeyValuePair<int, int>(w, h));
            }
            if (l.Count == 0) l.Add(new KeyValuePair<int, int>(Screen.width, Screen.height));
            return l;
        }

        static void Step(List<KeyValuePair<string, Action>> p, string name, Action a) { p.Add(new KeyValuePair<string, Action>(name, a)); }

        // Shift + review key. Returns false (with a toast) where the tour can't start.
        public static bool TryStart()
        {
            if (ReviewShots.Running) return true;
            if (GameManager.instance != null && GameManager.instance.ingame) { Toast.Show("Capture tour: open Instant Action from the main menu first"); return false; }
            live = CoopBridge.Active;
            if (live && !LobbyScreen.Instance.IsOpen) { Toast.Show("Capture tour in a session: open the co-op lobby first"); return false; }
            startHub = OpenHub();
            if (startHub == null) { Toast.Show("Capture tour: open Instant Action (Match, Rotation or Armies) first"); return false; }
            startW = Screen.width; startH = Screen.height; startMode = Screen.fullScreenMode;
            startFront = Frontend.Last;
            addedSamples = false;
            bool wasEmpty = Q.Empty;

            var p = new List<KeyValuePair<string, Action>>();
            if (live)
            {
                // Real host or guest lobby (each player presses it on their own machine); nothing else is opened.
                string role = CoopBridge.IsHost ? "host" : "guest";
                foreach (var size in Sizes())
                {
                    int lw = size.Key, lh = size.Value;
                    Step(p, ReviewShots.NoShot + "resolution " + lw + "x" + lh, () => { Hub(LobbyScreen.Instance); Screen.SetResolution(lw, lh, startMode); ReviewShots.Hold(2.5f); });
                    Step(p, "lobby-live-" + role, () => Hub(LobbyScreen.Instance));
                }
                Step(p, ReviewShots.NoShot + "restore", Restore);
                ReviewShots.Run(p, Restore);
                Toast.Show("Capture tour started: live " + role + " lobby. Hands off until it says done");
                return true;
            }
            foreach (var size in Sizes())
            {
                int w = size.Key, h = size.Value;
                Step(p, ReviewShots.NoShot + "resolution " + w + "x" + h, () => { Hub(MatchScreen.Instance); Screen.SetResolution(w, h, startMode); ReviewShots.Hold(2.5f); });
                if (wasEmpty) Step(p, "rotation-empty", () => { Clear(); Hub(RotationScreen.Instance); });
                Step(p, ReviewShots.NoShot + "samples", () => { Hub(MatchScreen.Instance); AddSamples(); });
                Step(p, "match", () => Hub(MatchScreen.Instance));
                Step(p, "match-more-settings", () => { Hub(MatchScreen.Instance); MoreMatchSettings.Show("Standalone match", MatchScreen.Current, () => Lookup.Map(MatchScreen.CurrentMap), null); });
                // SO-01b: Spec Ops rules with the Enhanced rows, on a throwaway copy (the draft is never changed).
                Step(p, "match-more-specops-native", () => { Hub(MatchScreen.Instance); MoreMatchSettings.Show("Standalone match", SpecOpsSample(false), () => Lookup.Map(MatchScreen.CurrentMap), null); MoreMatchSettings.FocusLabel("Mission"); });
                Step(p, "match-more-specops-enhanced", () => { Hub(MatchScreen.Instance); MoreMatchSettings.Show("Standalone match", SpecOpsSample(true), () => Lookup.Map(MatchScreen.CurrentMap), null); MoreMatchSettings.FocusLabel("Difficulty"); });
                Step(p, "browser-select-battlefield", () => { Hub(MatchScreen.Instance); MapBrowser.ShowFor(BrowserCaller.Standalone, -1, l => { }, MatchScreen.CurrentMap); });
                Step(p, "rotation", () => Hub(RotationScreen.Instance));
                Step(p, "rotation-entry-editor", () => { Hub(RotationScreen.Instance); if (!Q.Empty) RotationEntryEditor.Show(Q.IdAt(0)); });
                Step(p, "browser-replace-map", () => { Hub(RotationScreen.Instance); if (!Q.Empty) MapBrowser.ShowFor(BrowserCaller.Entry, 0, l => { }, Q.Entry(Q.IdAt(0)).Map); });
                Step(p, "browser-add-maps-2-marked", () => { Hub(RotationScreen.Instance); MapBrowser.ShowFor(BrowserCaller.Batch, -1, l => { }); MapBrowser.Instance.MarkForReview(2); });
                Step(p, "saved-lists", () => { Hub(RotationScreen.Instance); SavedListsScreen.Show(); });
                Step(p, "armies-mutators", () => Hub(ArmiesScreen.Instance));
                Step(p, "mutators-all", () => { Hub(ArmiesScreen.Instance); MutatorsScreen.Show(null); MutatorsScreen.Instance.ReviewView(0, ""); });
                Step(p, "mutators-enabled", () => { Hub(ArmiesScreen.Instance); MutatorsScreen.Show(null); MutatorsScreen.Instance.ReviewView(1, ""); });
                Step(p, "mutators-filtered-empty", () => { Hub(ArmiesScreen.Instance); MutatorsScreen.Show(null); MutatorsScreen.Instance.ReviewView(0, "zzqx"); });
                foreach (var lp in LobbyPreviews())
                {
                    var kv = lp;
                    Step(p, "lobby-preview-" + kv.Key, () => { Hub(MatchScreen.Instance); LobbyScreen.Preview = kv.Value; LobbyScreen.PreviewMatch = LobbyScreen.HostMatch(); LobbyScreen.Instance.Open(); });
                }
                // PLAY is normally the root under Instant Action: raise it for the shot, then put it back in place
                // (opening it plainly would also replay "back from the hub" and reopen the Single/Co-op choice).
                Step(p, "play", () =>
                {
                    Hub(MatchScreen.Instance);
                    playIndex = Kit.StackIndex(PlayTab.Instance); keepResume = CoopEntry.AfterHub; keepFront = Frontend.Last;
                    CoopEntry.AfterHub = CoopEntry.Resume.None;
                    PlayTab.Instance.Open();
                });
                Step(p, ReviewShots.NoShot + "play back", PlayBack);
                Step(p, "mods", () => { Hub(MatchScreen.Instance); ModsTab.Instance.Open(); });
                Step(p, "mods-long-name", () => { if (!ModsTab.Instance.IsOpen) { Hub(MatchScreen.Instance); ModsTab.Instance.Open(); } ModsTab.Instance.ReviewLongestName(); });
                Step(p, ReviewShots.NoShot + "gallery", () => { Hub(MatchScreen.Instance); ComponentGallery.Instance.Open(); });
                p.AddRange(ComponentGallery.Instance.ShotPlan());
                Step(p, ReviewShots.NoShot + "gallery close", () => { if (ActionMenu.Instance.IsOpen) ActionMenu.Instance.Close(); ComponentGallery.Instance.Close(); });
            }
            Step(p, ReviewShots.NoShot + "restore", Restore);
            ReviewShots.Run(p, Restore);
            Toast.Show("Capture tour started: " + Sizes().Count + " resolutions. Hands off until it says done");
            return true;
        }

        // Sample lobby states (names are placeholders, not real players): host waiting / guest joined / guest ready,
        // guest not ready / ready / host editing.
        static List<KeyValuePair<string, LobbyFacts>> LobbyPreviews()
        {
            string lan = "192.168.1.20"; int port = 27015;
            return new List<KeyValuePair<string, LobbyFacts>>
            {
                new KeyValuePair<string, LobbyFacts>("host-waiting", new LobbyFacts { Host = true, Peers = 0, Me = "Host player", Code = "123456789", Lan = lan, Port = port, Block = CoopEntryModel.LaunchBlock("Lobby", "Host", 0, false, null) }),
                new KeyValuePair<string, LobbyFacts>("host-guest-not-ready", new LobbyFacts { Host = true, Peers = 1, Me = "Host player", Other = "Guest player", Rtt = 34, Block = CoopEntryModel.LaunchBlock("Lobby", "Host", 1, false, "Guest player") }),
                new KeyValuePair<string, LobbyFacts>("host-guest-ready", new LobbyFacts { Host = true, Peers = 1, Me = "Host player", Other = "Guest player", Rtt = 34, PeerReady = true, Block = null }),
                new KeyValuePair<string, LobbyFacts>("guest-not-ready", new LobbyFacts { Host = false, Peers = 1, Me = "Guest player", Other = "Host player", Rtt = 34, Block = CoopEntryModel.LaunchBlock("Lobby", "Guest", 1, false, null) }),
                new KeyValuePair<string, LobbyFacts>("guest-ready", new LobbyFacts { Host = false, Peers = 1, Me = "Guest player", Other = "Host player", Rtt = 34, MyReady = true, Block = CoopEntryModel.LaunchBlock("Lobby", "Guest", 1, false, null) }),
                new KeyValuePair<string, LobbyFacts>("guest-host-editing", new LobbyFacts { Host = false, Peers = 1, Me = "Guest player", Other = "Host player", Rtt = 34, HostEditing = true, Block = CoopEntryModel.LaunchBlock("Lobby", "Guest", 1, false, null) }),
            };
        }

        static MatchSettings SpecOpsSample(bool enhanced)
        {
            var t = MatchScreen.Current.Clone();
            var m = Lookup.Modes().FirstOrDefault(x => x.sourceMod != null && x.sourceMod.isOfficialContent && x.name.Equals("spec ops", StringComparison.OrdinalIgnoreCase));
            if (m == null) return t;
            t.Mode = m.name; t.FieldsMode = m.name; t.Fields = new Dictionary<string, string>();
            if (enhanced) { t.Fields[So01Settings.KMission] = "1"; t.Fields[So01Settings.KMarksmen] = "0"; }
            return t;
        }

        static void AddSamples()
        {
            if (!Q.Empty) return;
            var maps = Lookup.Maps().Where(m => m != null && m.sceneName != MatchScreen.CurrentMap).Take(1).Select(m => m.sceneName).ToList();
            Q.AddDraft(MatchScreen.CurrentMap, MatchScreen.Current);
            Q.AddMaps(maps, MatchScreen.Current);
            addedSamples = true;
        }

        static void Clear()
        {
            if (!addedSamples) return;
            Q.Clear();
            addedSamples = false;
        }

        // Also runs if the tour is cut short (Debug.ReviewShots turned off mid-run).
        static void Restore()
        {
            try
            {
                PlayBack();
                if (ComponentGallery.Instance.IsOpen) ComponentGallery.Instance.Close();
                if (!live) { Hub(MatchScreen.Instance); }
                Clear();
                if (startHub != null) Hub(startHub);
                if (Screen.width != startW || Screen.height != startH || Screen.fullScreenMode != startMode) Screen.SetResolution(startW, startH, startMode);
                ReviewShots.Hold(1.5f);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Capture tour restore: " + e.Message); }
            if (startFront != null) Frontend.Last = startFront;
            startHub = null; live = false;
        }
    }
}
