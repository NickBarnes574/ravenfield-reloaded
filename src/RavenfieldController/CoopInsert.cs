// COOP-04b (Milestone 03): coordinated Spec Ops insertion (Nick 11 Dec, plan decision 3). RavenM holds each player's
// first deploy as READY until the host's one insert event (CoopApi v10); this drives the host's 15 s countdown and the
// "Insert now / Keep waiting" question. The players panel is CoopLoad's (insert mode). Rules in CoopInsertModel.cs.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal static class CoopInsert
    {
        static readonly CoopLoadWait wait = new CoopLoadWait();
        static bool asked;

        // Co-op Spec Ops before this player's first deploy (and the loading barrier is past).
        public static bool Active { get { return CoopBridge.Present && CoopBridge.Active && CoopBridge.InsertGate && !CoopBridge.LoadBarrier; } }

        public static CoopInsertFacts Facts()
        {
            string load = CoopBridge.PeerLoad;
            return new CoopInsertFacts
            {
                Host = CoopBridge.IsHost, LocalReady = CoopBridge.InsertReady, PeerPresent = load != "None",
                PeerReady = CoopBridge.PeerInsertReady, PeerLoading = load == "Loading", Inserted = CoopBridge.Inserted,
                PeerName = CoopBridge.PeerName,
            };
        }

        public static int Remaining { get { return wait.Remaining(Time.unscaledTime); } }

        public static void Tick()
        {
            bool active = false; CoopInsertFacts f = default(CoopInsertFacts);
            try { active = Active; if (active) f = Facts(); } catch { active = false; }
            bool counting = active && CoopInsertModel.CountingDown(f);
            bool questionOpen = asked && ActionMenu.Instance.IsOpen;
            if (!questionOpen) asked = false;
            if (wait.Step(counting, f.Host, questionOpen || (Kit.AnyOpen && !asked), Time.unscaledTime)) Ask(f);
            if (!counting && asked) { asked = false; if (ActionMenu.Instance.IsOpen) ActionMenu.Instance.Close(); }   // the guest readied meanwhile
        }

        static void Ask(CoopInsertFacts f)
        {
            asked = true;
            Plugin.Log.LogInfo("[Coop] guest not ready after " + CoopLoadWait.Wait + " s: asking the host");
            ActionMenu.Show(CoopInsertModel.AskTitle(f), CoopInsertModel.AskText, new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>(CoopInsertModel.KeepWaiting, null),
                new KeyValuePair<string, Action>(CoopInsertModel.InsertNow, () => CoopBridge.InsertNow()),
            });
        }
    }
}
