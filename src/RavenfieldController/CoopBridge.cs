// COOP-01a (Milestone 03, Nick 10 Dec decision 1): Reloaded owns the co-op UI, RavenM owns networking. This finds
// RavenM's co-op API (RavenM.Coop.CoopApi) by reflection, so Reloaded has no compile-time dependency on RavenM and
// works unchanged when it isn't installed (Present = false, every call a no-op). Plain types only.
using System;
using System.Reflection;

namespace RavenfieldController
{
    public static class CoopBridge
    {
        public const int MinApi = 1;
        static bool looked; static Type api; static int version;
        static PropertyInfo pAvailable, pPhase, pRole, pPeers, pError, pPeer, pRtt, pAddress, pPort, pLan, pLocalReady, pPeerReady, pLocalName, pSteamCode, pFriends;
        static MethodInfo mHost, mJoin, mLeave, mSetReady, mAvatar, mContentDownload, mSetMatch, mWithout;
        static PropertyInfo pIssues, pFixable, pDownloading, pFinished, pRestart, pContentStatus, pMatch, pEditing, pPeerLoad, pBarrier, pHumans, pGate, pInsReady, pPeerInsReady, pInserted;
        static MethodInfo mInsertNow, mSetInsReady, mSetCallsign;
        static PropertyInfo pGuestSquad, pPeerCallsign;
        static MethodInfo mSetOwn, mPeerValue, mSetShared, mSharedValue, mVehicleId, mVehicleById;   // API v13 (SO-03)

        // RavenM with a co-op API this build understands is loaded.
        public static bool Present { get { Find(); return api != null; } }
        public static int Version { get { Find(); return version; } }

        static void Find()
        {
            if (looked) return;
            looked = true;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("RavenM.Coop.CoopApi", false);
                    if (t == null) continue;
                    var f = t.GetField("ApiVersion", BindingFlags.Public | BindingFlags.Static);
                    int v = f != null ? Convert.ToInt32(f.GetValue(null)) : 0;
                    if (v < MinApi) { Plugin.Log.LogWarning("[Coop] RavenM co-op API v" + v + " is older than v" + MinApi + "; co-op UI off"); return; }
                    const BindingFlags S = BindingFlags.Public | BindingFlags.Static;
                    pAvailable = t.GetProperty("Available", S); pPhase = t.GetProperty("Phase", S); pRole = t.GetProperty("Role", S);
                    pPeers = t.GetProperty("Peers", S); pError = t.GetProperty("LastError", S); pPeer = t.GetProperty("PeerName", S);
                    pRtt = t.GetProperty("RoundTripMs", S); pAddress = t.GetProperty("LastAddress", S);
                    pPort = t.GetProperty("Port", S); pLan = t.GetProperty("LanAddresses", S);   // LanAddresses: API v2
                    pSteamCode = t.GetProperty("SteamCode", S); pFriends = t.GetProperty("FriendsHosting", S);   // API v14: internet co-op through Steam
                    pLocalReady = t.GetProperty("LocalReady", S); pPeerReady = t.GetProperty("PeerReady", S); pLocalName = t.GetProperty("LocalName", S); mSetReady = t.GetMethod("SetReady", S);   // API v3
                    mAvatar = t.GetMethod("AvatarRgba", S);   // API v5
                    pIssues = t.GetProperty("ContentIssues", S); pFixable = t.GetProperty("ContentFixable", S); pDownloading = t.GetProperty("ContentDownloading", S);   // API v6
                    pFinished = t.GetProperty("ContentFinished", S); pRestart = t.GetProperty("ContentNeedsRestart", S); pContentStatus = t.GetProperty("ContentStatus", S);
                    mContentDownload = t.GetMethod("ContentDownload", S);
                    pHumans = t.GetProperty("HumanActors", S);   // API v9
                    pPeerLoad = t.GetProperty("PeerLoad", S); pBarrier = t.GetProperty("LoadBarrier", S); mWithout = t.GetMethod("StartWithoutPeer", S);   // API v8
                    pGate = t.GetProperty("InsertGate", S); pInsReady = t.GetProperty("InsertReady", S); pPeerInsReady = t.GetProperty("PeerInsertReady", S);   // API v10
                    pInserted = t.GetProperty("Inserted", S); mInsertNow = t.GetMethod("InsertNow", S); mSetInsReady = t.GetMethod("SetInsertReady", S);
                    pGuestSquad = t.GetProperty("GuestSquad", S); pPeerCallsign = t.GetProperty("PeerCallsign", S); mSetCallsign = t.GetMethod("SetCallsign", S);   // API v11
                    mSetOwn = t.GetMethod("SetOwnValue", S); mPeerValue = t.GetMethod("PeerValue", S); mSetShared = t.GetMethod("SetSharedValue", S);   // API v13
                    mSharedValue = t.GetMethod("SharedValue", S); mVehicleId = t.GetMethod("VehicleId", S); mVehicleById = t.GetMethod("VehicleById", S);
                    mSetMatch = t.GetMethod("SetMatchInfo", S); pMatch = t.GetProperty("MatchInfo", S); pEditing = t.GetProperty("HostEditing", S);   // API v7
                    mHost = t.GetMethod("Host", S); mJoin = t.GetMethod("Join", S); mLeave = t.GetMethod("Leave", S);
                    if (pPhase == null || mHost == null || mJoin == null || mLeave == null) { Plugin.Log.LogWarning("[Coop] RavenM co-op API v" + v + " is missing members; co-op UI off"); return; }
                    api = t; version = v;
                    // Nick 11 Dec: Reloaded draws all co-op UI; RavenM's own menu panels and chat stay hidden (API v4).
                    var hide = t.GetProperty("HideRavenMUi", S);
                    if (hide != null && hide.CanWrite) hide.SetValue(null, true, null);
                    // COOP-04b (Nick 11 Dec): coordinated Spec Ops insertion, READY + 15 s countdown (API v10).
                    var coord = t.GetProperty("CoordinatedInsert", S);
                    if (coord != null && coord.CanWrite) coord.SetValue(null, true, null);
                    // Nick 11 Dec: squad radioman relays between the two players' squads (API v12; words in RadioScript.Relay).
                    var relays = t.GetProperty("RadioRelays", S);
                    if (relays != null && relays.CanWrite) relays.SetValue(null, true, null);
                    Plugin.Log.LogInfo("[Coop] RavenM co-op API v" + v + " found");
                    return;
                }
                Plugin.Log.LogInfo("[Coop] RavenM not installed: co-op UI off");
            }
            catch (Exception e) { api = null; Plugin.Log.LogWarning("[Coop] API lookup failed: " + e.Message); }
        }

        static object Get(PropertyInfo p) { if (!Present || p == null) return null; try { return p.GetValue(null, null); } catch { return null; } }
        static bool Call(MethodInfo m, params object[] args) { if (!Present || m == null) return false; try { return (bool)m.Invoke(null, args); } catch (Exception e) { Plugin.Log.LogWarning("[Coop] " + m.Name + " failed: " + e.Message); return false; } }

        public static bool Available { get { var v = Get(pAvailable); return v is bool && (bool)v; } }
        public static string Phase { get { return (Get(pPhase) as string) ?? "Off"; } }
        public static string Role { get { return (Get(pRole) as string) ?? "None"; } }
        public static int Peers { get { var v = Get(pPeers); return v is int ? (int)v : 0; } }
        public static string LastError { get { return (Get(pError) as string) ?? ""; } }
        public static string PeerName { get { return (Get(pPeer) as string) ?? ""; } }
        public static int RoundTripMs { get { var v = Get(pRtt); return v is int ? (int)v : -1; } }
        public static string LastAddress { get { return (Get(pAddress) as string) ?? ""; } }
        public static int Port { get { var v = Get(pPort); return v is int && (int)v > 0 ? (int)v : CoopEntryModel.DefaultPort; } }
        public static string LanAddresses { get { return (Get(pLan) as string) ?? ""; } }
        // API v14: this host's Steam friend code ("" = not reachable through Steam); Steam friends who host now ("address|name").
        public static string SteamCode { get { return (Get(pSteamCode) as string) ?? ""; } }
        public static string[] FriendsHosting { get { return (Get(pFriends) as string[]) ?? new string[0]; } }
        public static bool Active { get { return Phase != "Off"; } }
        public static bool LocalReady { get { var v = Get(pLocalReady); return v is bool && (bool)v; } }
        public static bool PeerReady { get { var v = Get(pPeerReady); return v is bool && (bool)v; } }
        public static string LocalName { get { return (Get(pLocalName) as string) ?? ""; } }
        public static bool SetReady(bool ready) { return Call(mSetReady, ready); }
        // COOP-03 (API v7): the host publishes its next match (CoopMatchInfo text) and whether it is on the settings tabs.
        public static bool SetMatchInfo(string info, bool editing) { return Call(mSetMatch, info ?? "", editing); }
        // COOP-04a (API v8): the loading barrier before the first deploy. PeerLoad: None, Loading, Ready.
        // API v9: the other human players' actors in this match (never AI, never the local player).
        public static Actor[] HumanActors { get { return (Get(pHumans) as Actor[]) ?? new Actor[0]; } }
        public static string PeerLoad { get { return (Get(pPeerLoad) as string) ?? "None"; } }
        public static bool LoadBarrier { get { var v = Get(pBarrier); return v is bool && (bool)v; } }
        public static bool StartWithoutPeer() { return Call(mWithout); }
        // COOP-04b (API v10): co-op Spec Ops insertion. InsertGate = this player's first deploy is READY, not a deploy.
        static bool B(PropertyInfo p) { var v = Get(p); return v is bool && (bool)v; }
        public static bool InsertGate { get { return B(pGate); } }
        public static bool InsertReady { get { return B(pInsReady); } }
        public static bool PeerInsertReady { get { return B(pPeerInsReady); } }
        public static bool Inserted { get { return B(pInserted); } }
        public static bool InsertNow() { return Call(mInsertNow); }
        // COOP-04c (API v11): the AI the guest leads, and the other player's Spec Ops callsign.
        public static Actor[] GuestSquad { get { return (Get(pGuestSquad) as Actor[]) ?? new Actor[0]; } }
        public static string PeerCallsign { get { return (Get(pPeerCallsign) as string) ?? ""; } }
        public static void SetCallsign(string cs) { if (!Present || mSetCallsign == null) return; try { mSetCallsign.Invoke(null, new object[] { cs ?? "" }); } catch { } }
        public static void SetInsertReady(bool ready) { if (!Present || mSetInsReady == null) return; try { mSetInsReady.Invoke(null, new object[] { ready }); } catch (Exception e) { Plugin.Log.LogWarning("[Coop] SetInsertReady failed: " + e.Message); } }
        public static string MatchInfo { get { return (Get(pMatch) as string) ?? ""; } }
        public static bool HostEditing { get { var v = Get(pEditing); return v is bool && (bool)v; } }
        public static bool IsHost => Role == "Host";

        // COOP-02b content check (RavenM Gate F).
        public static string[] ContentIssues { get { return (Get(pIssues) as string[]) ?? new string[0]; } }
        public static int ContentFixable { get { var v = Get(pFixable); return v is int ? (int)v : 0; } }
        public static bool ContentDownloading { get { var v = Get(pDownloading); return v is bool && (bool)v; } }
        public static bool ContentFinished { get { var v = Get(pFinished); return v is bool && (bool)v; } }
        public static bool ContentNeedsRestart { get { var v = Get(pRestart); return v is bool && (bool)v; } }
        public static string ContentStatus { get { return (Get(pContentStatus) as string) ?? ""; } }
        public static bool ContentDownload() { return Call(mContentDownload); }

        // Steam avatar of this account (peer = false) or the other player, as a texture; null until Steam has it.
        // Cached per player name, so the lobby can ask every second without rebuilding textures.
        static readonly UnityEngine.Texture2D[] avatars = new UnityEngine.Texture2D[2];
        static readonly string[] avatarFor = new string[2];
        public static UnityEngine.Texture2D Avatar(bool peer)
        {
            int k = peer ? 1 : 0;
            string who = peer ? PeerName : LocalName;
            if (avatarFor[k] == who && avatars[k] != null) return avatars[k];
            if (mAvatar == null || string.IsNullOrEmpty(who)) return null;
            byte[] rgba = null;
            try { rgba = mAvatar.Invoke(null, new object[] { peer }) as byte[]; } catch { }
            if (rgba == null) return null;
            int size = (int)Math.Sqrt(rgba.Length / 4);
            if (size <= 0 || size * size * 4 != rgba.Length) return null;
            // Steam gives the top row first; Unity textures start at the bottom.
            var flipped = new byte[rgba.Length]; int row = size * 4;
            for (int y = 0; y < size; y++) Buffer.BlockCopy(rgba, y * row, flipped, (size - 1 - y) * row, row);
            var tex = avatars[k] ?? new UnityEngine.Texture2D(size, size, UnityEngine.TextureFormat.RGBA32, false);
            if (tex.width != size) tex.Resize(size, size);
            tex.LoadRawTextureData(flipped); tex.Apply();
            avatars[k] = tex; avatarFor[k] = who;
            return tex;
        }
        // Why START can't launch now (null = go ahead).
        public static string LaunchBlock => !Present ? null : CoopEntryModel.LaunchBlock(Phase, Role, Peers, PeerReady, PeerName);

        // API v13 (SO-03 vehicle drops): Reloaded's own key/value mailbox ("rl_" keys). Own = this player's member data
        // (the other player reads it as PeerValue); Shared = lobby data, written by the host, read by everyone.
        public static bool HasMailbox { get { return Present && mSetOwn != null && mPeerValue != null && mSetShared != null && mSharedValue != null && mVehicleById != null; } }
        static string Str(MethodInfo m, params object[] args) { if (!Present || m == null) return ""; try { return (m.Invoke(null, args) as string) ?? ""; } catch { return ""; } }
        public static bool SetOwnValue(string key, string value) { return Call(mSetOwn, key, value ?? ""); }
        public static string PeerValue(string key) { return Str(mPeerValue, key); }
        public static bool SetSharedValue(string key, string value) { return Call(mSetShared, key, value ?? ""); }
        public static string SharedValue(string key) { return Str(mSharedValue, key); }
        public static int VehicleId(Vehicle v) { if (!Present || mVehicleId == null || v == null) return -1; try { return (int)mVehicleId.Invoke(null, new object[] { v }); } catch { return -1; } }
        public static Vehicle VehicleById(int id) { if (!Present || mVehicleById == null) return null; try { return mVehicleById.Invoke(null, new object[] { id }) as Vehicle; } catch { return null; } }

        public static bool Host() { return Call(mHost); }
        public static bool Join(string address) { return Call(mJoin, address); }
        public static bool Leave() { return Call(mLeave); }

        // Logs phase changes as Reloaded sees them.
        static string lastPhase = "Off";
        static float lobbyPendingUntil;
        public static void Tick()
        {
            if (!Present) return;
            var p = Phase;
            LobbyScreen.HostPublish();   // COOP-03: the host's next match reaches the guest from any hub tab
            // A co-op match the host ended (pause End match, AAR menu) lands on the main menu; the session is still
            // up, so bring the host back to the hub: the tab the AAR asked for (Edit settings), else LOBBY.
            if (lobbyPendingUntil > 0f)
            {
                if (p != "Lobby" || UnityEngine.Time.unscaledTime > lobbyPendingUntil) lobbyPendingUntil = 0f;
                else if (MainMenu.instance != null && GameManager.IsInMainMenu() && !Loading.Covering && !Kit.AnyOpen)
                {
                    lobbyPendingUntil = 0f;
                    Plugin.Log.LogInfo("[Coop] host back from the match: hub");
                    Frontend.OpenHub(MatchScreen.ReopenTab ?? LobbyScreen.Instance, MatchScreen.PendingMap);
                }
            }
            if (p == lastPhase) return;
            if (p == "Lobby" && lastPhase == "Returning" && IsHost) lobbyPendingUntil = UnityEngine.Time.unscaledTime + 15f;
            Plugin.Log.LogInfo("[Coop] phase " + lastPhase + " -> " + p + " (" + Role + (Peers > 0 ? ", peer " + PeerName : "") + (LastError.Length > 0 ? ", " + LastError : "") + ")");
            // COOP-01b: a session that ends with an error while the session screen isn't showing still tells the player.
            if (p == "Off" && lastPhase != "Off" && lastPhase != "Closing" && LastError.Length > 0 && !SessionScreen.Instance.IsOpen && !CoopEntryModel.IsContent(LastError))
            {
                string head, advice; CoopEntryModel.Explain(LastError, Port, out head, out advice);
                Toast.Show("Co-op: " + head, 5f);
            }
            // The hub drops its CO-OP tab when the session ends while MATCH or ARMIES is showing.
            if ((p == "Off") != (lastPhase == "Off"))
            {
                var top = Kit.Top;
                if (top == MatchScreen.Instance || top == ArmiesScreen.Instance) MatchScreen.BuildHubTabs(top.TabRow, top);
            }
            lastPhase = p;
        }
    }
}
