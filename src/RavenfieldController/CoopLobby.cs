// COOP-02a (Milestone 03, brief section 4, visual 12 adapted to two players and direct LAN): the CO-OP tab of the
// Instant Action hub. Left: the roster (host + guest: name, role, connection, readiness, or the open slot with the
// host's address). Right: the session facts that are real today (connection, address, team) and the next match.
// Footer: host CLOSE SESSION + START (only with a ready guest); guest LEAVE SESSION + READY / NOT READY.
// The lobby lives as long as the session (RavenM's CoopSession); this tab only shows it.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal class LobbyScreen : KitScreen
    {
        public static readonly LobbyScreen Instance = new LobbyScreen();
        // Sizes at the 1920x1080 reference body (~770 high); no roster tokens exist.
        const float RowH = 96f, Avatar = 64f, HeadH = 40f, PicH = 300f, Pad = 24f;

        GameObject hostRow, guestRow, setupRow;
        Text hostName, hostSub, hostTag, guestName, guestSub, guestTag;
        GameObject guestPerson, guestPlus, hostPerson;
        RawImage hostPic, guestPic;
        float nextAvatarTry;
        GameObject connStatus, statusLine;
        Text ownership, nextTitle, nextLine, setupValue;
        Image nextPic;
        Button primary, leave;
        string sig = "", nextSig = "";
        bool seenSession; float shownAt;
        readonly CoopReadyGuard guard = new CoopReadyGuard();

        // Developer capture tour only (CaptureTour.cs): draw the lobby from sample facts, no session involved.
        internal static LobbyFacts Preview;
        internal static CoopMatchInfo PreviewMatch;
        internal static bool Previewing => Preview != null;

        protected override void Build()
        {
            TitleText.text = "CO-OP LOBBY";
            float g = Tokens.Metrics.ColumnGap / 2f;

            // ---------- PARTY ----------
            var left = Kit.Child("Party", Body);
            Kit.Fill(left, Vector2.zero, new Vector2(0.5f, 1), new Vector2(0, 44), new Vector2(-g, 0));
            Kit.Round(Kit.Img(left, Theme.Surface, false), Kit.Radius.Panel);
            Kit.Label(left.transform, "PARTY", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - HeadH + 8), new Vector2(-Pad, -Pad + 8));
            hostRow = PlayerRow(left.transform, 0, out hostName, out hostSub, out hostTag, out hostPerson, out _);
            guestRow = PlayerRow(left.transform, 1, out guestName, out guestSub, out guestTag, out guestPerson, out guestPlus);
            hostPic = AvatarPic(hostRow); guestPic = AvatarPic(guestRow);
            float y = -Pad - HeadH - 2 * (RowH + Tokens.Metrics.CardGap) - Tokens.Space.L;
            var cw = Kit.Child("Connection", left.transform);
            Kit.Fill(cw, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, y - 32), new Vector2(-Pad, y));
            connStatus = KitControls.Status(cw.transform, StatusKind.Confirmed, "");
            Kit.Fill(connStatus, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ownership = Kit.Label(left.transform, LobbyModel.Ownership, TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, y - 120), new Vector2(-Pad, y - 48));
            ownership.horizontalOverflow = HorizontalWrapMode.Wrap; ownership.lineSpacing = 1.2f;
            var lw = Kit.Child("Leave", left.transform);
            Kit.Fill(lw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Pad, Pad), new Vector2(-Pad, Pad + Tokens.Metrics.MinimumControlHeight + 8));
            var lh = lw.AddComponent<HorizontalLayoutGroup>(); lh.childControlWidth = lh.childControlHeight = true; lh.childForceExpandWidth = lh.childForceExpandHeight = true;
            leave = Kit.Button(lw.transform, "LEAVE SESSION...", Kit.Style.Secondary, AskLeaveOrPreview, 0f);

            // ---------- SESSION CONFIGURATION ----------
            var right = Kit.Child("Session", Body);
            Kit.Fill(right, new Vector2(0.5f, 0), Vector2.one, new Vector2(g, 44), Vector2.zero);
            Kit.Round(Kit.Img(right, Theme.Surface, false), Kit.Radius.Panel);
            Kit.Label(right.transform, "SESSION CONFIGURATION", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, -Pad - HeadH + 8), new Vector2(-Pad, -Pad + 8));
            nextPic = Kit.Picture(right.transform, new Vector2(Pad, -Pad - HeadH - PicH), new Vector2(-Pad, -Pad - HeadH), new Vector2(0, 1), new Vector2(1, 1));
            Kit.Round(nextPic.transform.parent.GetComponent<Image>(), Kit.Radius.Control);
            float ny = -Pad - HeadH - PicH - Tokens.Space.L;
            nextTitle = Kit.Label(right.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, ny - 44), new Vector2(-Pad, ny));
            KitFitLabel.Attach(nextTitle);
            nextLine = Kit.Label(right.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, ny - 110), new Vector2(-Pad, ny - 50));
            nextLine.horizontalOverflow = HorizontalWrapMode.Wrap; nextLine.verticalOverflow = VerticalWrapMode.Truncate;
            setupRow = Kit.Child("RF Lobby Match setup", right.transform);
            Kit.Fill(setupRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(Pad, Pad), new Vector2(-Pad, Pad + Tokens.Metrics.MinimumControlHeight + 8));
            var sb = Kit.MakeCard(setupRow, Theme.Interactive);
            Kit.Round(setupRow.GetComponent<Image>(), Kit.Radius.Control);
            sb.onClick.AddListener(() => { if (!Previewing && CoopBridge.IsHost) Kit.Swap(this, MatchScreen.Instance); });
            Kit.Label(setupRow.transform, "Match setup", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(Tokens.Space.L, 0), new Vector2(-200, 0));
            setupValue = Kit.Label(setupRow.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(200, 0), new Vector2(-Tokens.Space.L, 0));

            // The truthful status / launch blocker above the footer (visuals 11 / 12).
            var stw = Kit.Child("Status", Body);
            Kit.Fill(stw, new Vector2(0, 0), new Vector2(1, 0), new Vector2(4, 0), new Vector2(0, 32));
            statusLine = KitControls.Status(stw.transform, StatusKind.Info, "", true);
            Kit.Fill(statusLine, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            primary = Kit.Button(ActionRow, "START MATCH", Kit.Style.Primary, Primary, 300);
        }

        GameObject PlayerRow(Transform parent, int i, out Text name, out Text sub, out Text tag, out GameObject person, out GameObject plus)
        {
            var go = Kit.Child("RF Lobby Player " + i, parent);
            float top = -Pad - HeadH - i * (RowH + Tokens.Metrics.CardGap);
            Kit.Fill(go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(Pad, top - RowH), new Vector2(-Pad, top));
            Kit.Round(Kit.Img(go, Theme.Interactive, true), Kit.Radius.Control);   // plain row: the roster is information, not a button (Nick 11 Dec)
            go.GetComponent<Image>().raycastTarget = false;
            var av = Kit.Child("Avatar", go.transform);
            Kit.Fill(av, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(16, -Avatar / 2), new Vector2(16 + Avatar, Avatar / 2));
            Kit.Img(av, Theme.Thumbnail, true);
            person = Kit.Child("Person", av.transform);
            Kit.Fill(person, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Icons.Place(person.transform, IconId.User, new Vector2(0.5f, 0.5f), Vector2.zero, Tokens.Metrics.IconSize * 1.5f, Theme.TextSecondary);
            plus = Kit.Child("Plus", av.transform);
            Kit.Fill(plus, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Icons.Place(plus.transform, IconId.UserPlus, new Vector2(0.5f, 0.5f), Vector2.zero, Tokens.Metrics.IconSize * 1.5f, Theme.TextSecondary);
            plus.SetActive(false);
            float x = 16 + Avatar + Tokens.Space.L;
            name = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(x, 2), new Vector2(-200, -8));
            KitFitLabel.Attach(name);
            sub = Kit.Label(go.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(x, 6), new Vector2(-200, -4));
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            tag = Kit.Label(go.transform, "", TS.Body, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-220, 0), new Vector2(-Tokens.Space.L, 0));
            return go;
        }

        // The player's Steam avatar over the drawn icon (Nick 11 Dec); hidden until Steam has it.
        static RawImage AvatarPic(GameObject row)
        {
            var av = row.transform.Find("Avatar");
            var go = Kit.Child("Steam Avatar", av);
            Kit.Fill(go, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
            var r = go.AddComponent<RawImage>(); r.raycastTarget = false; r.enabled = false;
            return r;
        }

        static void ShowAvatar(RawImage pic, GameObject icon, Texture2D tex)
        {
            pic.texture = tex; pic.enabled = tex != null;
            if (icon != null) icon.SetActive(tex == null);
        }

        public override void OnShown()
        {
            MatchScreen.EnsureLoaded();   // the host's draft (NEXT MATCH) when CO-OP is the first tab shown
            if (Previewing) PreviewTabs(); else MatchScreen.BuildHubTabs(TabRow, this);
            sig = ""; nextSig = ""; nextAvatarTry = 0f;
            seenSession = false; shownAt = Time.unscaledTime; guard.Reset();
            Tick();
            // Start on the launch button when it can act; otherwise on the next useful control (host: Match setup,
            // guest: Leave) instead of letting focus fall onto the tab row.
            // Decided from the lobby facts, not the button: on the first frame of a live lobby the button state
            // isn't updated yet (0.80.1 live host started on the tab row).
            var f0 = Facts();
            GameObject first = LobbyModel.PrimaryEnabled(f0) ? primary.gameObject : f0.Host ? setupRow.gameObject : leave.gameObject;
            MenuNav.RequestFocus(first);
            wantFirst = first; mouseAtShow = Input.mousePosition;   // 0.81.0 live host still ended on the tab row: keep asking for a moment (see Tick)
        }

        public override void OnHidden() { Preview = null; PreviewMatch = null; }

        // The host's tab row as a session would show it (guest: none), for the capture tour's preview only.
        void PreviewTabs()
        {
            Kit.Clear(TabRow);
            if (!Preview.Host) return;
            Kit.Glyph(TabRow, "LB");
            foreach (var w in WorkspaceModel.Tabs(true, true)) Kit.Tab(TabRow, WorkspaceModel.TabLabel(w, MatchScreen.Queue.Count).ToUpperInvariant(), w == Workspace.Lobby, null);
            Kit.Glyph(TabRow, "RB");
        }

        // Live facts from the session (RavenM's co-op API through CoopBridge), or the tour's sample.
        LobbyFacts Facts()
        {
            if (Previewing) return Preview;
            return new LobbyFacts
            {
                Host = CoopBridge.IsHost, Peers = CoopBridge.Peers, Me = CoopBridge.LocalName, Other = CoopBridge.PeerName,
                Rtt = CoopBridge.RoundTripMs, MyReady = CoopBridge.LocalReady, PeerReady = CoopBridge.PeerReady,
                Block = CoopBridge.LaunchBlock, Lan = CoopEntryModel.FirstLan(CoopBridge.LanAddresses), Port = CoopBridge.Port, Code = CoopBridge.SteamCode,
                HostEditing = CoopBridge.HostEditing, GuardNote = guard.Note,
            };
        }

        GameObject wantFirst; Vector3 mouseAtShow;

        // A live lobby rebuilds parts of itself in its first second (phase Hosting -> Lobby, tab row), which could leave
        // focus on the tab row or nowhere. Until the first focus lands (max 3 s, and only while focus is on the tab row
        // or empty), ask again. Any focus the player moves into the body ends it.
        void KeepFirstFocus()
        {
            if (wantFirst == null) return;
            var cur = MenuNav.CurrentFocus;
            // The mouse moving hands focus to hover (MenuNav.FollowMouse); never fight it. Any deliberate press after the
            // screen opened (D-pad, stick, LB/RB, keys, clicks) means the player is navigating: stop for good (0.81.3).
            if (cur == wantFirst || Time.unscaledTime - shownAt > 3f || !wantFirst.activeInHierarchy || Input.mousePosition != mouseAtShow
                || MenuNav.LastUserInputAt > shownAt) { wantFirst = null; return; }
            if (cur == null || (TabRow != null && cur.transform.IsChildOf(TabRow))) MenuNav.RequestFocus(wantFirst);
            else wantFirst = null;
        }

        public override void Tick()
        {
            if (hostRow == null) return;
            KeepFirstFocus();
            if (!Previewing)
            {
                var phase = CoopBridge.Phase;
                // The session ended (closed, left, lost): leave the co-op hub. The reason, if any, shows as a message
                // (CoopBridge.Tick) and the PLAY page comes back.
                // 0.69.3: right after HOST SESSION the phase still reads Off for a frame (RavenM's session model updates in
                // its own Update), which sent the host straight back to PLAY. Only leave once a session was seen here, or
                // when none shows up within 2 s.
                // 0.69.9: the hub's tabs were built while the phase still read Off (no LOBBY tab): rebuild once the session shows.
                if (phase != "Off" && !seenSession) { seenSession = true; MatchScreen.BuildHubTabs(TabRow, this); }
                if (phase == "Off" || phase == "Closing")
                {
                    if (phase == "Off" && (seenSession || Time.unscaledTime - shownAt > 2f))
                    {
                        // COOP-02b: refused for mods: PLAY reopens the session screen with the list and the download.
                        if (CoopEntryModel.IsContent(CoopBridge.LastError)) CoopEntry.AfterHub = CoopEntry.Resume.Session;
                        MatchScreen.LeaveHub();
                    }
                    return;
                }
                // COOP-03 (Nick 11 Dec): the guest's READY resets once when the host comes back with another map, mode or team.
                if (!CoopBridge.IsHost)
                {
                    var hi = CoopMatchInfo.Decode(CoopBridge.MatchInfo);
                    if (guard.Step(CoopBridge.LocalReady, hi != null ? hi.ReadyKey : "", CoopBridge.HostEditing))
                    {
                        CoopBridge.SetReady(false);
                        Plugin.Log.LogInfo("[Coop] host changed the match: ready cleared");
                    }
                }
            }
            var f = Facts();
            bool host = f.Host;

            SubText.text = LobbyModel.Subtitle(f);
            var hr = LobbyModel.HostRow(f); var gr = LobbyModel.GuestRow(f);
            KitFitLabel.SetText(hostName, hr.Name); hostSub.text = hr.Role;
            hostTag.text = hr.State; hostTag.color = Theme.TextSecondary;
            guestPerson.SetActive(!gr.Open && !guestPic.enabled); guestPlus.SetActive(gr.Open);
            KitFitLabel.SetText(guestName, gr.Name); guestSub.text = gr.Role;
            guestTag.text = gr.State; guestTag.color = gr.Ok ? Theme.Success : Theme.TextSecondary;
            if (!Previewing && Time.unscaledTime >= nextAvatarTry)
            {
                nextAvatarTry = Time.unscaledTime + 1f;
                ShowAvatar(hostPic, hostPerson, CoopBridge.Avatar(!host));
                if (!gr.Open) ShowAvatar(guestPic, guestPerson, CoopBridge.Avatar(host)); else { guestPic.enabled = false; }
            }
            bool ok; string conn = LobbyModel.Connection(f, out ok);
            KitControls.SetStatus(connStatus, ok ? StatusKind.Confirmed : StatusKind.Pending, conn);
            bool att; string st = LobbyModel.Status(f, out att);
            KitControls.SetStatus(statusLine, att ? (host ? StatusKind.Locked : StatusKind.Warning) : StatusKind.Info, st);
            setupValue.text = LobbyModel.SetupValue(f) + (host ? "  ›" : "");
            var sb = setupRow.GetComponent<Button>(); if (sb != null && sb.interactable != host) sb.interactable = host;   // guests: read only, not focusable
            RefreshNext(host);

            // Footer: only when something changed, so focus isn't moved every frame.
            var s = host + "|" + f.Peers + "|" + f.PeerReady + "|" + f.MyReady + "|" + (f.Block ?? "");
            if (s == sig) return;
            bool peersChanged = sig.Length > 0 && sig.Split('|')[1] != f.Peers.ToString();
            sig = s;
            if (peersChanged && !Previewing) MatchScreen.BuildHubTabs(TabRow, this);
            leave.GetComponentInChildren<Text>().text = LobbyModel.LeaveLabel(f).ToUpperInvariant();
            primary.GetComponentInChildren<Text>().text = LobbyModel.PrimaryLabel(f);
            // UX-03b (Nick 12 Dec): the lobby launches the host's standalone match only; START obeys the existing gate.
            // A blocked START drops to the Secondary fill: grey text on the dimmed orange fill was unreadable (0.80.0 shots).
            bool can = LobbyModel.PrimaryEnabled(f);
            var style = can && (host || !f.MyReady) ? Kit.Style.Primary : Kit.Style.Secondary;
            Kit.Restyle(primary, style);
            Kit.SetEnabled(primary, can, style);
            UpdatePrompts();
        }

        void RefreshNext(bool host)
        {
            // COOP-03: both sides draw the card from the same CoopMatchInfo; the guest's comes from the host's lobby data.
            var info = Previewing ? PreviewMatch : host ? HostMatchCached() : CoopMatchInfo.Decode(CoopBridge.MatchInfo);
            string map = info != null && info.Map.Length > 0 ? info.Map : null;
            string line = info == null ? (host ? "" : "Waiting for the host's match...") : info.Line();
            if (info != null && info.Queued > 0) line += " · " + info.QueueLine();
            var s = host + "|" + (info != null ? info.Encode() : "");
            if (s == nextSig) return;
            nextSig = s;
            string title = info != null && info.MapName.Length > 0 ? info.MapName : map != null ? Lookup.MapName(map) : host ? "No map picked" : "";
            KitFitLabel.SetText(nextTitle, title);
            nextLine.text = line;
            MapEntryData md = null;
            try { md = map != null ? Lookup.Map(map) : null; } catch { }
            try { Kit.SetPicture(nextPic, md != null ? md.GetOrLoadImage() : null); } catch { Kit.SetPicture(nextPic, null); }
        }

        // Map lookups aren't free: the lobby redraws every frame, the match is rebuilt 4 times a second.
        static CoopMatchInfo cachedMatch; static float cachedAt = -1f;
        static CoopMatchInfo HostMatchCached()
        {
            if (cachedMatch == null || Time.unscaledTime - cachedAt > 0.25f) { cachedMatch = HostMatch(); cachedAt = Time.unscaledTime; }
            return cachedMatch;
        }

        // The host's next match: the standalone match on the Match tab (UX-03b: rotation playback is solo only, so
        // the working rotation is never what the lobby launches; it is kept untouched for after the session).
        internal static CoopMatchInfo HostMatch()
        {
            MatchScreen.EnsureLoaded();
            string map = MatchScreen.CurrentMap; MatchSettings m = MatchScreen.Current; int queued = 0;
            m = m ?? new MatchSettings();
            var info = new CoopMatchInfo { Map = map ?? "", Queued = queued };
            try { info.MapName = map != null ? Lookup.MapName(map) : ""; } catch { }
            MapEntryData md = null;
            try { md = map != null ? Lookup.Map(map) : null; } catch { }
            var mode = Lookup.Mode(m.Mode) ?? GameManager.GetDefaultGameMode();
            var cfg = mode != null ? mode.configuration : null;
            bool scripted = md != null && md.metaData.hasBuiltInGameMode;
            info.Mode = scripted ? "Map's own mode" : mode != null ? mode.name : (m.Mode ?? "");
            if (cfg == null || cfg.showBotCountConfig)
            {
                int auto = md != null ? md.metaData.suggestedBots / 2 : 15;
                int b0 = m.Bots0 ?? auto, b1 = m.Bots1 ?? auto;
                info.Bots = (m.Bots0.HasValue || m.Bots1.HasValue) ? b0 + " / " + b1 : "Auto (" + auto + ")";
            }
            if (cfg == null || cfg.showGameLengthConfig)
            {
                var labels = MatchScreen.LengthLabels();
                info.Length = labels[Mathf.Clamp(m.Length ?? 1, 0, labels.Length - 1)];
            }
            if (cfg == null || cfg.showRespawnTimeConfig) info.Respawn = Mathf.RoundToInt(m.Respawn ?? 5f);
            info.Night = (m.Night ?? false) || (mode != null && mode.name.Equals("haunted", StringComparison.InvariantCultureIgnoreCase));
            int team = m.Team ?? 0;
            try { info.Team = team < 0 ? "Spectate" : GameManager.instance.GetTeamName(team); } catch { }
            return info;
        }

        // COOP-03: the host publishes its next match twice a second while the lobby is up, from any hub tab, and says
        // whether it is editing (the MATCH SETTINGS or ARMIES tab is up, not the main menu or an AAR).
        static float publishAt;
        internal static void HostPublish()
        {
            if (Time.unscaledTime < publishAt || !CoopBridge.IsHost || CoopBridge.Phase != "Lobby") return;
            publishAt = Time.unscaledTime + 0.5f;
            try
            {
                bool editing = MatchScreen.Instance.IsOpen || ArmiesScreen.Instance.IsOpen;   // pickers stack over these, so they count too
                CoopBridge.SetMatchInfo(HostMatchCached().Encode(), editing);
            }
            catch (Exception e) { publishAt = Time.unscaledTime + 5f; Plugin.Log.LogWarning("[Coop] match info not sent: " + e.Message); }
        }

        static string Or(string a, string b) { return string.IsNullOrEmpty(a) ? b : a; }

        void AskLeaveOrPreview() { if (Previewing) Toast.Show("Preview: no session"); else AskLeave(); }

        void Primary()
        {
            if (Previewing) { Toast.Show("Preview: no session"); return; }
            if (CoopBridge.IsHost && CoopBridge.LaunchBlock != null) { Toast.Show(CoopBridge.LaunchBlock); return; }
            if (CoopBridge.IsHost) { MatchScreen.EnsureLoaded(); MatchScreen.StartMatch(); return; }
            CoopBridge.SetReady(!CoopBridge.LocalReady);
        }

        internal static void AskLeave()
        {
            bool host = CoopBridge.IsHost;
            string other = CoopBridge.PeerName;
            ActionMenu.Show(host ? "Close the co-op session?" : "Leave the co-op session?",
                host ? (CoopBridge.Peers > 0 ? Or(other, "Your guest") + " goes back to the main menu." : null) : "You go back to the main menu.",
                new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Cancel", null),
                    new KeyValuePair<string, Action>(host ? "Close session" : "Leave session", () => CoopBridge.Leave()),
                });
        }

        public override bool OnTab(int dir) { if (!Previewing) MatchScreen.HubTab(this, dir); return true; }
        public override bool OnPrimary() { Primary(); return true; }
        // B on the CO-OP tab = close / leave (with a confirm). The other hub tabs' B comes here first.
        public override bool OnBack() { if (Previewing) Close(); else AskLeave(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            var f = Facts();
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (f.Host) p.Add(new KeyValuePair<string, string>("LB RB", "Workspaces"));
            var sp = LobbyModel.StartPrompt(f);
            if (sp != null) p.Add(new KeyValuePair<string, string>("Start", sp));
            p.Add(new KeyValuePair<string, string>("B", f.Host ? "Close session" : "Leave session"));
        }
    }
}
