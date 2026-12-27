// COOP-01b (Milestone 03, brief section 3, visuals 10 + 11): the co-op entry flow.
//
//   PLAY > Instant Action > [ SINGLE PLAYER | CO-OP ]            (ChoiceScreen, only when RavenM's co-op API is there)
//                                      CO-OP > [ HOST SESSION | JOIN SESSION ]
//                                              Host -> SessionScreen;  Join -> JoinScreen -> SessionScreen
//
// One full-screen two-card component serves both choices. No tabs before a play context is chosen; B returns to
// the previous choice and its focus (Kit.Push/Pop keep returnFocus). Without RavenM the Instant Action card goes
// straight to the hub as before. Session state comes only from CoopBridge (RavenM's CoopSession), never from
// which screen is showing.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class CoopEntry
    {
        // Co-op UI shows when RavenM's co-op API is loaded and usable.
        public static bool Offered => CoopBridge.Present && CoopBridge.Available;

        // PLAY's Instant Action card.
        public static void OpenInstantAction()
        {
            if (!Offered) { Frontend.OpenHub(null); return; }
            if (CoopBridge.Active) { if (InLobby) OpenLobby(); else SessionScreen.Instance.Open(); return; }
            PlayModeScreen.Instance.Open();
        }

        // Back from the hub lands on PLAY; this reopens the choice the player came through (brief: B returns to the
        // prior selection). Set when the hub is opened from a choice, consumed by PlayTab.
        internal enum Resume { None, PlayMode, Session }
        internal static Resume AfterHub;

        // COOP-02a: the session's home is the hub's CO-OP tab (brief: Co-op initially active for host and guest).
        public static bool InLobby { get { var p = CoopBridge.Phase; return p == "Hosting" || p == "Lobby"; } }
        public static void OpenLobby() { AfterHub = Resume.None; Frontend.OpenHub(LobbyScreen.Instance); }

        public static void OpenHubFrom(Resume r) { AfterHub = r; Frontend.OpenHub(null); }

        public static bool ResumeOnPlay()
        {
            var r = AfterHub; AfterHub = Resume.None;
            if (r == Resume.PlayMode && Offered && !CoopBridge.Active) { PlayModeScreen.Instance.Open(); return true; }
            if (r == Resume.Session && (CoopBridge.Active || CoopEntryModel.IsContent(CoopBridge.LastError))) { SessionScreen.Instance.Open(); return true; }
            return false;
        }

        public static void Host()
        {
            if (!CoopBridge.Host())
            {
                string head, advice; CoopEntryModel.Explain(CoopBridge.LastError, CoopBridge.Port, out head, out advice);
                Toast.Show(CoopBridge.LastError.Length > 0 ? head : "Couldn't start hosting.");
                return;
            }
            OpenLobby();
        }

        // ---------- card icons (Lucide, the shared library) ----------
        public enum Icon { One, Two, HostPlus }

        const float CardIcon = 96f;   // twice the large icon size: the card's picture, art is 128 px
        internal static void DrawIcon(Transform box, Icon icon)
        {
            var id = icon == Icon.One ? IconId.User : icon == Icon.Two ? IconId.Users : IconId.UserPlus;
            Icons.Place(box, id, new Vector2(0.5f, 0.5f), Vector2.zero, CardIcon, Theme.TextSecondary);
        }
    }

    // ================= the shared full-screen two-card choice (visuals 10 and 11) =================
    internal abstract class ChoiceScreen : KitScreen
    {
        protected struct Choice { public string Title, Line1, Line2; public CoopEntry.Icon Icon; public Action Pick; }
        protected abstract string Heading { get; }
        protected abstract string Sub { get; }
        protected abstract Choice Left { get; }
        protected abstract Choice Right { get; }
        GameObject leftCard;
        // Card size from visual 10 at the 1920x1080 reference: two 560 x 420 cards, ColumnGap apart.
        const float CardW = 560f, CardH = 420f;

        protected override void Build()
        {
            TitleText.text = Heading;
            SubText.text = Sub;
            var row = Frontend.Row(Body, "Cards", Tokens.Metrics.ColumnGap);
            float half = CardW + Tokens.Metrics.ColumnGap / 2f;
            Kit.Fill(row.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-half, -CardH / 2f + 20), new Vector2(half, CardH / 2f + 20));
            leftCard = Card(row, Left);
            Card(row, Right);
        }

        GameObject Card(RectTransform row, Choice ch)
        {
            var go = Kit.Child("RF Choice " + ch.Title, row);
            var b = Kit.MakeCard(go, Theme.Interactive);
            KitHousing.Card(go);
            var pick = ch.Pick;
            b.onClick.AddListener(() => pick());
            var icon = Kit.Child("Icon", go.transform);
            Kit.Fill(icon, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-100, -170), new Vector2(100, -60));
            CoopEntry.DrawIcon(icon.transform, ch.Icon);
            Kit.Label(go.transform, ch.Title, TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -250), new Vector2(-24, -200));
            var l1 = Kit.Label(go.transform, ch.Line1, TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -310), new Vector2(-40, -268));
            l1.horizontalOverflow = HorizontalWrapMode.Wrap;
            var l2 = Kit.Label(go.transform, ch.Line2, TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -380), new Vector2(-40, -316));
            l2.horizontalOverflow = HorizontalWrapMode.Wrap;
            return go;
        }

        public override void OnShown() { MenuNav.RequestFocus(leftCard); }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }

    // Visual 10.
    internal class PlayModeScreen : ChoiceScreen
    {
        public static readonly PlayModeScreen Instance = new PlayModeScreen();
        protected override string Heading => "INSTANT ACTION";
        protected override string Sub => "Choose how you want to play.";
        protected override Choice Left => new Choice { Title = "SINGLE PLAYER", Line1 = "Fight against AI on your own.", Line2 = "Configure a match or build a map rotation.", Icon = CoopEntry.Icon.One,
            Pick = () => CoopEntry.OpenHubFrom(CoopEntry.Resume.PlayMode) };
        protected override Choice Right => new Choice { Title = "CO-OP", Line1 = "Fight alongside a friend.", Line2 = "Host or join a session, over the internet or at home.", Icon = CoopEntry.Icon.Two,
            Pick = () => CoopChoiceScreen.Instance.Open() };
    }

    // Visual 11. Wording adapted to the approved scope: two players, direct LAN or a Steam friend over the internet (27 Dec).
    internal class CoopChoiceScreen : ChoiceScreen
    {
        public static readonly CoopChoiceScreen Instance = new CoopChoiceScreen();
        protected override string Heading => "CO-OP";
        protected override string Sub => "Create or join a cooperative session.";
        protected override Choice Left => new Choice { Title = "HOST SESSION", Line1 = "Create a cooperative lobby.", Line2 = "Set up the match. A Steam friend can join from anywhere.", Icon = CoopEntry.Icon.HostPlus,
            Pick = CoopEntry.Host };
        protected override Choice Right => new Choice { Title = "JOIN SESSION", Line1 = "Join a friend's lobby.", Line2 = "Play using the host's match configuration.", Icon = CoopEntry.Icon.Two,
            Pick = () => JoinScreen.Instance.Open() };
    }

    // ================= join: a Steam friend, or host address + port (direct IP, decision 2) =================
    internal class JoinScreen : KitScreen
    {
        public static readonly JoinScreen Instance = new JoinScreen();
        string host = "", port = CoopEntryModel.DefaultPort.ToString(), error = "";
        GameObject friendRow, hostRow, portRow;
        Button connect;
        Text friendValue, hostValue, portValue, errorText;
        readonly List<KeyValuePair<string, string>> friends = new List<KeyValuePair<string, string>>();     // address, name
        float nextLook;
        // Panel width from the Settings value rows at 1080p (no form-width token).
        const float PanelW = 760f, RowH = 84f;

        protected override void Build()
        {
            TitleText.text = "JOIN SESSION";
            SubText.text = "Pick a Steam friend who is hosting, or type their friend code or address.";
            var panel = Kit.Child("Form", Body);
            Kit.Fill(panel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-PanelW / 2, -520), new Vector2(PanelW / 2, -40));
            var frame = Kit.Child("Frame", panel.transform);
            Kit.Fill(frame, Vector2.zero, Vector2.one, new Vector2(-KitHousing.Pad, -KitHousing.Pad), new Vector2(KitHousing.Pad, KitHousing.Pad));
            KitHousing.Round(frame);
            friendRow = Row(panel.transform, "STEAM FRIEND", 0, out friendValue, PickFriend);
            hostRow = Row(panel.transform, "CODE OR ADDRESS", 1, out hostValue, () => RenameBox.Show("CODE OR ADDRESS", host, v => { host = v.Trim(); error = ""; Refresh(); }, 15));
            portRow = Row(panel.transform, "PORT", 2, out portValue, () => RenameBox.Show("PORT", port, v => { port = v.Trim(); error = ""; Refresh(); }, 5));
            var hint = Kit.Label(panel.transform, "The host's code and address show on their screen after they choose Host Session. You must be Steam friends to join over the internet.", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -3 * (RowH + Tokens.Metrics.CardGap) - 60), new Vector2(0, -3 * (RowH + Tokens.Metrics.CardGap)));
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            errorText = Kit.Label(panel.transform, "", TS.Body, FontStyle.Bold, Theme.Danger, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(4, -3 * (RowH + Tokens.Metrics.CardGap) - 130), new Vector2(0, -3 * (RowH + Tokens.Metrics.CardGap) - 70));
            errorText.horizontalOverflow = HorizontalWrapMode.Wrap;
            connect = Kit.Button(ActionRow, "CONNECT", Kit.Style.Primary, Connect, 240);
        }

        GameObject Row(Transform parent, string label, int i, out Text value, Action edit)
        {
            var go = Kit.Child("RF Join " + label, parent);
            float top = -i * (RowH + Tokens.Metrics.CardGap);
            Kit.Fill(go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, top - RowH), new Vector2(0, top));
            var b = Kit.MakeCard(go, Theme.Interactive);
            b.onClick.AddListener(() => edit());
            Kit.Label(go.transform, label, TS.SectionLabel, FontStyle.Bold, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(0.4f, 1), new Vector2(24, 0), Vector2.zero);
            value = Kit.Label(go.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleRight, new Vector2(0.4f, 0), Vector2.one, Vector2.zero, new Vector2(-24, 0));
            return go;
        }

        public override void OnShown()
        {
            // The last address this copy joined (RavenM remembers it), split into address + port.
            if (host.Length == 0) { string h, p; CoopEntryModel.Split(CoopBridge.LastAddress, out h, out p); if (h != "127.0.0.1") host = h; port = p; }
            error = "";
            Look();
            MenuNav.RequestFocus(friends.Count > 0 || host.Length == 0 ? friendRow : connect.gameObject);
        }

        // Steam friends who host now; a friend can start hosting while this screen is open.
        void Look()
        {
            nextLook = Time.unscaledTime + 1f;
            friends.Clear();
            foreach (var e in CoopBridge.FriendsHosting) { string a, n; if (CoopEntryModel.Friend(e, out a, out n)) friends.Add(new KeyValuePair<string, string>(a, n)); }
            Refresh();
        }
        public override void Tick() { if (friendValue != null && Time.unscaledTime >= nextLook) Look(); }

        void PickFriend()
        {
            Look();
            if (friends.Count == 0) { error = "No Steam friend is hosting yet. Ask them to choose Host Session, or type their friend code."; Refresh(); return; }
            if (friends.Count == 1) { Join(friends[0].Key); return; }
            var items = new List<KeyValuePair<string, Action>>();
            foreach (var f in friends) { var address = f.Key; items.Add(new KeyValuePair<string, Action>(f.Value, () => Join(address))); }
            ActionMenu.Show("Join which friend?", items);
        }

        void Join(string address)
        {
            if (!CoopBridge.Join(address)) { error = "A co-op session is already running. Leave it first."; Refresh(); return; }
            SessionScreen.Instance.Open();
        }

        void Refresh()
        {
            friendValue.text = CoopEntryModel.FriendsLine(friends.ConvertAll(f => f.Value).ToArray());
            friendValue.color = friends.Count > 0 ? Theme.TextPrimary : Theme.TextSecondary;
            hostValue.text = host.Length > 0 ? host : "Not set";
            hostValue.color = host.Length > 0 ? Theme.TextPrimary : Theme.TextSecondary;
            portValue.text = CoopEntryModel.IsCode(host) ? "Not needed" : port;
            errorText.text = error;
        }

        void Connect()
        {
            var e = CoopEntryModel.Check(host, port);
            if (e != null) { error = e; Refresh(); MenuNav.RequestFocus(CoopEntryModel.CheckHost(host) != null ? hostRow : portRow); return; }
            Join(CoopEntryModel.Combine(host, port));
        }

        // Menu connects from anywhere on the form; on the friend row it joins the friend.
        public override bool OnPrimary() { if (MenuNav.CurrentFocus == friendRow) PickFriend(); else Connect(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", focus == friendRow ? "Join" : focus == hostRow || focus == portRow ? "Edit" : "Select"));
            p.Add(new KeyValuePair<string, string>("Start", "Connect"));
            p.Add(new KeyValuePair<string, string>("B", "Back"));
        }
    }

    // ================= session status: hosting / connecting / connected / failure =================
    // Becomes the Co-op tab's roster in COOP-02a; for now the one place that shows the live session.
    internal class SessionScreen : KitScreen
    {
        public static readonly SessionScreen Instance = new SessionScreen();
        Text title, line, detail, peer;
        readonly Image[] dots = new Image[3];
        Button setup, leave, retry, download, rejoin;
        string sig = "";
        bool leaving;
        CoopStatusView view;
        const float PanelW = 900f;   // status panel width at 1080p (no token)

        protected override void Build()
        {
            TitleText.text = "CO-OP SESSION";
            SubText.text = "Two players, over the internet or on your own network.";
            var panel = Kit.Child("Status", Body);
            Kit.Fill(panel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-PanelW / 2, -560), new Vector2(PanelW / 2, -40));   // tall enough for six mod lines (COOP-02b)
            KitHousing.Round(panel);
            title = Kit.Label(panel.transform, "", TS.Display, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -90), new Vector2(-40, -32));
            for (int i = 0; i < 3; i++)
            {
                var d = Kit.Child("Dot", panel.transform);
                Kit.Fill(d, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-136 + i * 32, -72), new Vector2(-120 + i * 32, -56));
                dots[i] = d.AddComponent<Image>(); dots[i].sprite = Kit.DotSprite(); dots[i].color = Theme.Accent; dots[i].raycastTarget = false;
            }
            line = Kit.Label(panel.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -150), new Vector2(-40, -110));
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            detail = Kit.Label(panel.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -460), new Vector2(-40, -160));
            detail.horizontalOverflow = HorizontalWrapMode.Wrap; detail.lineSpacing = 1.2f;
            peer = Kit.Label(panel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0), new Vector2(40, 24), new Vector2(-40, 64));
            retry = Kit.Button(ActionRow, "TRY AGAIN", Kit.Style.Primary, () => Close(), 220);
            // COOP-02b: the guest's own choice to fetch the host's mods (never automatic), then join again.
            download = Kit.Button(ActionRow, "DOWNLOAD", Kit.Style.Primary, () => { CoopBridge.ContentDownload(); sig = ""; }, 280);
            rejoin = Kit.Button(ActionRow, "JOIN AGAIN", Kit.Style.Primary, () => { leaving = false; CoopBridge.Join(CoopBridge.LastAddress); sig = ""; }, 240);
            leave = Kit.Button(ActionRow, "LEAVE", Kit.Style.Secondary, AskLeave, 240);
            setup = Kit.Button(ActionRow, "SET UP MATCH", Kit.Style.Primary, CoopEntry.OpenLobby, 260);
        }

        public override void OnShown() { leaving = false; sig = ""; Tick(); }

        public override void Tick()
        {
            if (title == null) return;
            var phase = CoopBridge.Phase;
            // A Cancel/Leave we asked for: once the session is fully off, go back to where the player came from.
            if (leaving && phase == "Off") { leaving = false; Close(); return; }
            // COOP-02a: once in the lobby, the session lives on the hub's CO-OP tab.
            if (!leaving && CoopEntry.InLobby && Kit.Top == this) { CoopEntry.OpenLobby(); return; }
            view = CoopEntryModel.Status(phase, CoopBridge.Role, CoopBridge.Peers, CoopBridge.PeerName, CoopBridge.LastError, CoopBridge.LastAddress,
                CoopEntryModel.FirstLan(CoopBridge.LanAddresses), CoopBridge.Port, CoopBridge.SteamCode);
            // COOP-02b: refused for content: list the mods and offer the download / join again.
            bool content = phase == "Off" && CoopEntryModel.IsContent(CoopBridge.LastError);
            bool dl = content && CoopBridge.ContentDownloading, done = content && !dl && CoopBridge.ContentFinished;
            int fixable = content ? CoopBridge.ContentFixable : 0;
            if (content)
            {
                view.Title = dl ? "DOWNLOADING" : done ? "MODS READY" : "MODS DON'T MATCH";
                view.Busy = dl;
                var list = CoopEntryModel.IssueList(CoopBridge.ContentIssues, 6);
                if (dl) { view.Line = "Downloading the host's mods from the Workshop."; view.Detail = CoopBridge.ContentStatus + (list.Length > 0 ? "\n\n" + list : ""); }
                else if (done && CoopBridge.ContentNeedsRestart) { view.Line = "Mods updated. Restart the game so they load, then join again."; view.Detail = ""; }
                else if (done) { view.Line = "Mods downloaded. You can join again."; view.Detail = ""; }
                else
                {
                    view.Detail = list + (fixable == 0 ? "\n\nThe host needs to update these mods before you can join." : "\n\nDownloading subscribes you to these Workshop items.");
                }
            }
            title.text = view.Title; line.text = view.Line; detail.text = view.Detail;
            int rtt = CoopBridge.RoundTripMs;
            peer.text = view.InSession && CoopBridge.Peers > 0 && CoopBridge.PeerName.Length > 0
                ? (CoopBridge.Role == "Host" ? "Guest: " : "Host: ") + CoopBridge.PeerName + (rtt >= 0 ? "   ·   ping " + rtt + " ms" : "") : "";
            float t = Time.unscaledTime;
            for (int i = 0; i < 3; i++)
            {
                dots[i].enabled = view.Busy;
                dots[i].color = Theme.Alpha(Theme.Accent, 0.3f + 0.7f * Mathf.Clamp01(Mathf.Sin((t * 4f) - i * 0.9f)));
            }
            // Buttons only change with the state (not every frame), so focus isn't thrown around.
            var s = view.Title + view.Failed + view.InSession + view.CanContinue + phase + content + dl + done + fixable;
            if (s == sig) return;
            sig = s;
            bool showDownload = content && !dl && !done && fixable > 0;
            bool showRejoin = content && done && !CoopBridge.ContentNeedsRestart;
            download.gameObject.SetActive(showDownload);
            if (showDownload) download.GetComponentInChildren<Text>().text = CoopEntryModel.DownloadLabel(fixable);
            rejoin.gameObject.SetActive(showRejoin);
            retry.gameObject.SetActive(view.Failed && !showDownload && !showRejoin && !dl);
            Kit.Restyle(retry, content ? Kit.Style.Secondary : Kit.Style.Primary);
            setup.gameObject.SetActive(view.CanContinue);
            bool canLeave = phase != "Off" && phase != "Closing";
            leave.gameObject.SetActive(canLeave);
            leave.GetComponentInChildren<Text>().text = phase == "Connecting" ? "CANCEL" : CoopBridge.Role == "Host" ? "CLOSE SESSION" : "LEAVE SESSION";
            var f = MenuNav.CurrentFocus;
            if (f == null || !f.activeInHierarchy || !f.transform.IsChildOf(Root.transform))
                MenuNav.RequestFocus(showDownload ? download.gameObject : showRejoin ? rejoin.gameObject : view.Failed && retry.gameObject.activeSelf ? retry.gameObject : view.CanContinue ? setup.gameObject : canLeave ? leave.gameObject : null);
            UpdatePrompts();
        }

        void AskLeave()
        {
            var phase = CoopBridge.Phase;
            if (phase == "Off") { Close(); return; }
            if (phase == "Connecting") { leaving = true; CoopBridge.Leave(); return; }
            bool host = CoopBridge.Role == "Host";
            ActionMenu.Show(host ? "Close the co-op session?" : "Leave the co-op session?", host ? (CoopBridge.Peers > 0 ? CoopBridge.PeerName + " goes back to their menu." : null) : null,
                new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Cancel", null),
                    new KeyValuePair<string, Action>(host ? "Close session" : "Leave session", () => { leaving = true; CoopBridge.Leave(); }),
                });
        }

        // B: a failure or a finished session just goes back; a live one asks first.
        public override bool OnBack()
        {
            if (CoopBridge.Phase == "Off") Close(); else AskLeave();
            return true;
        }

        public override bool OnPrimary() { if (view.CanContinue) CoopEntry.OpenLobby(); return true; }

        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus)
        {
            p.Add(new KeyValuePair<string, string>("A", "Select"));
            if (view.CanContinue) p.Add(new KeyValuePair<string, string>("Start", "Set up match"));
            var phase = CoopBridge.Phase;
            p.Add(new KeyValuePair<string, string>("B", phase == "Off" ? "Back" : phase == "Connecting" ? "Cancel" : CoopBridge.Role == "Host" ? "Close session" : "Leave"));
        }
    }
}
