// Reloaded startup screen (v0.61.0, boards Startup 1-5, plan https://claude.ai/artifact/H68Fxz93NFTiG6Ljb2cgQd).
// After the splash, the game's main menu scene loads custom content behind its own dialog (Ravenfield logo,
// particles, blue bars). This screen covers that with the plain dark Reloaded background, the Home wordmark and
// one band at the bottom fed by the game's own loader: bytes and files done (ModManager.OnAsyncWorkerJobDone),
// its workers' states (LoadContentDialog.RegisterWorker) and its error lines (LoadContentDialog.AppendError).
// The loader itself is untouched. Problems wait for Continue and then close the game's own dialogs through
// their own buttons. If the loader stops moving for 45 s, or the setting is off, the game's dialog shows as before.
using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class Startup
    {
        static ConfigEntry<bool> enabled, keepDetails;
        public static void Bind(ConfigFile c)
        {
            keepDetails = c.Bind("Interface", "StartupDetails", false, "Startup screen: keep the loading details panel (one row per content loader) open every launch. View on the pad, or M / Tab, shows and hides it.");
            enabled = c.Bind("Interface", "ReloadedStartup", true, "Reloaded startup screen: while the game loads custom content after the splash, show the dark Reloaded screen with the game's own progress instead of its loading dialog. Problems are listed and wait for Continue.");
        }
        public static bool Enabled => enabled == null || enabled.Value;

        // ---------- facts from the game's loader ----------
        static int filesTotal, filesDone;
        static long bytesTotal, bytesDone;
        static readonly LoadModWorker[] workers = new LoadModWorker[8];
        static readonly Dictionary<string, string> modOfFile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly List<KeyValuePair<string, string>> knownMods = new List<KeyValuePair<string, string>>();
        static readonly List<string> errorLines = new List<string>();

        internal static void OnReloadContent()
        {
            ModsView.ContentReloaded();   // v0.65.3: nothing waits for a reload any more
            if (finished) Rearm();   // Mods page "Reload content" after the launch (v0.62.2): same screen again
            filesTotal = filesDone = 0; bytesTotal = bytesDone = 0;
            Array.Clear(workers, 0, workers.Length);
            modOfFile.Clear(); knownMods.Clear();
            try
            {
                foreach (var m in ModManager.instance.GetActiveMods())
                {
                    string name = StartupModel.ModName(m.title, m.ToString());
                    knownMods.Add(new KeyValuePair<string, string>(m.ToString(), name));
                    if (m.content == null) continue;
                    foreach (var fi in m.content.GetGameContent())
                    {
                        filesTotal++; bytesTotal += fi.Length;
                        modOfFile[fi.Name] = name;
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Startup] content list: " + e.Message); }
            moved = Time.unscaledTime;
            Plugin.Log.LogInfo("[Startup] loading " + filesTotal + " content files, " + StartupModel.Size(bytesTotal));
        }

        internal static void OnFileDone(FileInfo file)
        {
            filesDone++;
            try { bytesDone += file.Length; } catch { }
            moved = Time.unscaledTime;
        }

        internal static void OnWorker(int index, LoadModWorker w) { if (index >= 0 && index < workers.Length) workers[index] = w; }
        internal static void OnError(string message) { if (!string.IsNullOrEmpty(message)) errorLines.Add(message); }

        // ---------- state ----------
        static bool finished;          // once per launch
        static StartupStage stage = StartupStage.Idle;
        static float moved, contentDoneAt = -1f, fadeAt = -1f, lastSig = -1f;
        static bool acked, hidDialog, fadingIn;
        static readonly CoverFade fade = new CoverFade();
        static readonly StartupFacts facts = new StartupFacts();

        static bool reload;

        static void Rearm()
        {
            finished = false; reload = true;
            stage = StartupStage.Idle;
            fadeAt = contentDoneAt = lastSig = -1f; moved = 0f;
            acked = hidDialog = false;
            errorLines.Clear(); skipped = 0; versionWarning = false;
            Plugin.Log.LogInfo("[Startup] content reload from the Mods page");
        }

        // While a reload covers the screen, Reloaded screens and menu navigation underneath get no input.
        public static bool BlocksInput => reload && Showing;

        // Home must not open over the problem list.
        public static bool HoldHome => stage == StartupStage.Problems;
        public static bool Showing => root != null && root.activeSelf;
        // Built (in one long frame, right after the menu comes up), or not coming.
        public static bool Settled => finished || !Enabled || root != null;

        public static void Tick()
        {
            if (finished) return;
            var menu = MainMenu.instance;
            var mm = ModManager.instance;
            float now = Time.unscaledTime;
            if (fadeAt >= 0f)
            {
                float t = fade.Step(Time.unscaledDeltaTime);
                group.alpha = Mathf.Min(group.alpha, 1f - MotionModel.Smooth(t));
                if (t >= 1f) Finish("done");
                return;
            }
            facts.Enabled = Enabled;
            facts.MenuUp = menu != null && mm != null;
            if (!facts.MenuUp && root == null) return;
            facts.ContentDone = mm != null && mm.contentHasFinishedLoading;
            if (facts.ContentDone && contentDoneAt < 0f) contentDoneAt = now;
            facts.SinceContentDone = contentDoneAt < 0f ? -1f : now - contentDoneAt;
            float sig = bytesDone;
            foreach (var w in workers) if (w != null) { try { sig += w.GetProgress(); } catch { } }
            if (sig != lastSig) { lastSig = sig; moved = now; }
            if (moved <= 0f) moved = now;
            facts.SinceProgress = now - moved;
            var dlg = LoadContentDialog.instance;
            facts.ProblemsPending = dlg != null && ((dlg.errorPanel != null && dlg.errorPanel.activeSelf) || (dlg.versionPanel != null && dlg.versionPanel.activeSelf));
            facts.ProblemsAcked = acked;
            facts.HomeOpen = Kit.AnyOpen;
            facts.FrontendOn = Frontend.Enabled;
            facts.Reload = reload;

            var next = StartupModel.Next(facts);
            if (next == StartupStage.Idle) return;
            if (next == StartupStage.GiveUp) { GiveUp(); return; }
            if (root == null) { try { Build(); } catch (Exception e) { Plugin.Log.LogWarning("[Startup] build: " + e); GiveUp(); return; } Plugin.Log.LogInfo("[Startup] screen up");
                // At launch the splash lies over it and fades out; a reload starts from the Mods page, so there it fades in itself.
                fadingIn = reload && Kit.Animations;
                if (fadingIn) { group.alpha = 0f; fade.Start(Tokens.Motion.CoverInMs, false); }
            }
            else if (fadingIn)
            {
                float t = fade.Step(Time.unscaledDeltaTime);
                group.alpha = MotionModel.Smooth(t);
                fadingIn = t < 1f;
            }
            if (next != stage)
            {
                if (next == StartupStage.Problems) ShowProblems(dlg);
                if (stage == StartupStage.Problems) problemsBox.SetActive(false);
                stage = next;
                caption.text = StartupModel.Caption(stage, reload);
                SetPrompts();
            }
            if (stage == StartupStage.Done)
            {
                fadeAt = now; fadingIn = false;
                fade.Start(Kit.Animations ? Tokens.Motion.CoverOutMs : 0f, true);
                if (reload) Plugin.Log.LogInfo("[Startup] reload done"); else Plugin.Log.LogInfo("[Startup] into Home after " + (contentDoneAt >= 0f ? (now - contentDoneAt).ToString("0.0") + " s of preparing" : "?"));
                return;
            }
            if (stage != StartupStage.Problems) TickPictures(Time.unscaledDeltaTime);   // still while there is something to read over it
            Refresh(now);
            if (stage == StartupStage.Problems && PerfBench.Running && !acked) { PerfBench.Problems = errorLines.Count; Continue(dlg); }   // nobody is there to press Continue
            else if (IntroVideo.BlocksInput) { }   // the press that skips it is not for this screen
            else if (stage == StartupStage.Problems) ProblemInput(dlg);
            else DetailsInput();
            bool showDetails = detailsOpen && stage == StartupStage.Loading;
            if (detailsBox.activeSelf != showDetails) detailsBox.SetActive(showDetails);
            if (detailsPrompt.activeSelf != (stage == StartupStage.Loading)) detailsPrompt.SetActive(stage == StartupStage.Loading);
            if (showDetails) RefreshDetails();
        }

        // After the game's coroutines (which may re-enable its dialog this frame), before drawing.
        public static void LateTick()
        {
            if (finished || root == null || !root.activeSelf) return;
            var dlg = LoadContentDialog.instance;
            if (dlg == null) return;
            var cv = dlg.GetComponent<Canvas>();
            if (cv != null && cv.enabled) { cv.enabled = false; hidDialog = true; }
        }

        static void Refresh(float now)
        {
            if (stage == StartupStage.Loading)
            {
                var states = new List<string>(); var mods = new List<string>();
                foreach (var w in workers)
                {
                    if (w == null) continue;
                    states.Add(w.state.ToString());
                    string mod; modOfFile.TryGetValue(w.currentFileName ?? "", out mod);
                    mods.Add(mod ?? w.currentFileName);
                }
                status.text = filesTotal > 0 ? StartupModel.Status(states, mods) : "Starting";
                int pct = StartupModel.Percent(bytesDone, bytesTotal);
                SetBar(pct < 0 ? -1f : pct / 100f, now);
                percent.text = pct < 0 ? "" : pct + "%";
                factsLine.text = StartupModel.FactsLine(filesDone, filesTotal, bytesDone, bytesTotal);
            }
            else if (stage == StartupStage.Preparing)
            {
                status.text = reload ? "Finishing up" : "Building the Home screen";
                percent.text = "";
                SetBar(-1f, now);   // nothing measurable here: indeterminate
                factsLine.text = filesTotal > 0 ? StartupModel.FactsLine(filesDone, filesTotal, bytesDone, bytesTotal) : "";
            }
            else if (stage == StartupStage.Problems)
            {
                percent.text = "";
                SetBar(1f, now);
                factsLine.text = filesTotal > 0 ? (filesTotal - skipped) + " of " + filesTotal + " files loaded" : "";
            }
        }

        // ---------- details (board Startup 3) ----------
        static bool detailsOpen;
        static GameObject detailsBox, detailsPrompt;
        static Text detailsCounts, detailsRaw;
        class WorkerRow { public GameObject Go; public Text File, Mod, State; public RectTransform Fill; }
        static readonly List<WorkerRow> workerRows = new List<WorkerRow>();

        static void DetailsInput()
        {
            var pad = Plugin.Pad;
            if ((pad != null && pad.Pressed(Btn.Back)) || Input.GetKeyDown(KeyCode.Tab)) ToggleDetails();   // M arrives as View (UiInput)
        }

        static void ToggleDetails()
        {
            detailsOpen = !detailsOpen;
            if (detailsPromptView != null) detailsPromptView.SetLabel(detailsOpen ? "Hide details" : "Details");
        }

        static void RefreshDetails()
        {
            var raw = new List<string>();
            int shown = 0;
            for (int i = 0; i < workers.Length; i++)
            {
                var w = workers[i];
                if (w == null) continue;
                if (shown >= workerRows.Count) workerRows.Add(WorkerRowMake());
                var r = workerRows[shown++];
                if (!r.Go.activeSelf) r.Go.SetActive(true);
                string st = w.state.ToString();
                raw.Add(st);
                string file = string.IsNullOrEmpty(w.currentFileName) ? "—" : w.currentFileName;
                string mod; modOfFile.TryGetValue(w.currentFileName ?? "", out mod);
                r.File.text = file;
                r.Mod.text = mod ?? "";
                r.State.text = StartupModel.Friendly(st);
                bool busy = StartupModel.Busy(st);
                r.State.color = busy ? Theme.TextPrimary : Theme.TextSecondary;
                float prog = 0f; try { prog = busy ? Mathf.Clamp01(w.GetProgress()) : 0f; } catch { }
                r.Fill.anchorMax = new Vector2(prog, 1f);
            }
            for (int i = shown; i < workerRows.Count; i++) if (workerRows[i].Go.activeSelf) workerRows[i].Go.SetActive(false);
            detailsCounts.text = StartupModel.DetailCounts(filesDone, filesTotal, errorLines.Count);
            detailsRaw.text = StartupModel.RawLine(raw);
        }

        static WorkerRow WorkerRowMake()
        {
            var r = new WorkerRow();
            r.Go = Kit.Child("Loader", detailsRows);
            Kit.Img(r.Go, Theme.Interactive, true);
            r.Go.AddComponent<LayoutElement>().preferredHeight = 64;
            r.File = Kit.Label(r.Go.transform, "", TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -30), new Vector2(-190, -6));
            r.State = Kit.Label(r.Go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-180, -30), new Vector2(-14, -6));
            r.Mod = Kit.Label(r.Go.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 14), new Vector2(-14, 34));
            var track = Kit.Place(Kit.Child("Track", r.Go.transform), Vector2.zero, new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 9));
            Kit.Img(track, Theme.Thumbnail, false);
            var f = Kit.Place(Kit.Child("Fill", track.transform), Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            Kit.Img(f, Theme.Accent, false);
            r.Fill = (RectTransform)f.transform;
            return r;
        }

        static LoadingBand band;
        static void SetBar(float frac, float now) => band.SetBar(frac, now);

        // ---------- problems ----------
        static int skipped;
        static bool versionWarning;
        const int MaxRows = 8;   // the rest are counted; every line is also in the BepInEx log

        static void ShowProblems(LoadContentDialog dlg)
        {
            var list = new List<StartupProblem>();
            foreach (var l in errorLines) list.Add(StartupModel.Parse(l, knownMods));
            versionWarning = dlg != null && (dlg.showVersionWarning || (dlg.versionPanel != null && dlg.versionPanel.activeSelf));
            if (versionWarning) list.Add(StartupModel.VersionWarning());
            int errors = 0, warnings = 0;
            foreach (var p in list) { if (p.Error) errors++; else warnings++; Plugin.Log.LogInfo("[Startup] problem (" + (p.Error ? "error" : "warning") + ") " + p.Mod + ": " + p.Text); }
            skipped = errors;
            Kit.Clear(problemsRows);
            problemsTitle.text = StartupModel.ProblemsTitle(list.Count);
            problemsSummary.text = StartupModel.ProblemsSummary(errors, warnings);
            for (int i = 0; i < list.Count && i < MaxRows; i++) Row(list[i]);
            if (list.Count > MaxRows)
                Kit.Txt(Kit.Child("More", problemsRows), "+ " + (list.Count - MaxRows) + " more in BepInEx/LogOutput.log", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft);
            status.text = StartupModel.ProblemsStatus(errors);
            problemsBox.SetActive(true);
        }

        static void Row(StartupProblem p)
        {
            var row = Kit.Child("Problem", problemsRows);
            Kit.Img(row, Theme.Interactive, true);
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(14, 14, 10, 10); hl.spacing = Tokens.Space.M; hl.childAlignment = TextAnchor.UpperLeft;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var ic = Kit.Child("Icon", row.transform);
            Kit.Img(ic, p.Error ? Theme.Danger : Theme.Warning, true);
            var ile = ic.AddComponent<LayoutElement>(); ile.preferredWidth = ile.preferredHeight = Tokens.Metrics.CheckIndicator;
            Kit.Label(ic.transform, p.Error ? "✕" : "!", TS.SmallStatus, FontStyle.Bold, Theme.OnAccent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var col = Kit.Child("Text", row.transform);
            var vl = col.AddComponent<VerticalLayoutGroup>(); vl.spacing = 2;
            vl.childControlWidth = vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            col.AddComponent<LayoutElement>().flexibleWidth = 1;
            Kit.Txt(Kit.Child("Mod", col.transform), p.Mod, TS.Secondary, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft);
            var t = Kit.Txt(Kit.Child("Message", col.transform), p.Text, TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        static void ProblemInput(LoadContentDialog dlg)
        {
            var pad = Plugin.Pad;
            bool padOn = pad != null && pad.Connected;
            if ((padOn && pad.Pressed(Btn.A)) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) Continue(dlg);
            else if (versionWarning && ((padOn && pad.Pressed(Btn.Y)) || Input.GetKeyDown(KeyCode.Y))) VersionGuide(dlg);
        }

        static void Continue(LoadContentDialog dlg)
        {
            if (acked) return;
            acked = true;
            Plugin.Log.LogInfo("[Startup] problems acknowledged");
            // Through the game's own buttons, so its error flow is unchanged (the error panel opens the version panel next).
            try
            {
                if (dlg != null && dlg.errorPanel != null && dlg.errorPanel.activeSelf) dlg.CloseErrorPanel();
                if (dlg != null && dlg.versionPanel != null && dlg.versionPanel.activeSelf) dlg.CloseVersionPanel();
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Startup] closing the game's dialog: " + e.Message); }
        }

        static void VersionGuide(LoadContentDialog dlg)
        {
            try { if (dlg != null) dlg.OpenVersionInfo(); } catch (Exception e) { Plugin.Log.LogWarning("[Startup] version guide: " + e.Message); }
        }

        // ---------- end ----------
        static void GiveUp()
        {
            if (root != null || stage != StartupStage.Idle)
                Plugin.Log.LogInfo("[Startup] handing back to the game's loading dialog" + (Enabled ? " (no progress for " + StartupModel.StallSeconds + " s)" : " (setting off)"));
            var dlg = LoadContentDialog.instance;
            if (hidDialog && dlg != null)
            {
                bool any = (dlg.barPanel != null && dlg.barPanel.activeSelf) || (dlg.errorPanel != null && dlg.errorPanel.activeSelf) || (dlg.versionPanel != null && dlg.versionPanel.activeSelf);
                var cv = dlg.GetComponent<Canvas>();
                if (cv != null && any) cv.enabled = true;
            }
            Finish("given up");
        }

        static void Finish(string why)
        {
            finished = true; reload = false;
            stage = StartupStage.Done;
            if (root != null)
            {
                if (below != null) Drop(below.sprite);
                Drop(nextArt); nextArt = null;
                Plugin.Log.LogInfo("[Startup] the picture changed " + changes + " times");
                UnityEngine.Object.Destroy(root); root = null;
            }
            workerRows.Clear();
        }

        // ---------- pictures ----------
        // Another one every five seconds, fading over the last (Nick 28 Dec). Only two are loaded besides the first.
        static PictureCycle cycle;
        static List<string> order;
        static int at, changes;
        static Image below, above;
        static Sprite firstArt, nextArt;
        static string firstName;

        static void FirstPicture()
        {
            var art = CustomImages.NextBuiltIn(Pictures, out firstName);
            firstArt = art != null ? Kit.Sprite(art) : null;
        }

        static void StartPictures(Transform clip)
        {
            below = Kit.Picture(clip, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
            above = Kit.Picture(clip, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
            above.transform.parent.GetComponent<Image>().color = Theme.Clear;   // the one below shows through
            Kit.SetPicture(below, firstArt);
            order = CustomArt.After(CustomImages.BuiltIn(Pictures), firstName, new System.Random());
            at = changes = 0; nextArt = null;
            cycle = new PictureCycle(Tokens.Motion.PictureMs, Kit.Animations ? Tokens.Motion.PictureFadeMs : 0f);
        }
        const string Pictures = "art.loading-";

        static void TickPictures(float dt)
        {
            if (order.Count == 0 || Reloaded.SplashShowing || IntroVideo.Showing) return;   // nobody sees it yet: the first one starts its five seconds afterwards
            float t = cycle.Step(dt, nextArt != null);
            if (cycle.WantsNext && nextArt == null) LoadNext();
            if (nextArt == null || (t <= 0f && !cycle.Fading)) return;
            if (above.sprite != nextArt) Kit.SetPicture(above, nextArt);
            above.color = Theme.White(MotionModel.Smooth(t));
            if (t < 1f) return;
            var old = below.sprite;
            Kit.SetPicture(below, nextArt);
            Kit.SetPicture(above, null);
            nextArt = null; changes++;
            Drop(old);
        }

        static void LoadNext()
        {
            string name = order[at];
            at = (at + 1) % order.Count;
            if (name == firstName) { nextArt = firstArt; return; }
            var tex = CustomImages.Fresh(name);
            if (tex != null) nextArt = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            else { Plugin.Log.LogWarning("[Startup] picture " + name + " can't be read"); order.Remove(name); at = 0; }
        }

        // The first one stays: the page backdrop is made from it.
        static void Drop(Sprite s)
        {
            if (s == null || s == firstArt) return;
            var tex = s.texture;
            UnityEngine.Object.Destroy(s); UnityEngine.Object.Destroy(tex);
        }

        // ---------- build ----------
        static GameObject root, problemsBox;
        static CanvasGroup group;
        static Text caption, status, percent, factsLine, problemsTitle, problemsSummary;
        static RectTransform problemsRows, promptRow, detailsRows;
        static PromptView detailsPromptView;

        static void SetPrompts()
        {
            Kit.Clear(promptRow);
            if (stage != StartupStage.Problems) return;
            var c = PromptView.Make(promptRow, "A", "Continue");
            ClickTo(c.gameObject, () => Continue(LoadContentDialog.instance));
            if (versionWarning)
            {
                var v = PromptView.Make(promptRow, "Y", "Version guide");
                ClickTo(v.gameObject, () => VersionGuide(LoadContentDialog.instance));
            }
        }

        static void ClickTo(GameObject go, Action a)
        {
            var hit = go.AddComponent<Image>(); hit.color = Color.clear;   // invisible hit area for the mouse
            go.AddComponent<Button>().onClick.AddListener(() => a());
        }

        static void Build()
        {
            const float Inset = Tokens.Metrics.PageInset;
            root = Kit.MakeCanvas("RF Startup", 31500);   // above the game's menu and dialogs, below the splash (32000)
            Kit.TrackMenuScale(root.GetComponent<CanvasScaler>());
            group = root.AddComponent<CanvasGroup>();
            var bg = Kit.Place(Kit.Child("Background", root.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Img(bg, Theme.Background, false).raycastTarget = true;   // the game's menu underneath gets no clicks

            FirstPicture();
            if (KitBackdrop.Current == null) KitBackdrop.Show(firstArt);   // until the menu has the chosen map's picture
            KitBackdrop.Page(root.transform);

            // Strip and wordmark where Home draws them (KitScreen header), so the hand-over doesn't move them.
            float edge = LoadingBand.Edge;
            var strip = Kit.Place(Kit.Child("Header Strip", root.transform), new Vector2(0, 1), Vector2.one, new Vector2(edge, -118), new Vector2(-edge, -24));
            KitHousing.Strip(strip);
            var word = Kit.Label(root.transform, "RAVENFIELD  " + Theme.Rich(Tokens.Colors.Accent) + "RELOADED</color>", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft,
                new Vector2(0, 1), new Vector2(0.6f, 1), new Vector2(edge + Tokens.Space.L, -118), new Vector2(0, -24));
            word.supportRichText = true;

            // The base pictures, one after the other (Nick 27 Dec: "there's nothing for the custom content loading screen"), in a housing between the two strips.
            var pp = Kit.Place(Kit.Child("Picture Panel", root.transform), Vector2.zero, Vector2.one, new Vector2(Inset, LoadingBand.Above), new Vector2(-Inset, -118 - Tokens.Metrics.ColumnGap));
            KitHousing.Round(pp);
            var clip = Kit.Place(Kit.Child("Clip", pp.transform), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Kit.Round(Kit.Img(clip, Theme.Background, true), Kit.Radius.Panel);
            clip.AddComponent<Mask>().showMaskGraphic = true;
            StartPictures(clip.transform);

            // Prompt row (problems only), bottom-left like a Kit footer.
            var pr = Kit.Child("Prompts", root.transform);
            Kit.Fill(pr, Vector2.zero, Vector2.zero, new Vector2(Inset, 24), new Vector2(Inset + 700, 72));
            var phl = pr.AddComponent<HorizontalLayoutGroup>();
            phl.spacing = Tokens.Space.XL; phl.childAlignment = TextAnchor.MiddleLeft;
            phl.childControlWidth = phl.childControlHeight = true; phl.childForceExpandWidth = phl.childForceExpandHeight = false;
            promptRow = (RectTransform)pr.transform;

            // The band (shared with the match loading curtain, LoadingBand) and the version line.
            band = new LoadingBand(root.transform);
            caption = band.Caption; status = band.Status; percent = band.Percent; factsLine = band.Facts;

            // Problems: one surface panel above the band.
            problemsBox = Kit.Child("Problems", root.transform);
            var prt = (RectTransform)problemsBox.transform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = new Vector2(1, 0); prt.pivot = new Vector2(0.5f, 0);
            float over = LoadingBand.Above + Tokens.Space.XXL;   // over the picture, clear of its housing
            prt.offsetMin = new Vector2(Inset + Tokens.Space.XXL, over); prt.offsetMax = new Vector2(-Inset - Tokens.Space.XXL, over);
            Kit.Img(problemsBox, Theme.Surface, true); KitHousing.Round(problemsBox);
            var pv = problemsBox.AddComponent<VerticalLayoutGroup>();
            pv.padding = new RectOffset(18, 18, 16, 18); pv.spacing = Tokens.Metrics.CardGap;
            pv.childControlWidth = pv.childControlHeight = true; pv.childForceExpandWidth = true; pv.childForceExpandHeight = false;
            var pfit = problemsBox.AddComponent<ContentSizeFitter>(); pfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var head = Kit.Child("Head", problemsBox.transform);
            head.AddComponent<LayoutElement>().preferredHeight = 26;
            problemsTitle = Kit.Label(head.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            problemsSummary = Kit.Label(head.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var rows = Kit.Child("Rows", problemsBox.transform);
            var rv = rows.AddComponent<VerticalLayoutGroup>(); rv.spacing = Tokens.Space.S;
            rv.childControlWidth = rv.childControlHeight = true; rv.childForceExpandWidth = true; rv.childForceExpandHeight = false;
            problemsRows = (RectTransform)rows.transform;
            problemsBox.SetActive(false);

            // Loading details: a surface panel at the right, above the band (View / M / Tab, setting keeps it open).
            detailsBox = Kit.Child("Details", root.transform);
            var drt = (RectTransform)detailsBox.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(1, 0); drt.pivot = new Vector2(1, 0);
            drt.anchoredPosition = new Vector2(-Inset - Tokens.Space.XXL, over); drt.sizeDelta = new Vector2(660, 0);
            Kit.Img(detailsBox, Theme.Surface, true); KitHousing.Round(detailsBox);
            var dv = detailsBox.AddComponent<VerticalLayoutGroup>();
            dv.padding = new RectOffset(18, 18, 16, 16); dv.spacing = Tokens.Metrics.CardGap;
            dv.childControlWidth = dv.childControlHeight = true; dv.childForceExpandWidth = true; dv.childForceExpandHeight = false;
            detailsBox.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var dh = Kit.Child("Head", detailsBox.transform);
            dh.AddComponent<LayoutElement>().preferredHeight = 26;
            Kit.Label(dh.transform, "LOADING DETAILS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            detailsCounts = Kit.Label(dh.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var drows = Kit.Child("Rows", detailsBox.transform);
            var drv = drows.AddComponent<VerticalLayoutGroup>(); drv.spacing = Tokens.Space.S;
            drv.childControlWidth = drv.childControlHeight = true; drv.childForceExpandWidth = true; drv.childForceExpandHeight = false;
            detailsRows = (RectTransform)drows.transform;
            var rawGo = Kit.Child("Raw", detailsBox.transform);
            rawGo.AddComponent<LayoutElement>().preferredHeight = 22;
            detailsRaw = Kit.Label(rawGo.transform, "", TS.SmallStatus, FontStyle.Normal, Theme.TextDisabled, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            detailsOpen = keepDetails != null && keepDetails.Value;
            detailsBox.SetActive(false);

            // "View  Details" at the right end of the facts line.
            detailsPrompt = Kit.Child("DetailsPrompt", band.PromptRow);
            var dpl = detailsPrompt.AddComponent<HorizontalLayoutGroup>();
            dpl.childAlignment = TextAnchor.MiddleRight; dpl.childControlWidth = dpl.childControlHeight = true; dpl.childForceExpandWidth = dpl.childForceExpandHeight = false;
            detailsPromptView = PromptView.Make((RectTransform)detailsPrompt.transform, "View", detailsOpen ? "Hide details" : "Details");
            ClickTo(detailsPromptView.gameObject, ToggleDetails);
            detailsPrompt.SetActive(false);
        }
    }

    internal static class StartupPatches
    {
        [HarmonyPrefix, HarmonyPatch(typeof(ModManager), nameof(ModManager.ReloadModContent))]
        static void Reload() { LoadAhead.Begin(); try { Diagnostics.ContentLoadStarted(); } catch { } PerfFixes.LoadStarted("content"); try { PerfTrace.ContentLoadStarted(Diagnostics.LoadFiles, Diagnostics.LoadBytes); } catch { } try { Startup.OnReloadContent(); } catch (Exception e) { Plugin.Log.LogWarning("[Startup] " + e.Message); } }

        [HarmonyPostfix, HarmonyPatch(typeof(ModManager), nameof(ModManager.FinalizeLoadedModContent))]
        static void LoadDone() { LoadAhead.End(); try { Diagnostics.ContentLoadDone(); } catch { } try { PerfTrace.ContentLoadDone(); } catch { } PerfFixes.LoadEnded("content"); }   // v0.66.0 ABOUT load time

        [HarmonyPostfix, HarmonyPatch(typeof(ModManager), nameof(ModManager.OnAsyncWorkerJobDone))]
        static void FileDone(FileInfo file) { try { Startup.OnFileDone(file); } catch { } }

        [HarmonyPostfix, HarmonyPatch(typeof(LoadContentDialog), nameof(LoadContentDialog.RegisterWorker))]
        static void Worker(int index, LoadModWorker worker) => Startup.OnWorker(index, worker);

        [HarmonyPostfix, HarmonyPatch(typeof(LoadContentDialog), nameof(LoadContentDialog.AppendError))]
        static void Error(string message) => Startup.OnError(message);
    }
}
