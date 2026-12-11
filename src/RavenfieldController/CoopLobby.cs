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
        // Row and column sizes from visual 12 at the 1920x1080 reference (no roster tokens exist).
        const float RowH = 114f, Avatar = 80f, HeadH = 40f;

        GameObject hostRow, guestRow, nextCard;
        Text hostName, hostSub, hostTag, guestName, guestSub, guestTag, countText;
        GameObject guestPerson, guestPlus, hostPerson;
        RawImage hostPic, guestPic;
        float nextAvatarTry;
        Text connValue, addrValue, teamValue, addrLabel;
        Text nextTitle, nextLine, nextHint;
        Image nextPic;
        Button primary, leave;
        string sig = "", nextSig = "";
        bool seenSession; float shownAt;
        readonly CoopReadyGuard guard = new CoopReadyGuard();

        protected override void Build()
        {
            TitleText.text = "INSTANT ACTION";
            var left = Kit.Child("Players", Body);
            Kit.Fill(left, Vector2.zero, new Vector2(0.5f, 1), Vector2.zero, new Vector2(-Tokens.Metrics.ColumnGap / 2, 0));
            Kit.Label(left.transform, "PLAYERS", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -HeadH), Vector2.zero);
            countText = Kit.Label(left.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -HeadH), Vector2.zero);
            hostRow = PlayerRow(left.transform, 0, out hostName, out hostSub, out hostTag, out hostPerson, out _);
            guestRow = PlayerRow(left.transform, 1, out guestName, out guestSub, out guestTag, out guestPerson, out guestPlus);
            hostPic = AvatarPic(hostRow); guestPic = AvatarPic(guestRow);

            var right = Kit.Child("Session", Body);
            Kit.Fill(right, new Vector2(0.5f, 0), Vector2.one, new Vector2(Tokens.Metrics.ColumnGap / 2, 0), Vector2.zero);
            Kit.Label(right.transform, "SESSION", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -HeadH), Vector2.zero);
            // Read-only facts, not focusable: there is nothing to change about them in Milestone 03 (brief: no
            // unsupported toggles). Visual 12's visibility / max players / join in progress / friendly fire are out of scope.
            var facts = Kit.Child("Facts", right.transform);
            Kit.Fill(facts, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -HeadH - 3 * 64 - 2 * Tokens.Metrics.CardGap), new Vector2(0, -HeadH));
            connValue = Fact(facts.transform, 0, "Connection", out _);
            addrValue = Fact(facts.transform, 1, "Host address", out addrLabel);
            teamValue = Fact(facts.transform, 2, "Teams", out _);

            float nextTop = -HeadH - 3 * 64 - 2 * Tokens.Metrics.CardGap - Tokens.Space.XXL;
            Kit.Label(right.transform, "NEXT MATCH", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, nextTop - HeadH), new Vector2(0, nextTop));
            nextCard = Kit.Child("RF Lobby Next", right.transform);
            Kit.Fill(nextCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, nextTop - HeadH - 188), new Vector2(0, nextTop - HeadH));
            var nb = Kit.MakeCard(nextCard, Theme.Interactive);
            nb.onClick.AddListener(() => { if (CoopBridge.IsHost) Kit.Swap(this, MatchScreen.Instance); });
            nextPic = Kit.Picture(nextCard.transform, new Vector2(16, 16), new Vector2(276, -16), new Vector2(0, 0), new Vector2(0, 1));
            Kit.Label(nextCard.transform, "", TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(296, -48), new Vector2(-16, -16)).name = "Kicker";
            nextTitle = Kit.Label(nextCard.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(296, -92), new Vector2(-16, -50));
            nextLine = Kit.Label(nextCard.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(296, -150), new Vector2(-16, -96));
            nextLine.horizontalOverflow = HorizontalWrapMode.Wrap;
            nextHint = Kit.Label(nextCard.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextPrimary, TextAnchor.LowerRight, Vector2.zero, new Vector2(1, 0), new Vector2(296, 12), new Vector2(-20, 44));

            leave = Kit.Button(ActionRow, "CLOSE SESSION", Kit.Style.Secondary, AskLeave, 260);
            primary = Kit.Button(ActionRow, "START", Kit.Style.Primary, Primary, 280);
        }

        GameObject PlayerRow(Transform parent, int i, out Text name, out Text sub, out Text tag, out GameObject person, out GameObject plus)
        {
            var go = Kit.Child("RF Lobby Player " + i, parent);
            float top = -HeadH - i * (RowH + Tokens.Metrics.CardGap * 2);
            Kit.Fill(go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, top - RowH), new Vector2(0, top));
            Kit.Img(go, Theme.Surface, true);   // plain panel: the roster is information, not a button (Nick 11 Dec)
            var av = Kit.Child("Avatar", go.transform);
            Kit.Fill(av, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, -Avatar / 2), new Vector2(18 + Avatar, Avatar / 2));
            Kit.Img(av, Theme.Interactive, true);
            person = Kit.Child("Person", av.transform);
            Kit.Fill(person, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            CoopEntry.Person(person.transform, Avatar / 2, 14, 0.72f, Theme.TextSecondary);
            plus = Kit.Child("Plus", av.transform);
            Kit.Fill(plus, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            CoopEntry.Bar(plus.transform, 22, 38, 36, 4, Theme.TextSecondary); CoopEntry.Bar(plus.transform, 38, 22, 4, 36, Theme.TextSecondary);
            plus.SetActive(false);
            name = Kit.Label(go.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.LowerLeft, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(120, 2), new Vector2(-200, -10));
            sub = Kit.Label(go.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(120, 6), new Vector2(-200, -4));
            sub.horizontalOverflow = HorizontalWrapMode.Wrap;
            tag = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-220, 0), new Vector2(-24, 0));
            return go;
        }

        // The player's Steam avatar over the drawn icon (Nick 11 Dec); hidden until Steam has it.
        static RawImage AvatarPic(GameObject row)
        {
            var av = row.transform.Find("Avatar");
            var go = Kit.Child("Steam Avatar", av);
            Kit.Fill(go, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            var r = go.AddComponent<RawImage>(); r.raycastTarget = false; r.enabled = false;
            return r;
        }

        static void ShowAvatar(RawImage pic, GameObject icon, Texture2D tex)
        {
            pic.texture = tex; pic.enabled = tex != null;
            if (icon != null) icon.SetActive(tex == null);
        }

        Text Fact(Transform parent, int i, string label, out Text labelText)
        {
            var go = Kit.Child("Fact " + label, parent);
            float top = -i * (64 + Tokens.Metrics.CardGap);
            Kit.Fill(go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, top - 64), new Vector2(0, top));
            Kit.Img(go, Theme.Surface, true);
            labelText = Kit.Label(go.transform, label, TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.5f, 1), new Vector2(24, 0), Vector2.zero);
            return Kit.Label(go.transform, "", TS.Body, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(0.4f, 0), Vector2.one, Vector2.zero, new Vector2(-24, 0));
        }

        public override void OnShown()
        {
            MatchScreen.EnsureLoaded();   // the host's draft (NEXT MATCH) when CO-OP is the first tab shown
            MatchScreen.BuildHubTabs(TabRow, this);
            sig = ""; nextSig = ""; nextAvatarTry = 0f;
            seenSession = false; shownAt = Time.unscaledTime; guard.Reset();
            Tick();
            MenuNav.RequestFocus(primary.gameObject.activeSelf ? primary.gameObject : leave.gameObject);
        }

        public override void Tick()
        {
            if (hostRow == null) return;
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
            bool host = CoopBridge.IsHost;
            int peers = CoopBridge.Peers;
            string me = CoopBridge.LocalName, other = CoopBridge.PeerName;
            int rtt = CoopBridge.RoundTripMs;
            bool peerReady = CoopBridge.PeerReady, myReady = CoopBridge.LocalReady;
            // COOP-03 (Nick 11 Dec): the guest's READY resets once when the host comes back with another map, mode or team.
            if (!host)
            {
                var hi = CoopMatchInfo.Decode(CoopBridge.MatchInfo);
                if (guard.Step(myReady, hi != null ? hi.ReadyKey : "", CoopBridge.HostEditing))
                {
                    CoopBridge.SetReady(false); myReady = false;
                    Plugin.Log.LogInfo("[Coop] host changed the match: ready cleared");
                }
            }
            string lan = CoopEntryModel.FirstLan(CoopBridge.LanAddresses);

            SubText.text = CoopEntryModel.LobbySubtitle(CoopBridge.Role, peers, other);
            countText.text = (peers > 0 ? 2 : 1) + " / 2";
            // Host row: always the host.
            hostName.text = host ? Or(me, "You") : Or(other, "Host");
            hostSub.text = host ? "Host · you" : "Host" + (rtt >= 0 ? " · ping " + rtt + " ms" : "");
            hostTag.text = "HOST"; hostTag.color = Theme.TextSecondary;
            // Guest row: the guest, or the open slot with what the guest types.
            bool guestHere = host ? peers > 0 : true;
            guestPerson.SetActive(guestHere && !guestPic.enabled); guestPlus.SetActive(!guestHere);
            if (guestHere)
            {
                guestName.text = host ? Or(other, "Guest") : Or(me, "You");
                guestSub.text = host ? "Guest" + (rtt >= 0 ? " · ping " + rtt + " ms" : "") : "Guest · you";
                bool ready = host ? peerReady : myReady;
                guestTag.text = ready ? "READY" : "NOT READY";
                guestTag.color = ready ? Theme.Success : Theme.TextSecondary;
            }
            else
            {
                guestName.text = "Open slot";
                guestSub.text = lan.Length > 0 ? "Your guest joins with " + lan + "  port " + CoopBridge.Port : "No network address found";
                guestTag.text = "";
            }
            if (Time.unscaledTime >= nextAvatarTry)
            {
                nextAvatarTry = Time.unscaledTime + 1f;
                ShowAvatar(hostPic, hostPerson, CoopBridge.Avatar(!host));
                if (guestHere) ShowAvatar(guestPic, guestPerson, CoopBridge.Avatar(host)); else { guestPic.enabled = false; }
            }
            connValue.text = "Direct · local network";
            addrLabel.text = host ? "Your address" : "Host address";
            addrValue.text = host ? (lan.Length > 0 ? lan + " : " + CoopBridge.Port : "not found") : CoopBridge.LastAddress;
            teamValue.text = "Same team";
            RefreshNext(host);

            // Footer: only when something changed, so focus isn't moved every frame.
            var s = host + "|" + peers + "|" + peerReady + "|" + myReady + "|" + MatchScreen.Queue.Count;
            if (s == sig) return;
            bool peersChanged = sig.Length > 0 && sig.Split('|')[1] != peers.ToString();
            sig = s;
            if (peersChanged) MatchScreen.BuildHubTabs(TabRow, this);   // "CO-OP (n)"
            leave.GetComponentInChildren<Text>().text = host ? "CLOSE SESSION" : "LEAVE SESSION";
            var pt = primary.GetComponentInChildren<Text>();
            if (host)
            {
                pt.text = MatchScreen.Queue.Empty ? "START" : "START (" + MatchScreen.Queue.Count + ")";
                Kit.Restyle(primary, CoopBridge.LaunchBlock == null ? Kit.Style.Primary : Kit.Style.Secondary);
            }
            else
            {
                pt.text = myReady ? "NOT READY" : "READY";
                Kit.Restyle(primary, myReady ? Kit.Style.Secondary : Kit.Style.Primary);
            }
            UpdatePrompts();
        }

        void RefreshNext(bool host)
        {
            // COOP-03: both sides draw the card from the same CoopMatchInfo; the guest's comes from the host's lobby data.
            var info = host ? HostMatchCached() : CoopMatchInfo.Decode(CoopBridge.MatchInfo);
            string map = info != null && info.Map.Length > 0 ? info.Map : null;
            string line = info == null ? (host ? "" : "Waiting for the host's match...") : info.Line();
            if (info != null && info.Queued > 0) line += " · " + info.QueueLine();
            string note = host ? "Edit in Match settings  ›" : guard.Note;
            var s = host + "|" + (info != null ? info.Encode() : "") + "|" + note;
            if (s == nextSig) return;
            nextSig = s;
            nextCard.transform.Find("Kicker").GetComponent<Text>().text = info != null ? info.Kicker(host) : host ? "MATCH SET UP" : "HOST'S CHOICE";
            string title = info != null && info.MapName.Length > 0 ? info.MapName : map != null ? Lookup.MapName(map) : host ? "NO MAP PICKED" : "";
            nextTitle.text = title.ToUpperInvariant();
            nextLine.text = line;
            nextHint.text = note;
            // A guest note is news (the host is editing / changed the match): Warning, like other attention text.
            nextHint.color = host ? Theme.TextPrimary : Theme.Warning;
            MapEntryData md = null;
            try { md = map != null ? Lookup.Map(map) : null; } catch { }
            try { Kit.SetPicture(nextPic, md != null ? md.GetOrLoadImage() : null); } catch { Kit.SetPicture(nextPic, null); }
            // The guest has the same content (COOP-02b), so the picture is usually there; hide the frame when it isn't.
            nextPic.transform.parent.gameObject.SetActive(host || md != null);
            var nb = nextCard.GetComponent<Button>(); if (nb != null) nb.interactable = host;
        }

        // Map lookups aren't free: the lobby redraws every frame, the match is rebuilt 4 times a second.
        static CoopMatchInfo cachedMatch; static float cachedAt = -1f;
        static CoopMatchInfo HostMatchCached()
        {
            if (cachedMatch == null || Time.unscaledTime - cachedAt > 0.25f) { cachedMatch = HostMatch(); cachedAt = Time.unscaledTime; }
            return cachedMatch;
        }

        // The host's next match: the first queued match, else the draft on the Match settings tab.
        internal static CoopMatchInfo HostMatch()
        {
            MatchScreen.EnsureLoaded();
            string map; MatchSettings m; int queued = 0;
            if (!MatchScreen.Queue.Empty)
            {
                int id = MatchScreen.Queue.IdAt(0);
                var e = MatchScreen.Queue.Entry(id);
                map = e != null ? e.Map : null; m = MatchScreen.Queue.Effective(id); queued = MatchScreen.Queue.Count;
            }
            else { map = MatchScreen.CurrentMap; m = MatchScreen.Current; }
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

        void Primary()
        {
            if (CoopBridge.IsHost) { MatchScreen.EnsureLoaded(); MatchScreen.StartFromHub(); return; }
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

        public override bool OnTab(int dir) { MatchScreen.HubTab(this, dir); return true; }
        public override bool OnPrimary() { Primary(); return true; }
        // B on the CO-OP tab = close / leave (with a confirm). The other hub tabs' B comes here first.
        public override bool OnBack() { AskLeave(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (CoopBridge.IsHost) p.Add(new KeyValuePair<string, string>("LB RB", "Tabs"));
            p.Add(new KeyValuePair<string, string>("Start", CoopBridge.IsHost ? "Start" : CoopBridge.LocalReady ? "Not ready" : "Ready"));
            p.Add(new KeyValuePair<string, string>("B", CoopBridge.IsHost ? "Close session" : "Leave session"));
        }
    }
}
