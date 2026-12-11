// COOP-04a (Milestone 03): the co-op loading barrier on the deploy screen. RavenM holds each player's first deploy
// until the other player's level has loaded; this panel says who is still loading and, for the host, asks after 15 s
// whether to start without the guest (Nick 11 Dec). Rules in CoopLoadModel.cs; state from RavenM (CoopApi v8).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class CoopLoad
    {
        static GameObject root, panel;
        static Text heading, meName, meState, peerName, peerState, hint;
        static readonly CoopLoadWait wait = new CoopLoadWait();
        static bool asked;   // our question is the ActionMenu on top

        // Panel size in reference pixels (1080 high); placed above the deploy button, which sits 20 px up at the right.
        const float W = 440f, H = 212f, RowH = 44f;

        public static bool Blocking { get { return CoopBridge.Active && CoopBridge.LoadBarrier; } }

        public static void Tick()
        {
            if (!CoopBridge.Present) return;
            bool barrier = false;
            try { barrier = CoopBridge.Active && CoopBridge.LoadBarrier; } catch { }
            bool host = CoopBridge.IsHost;
            bool questionOpen = asked && ActionMenu.Instance.IsOpen;
            if (!questionOpen) asked = false;
            if (wait.Step(barrier, host, questionOpen || (Kit.AnyOpen && !asked), Time.unscaledTime)) Ask();
            if (!barrier && asked) { asked = false; if (ActionMenu.Instance.IsOpen) ActionMenu.Instance.Close(); }   // the guest made it in meanwhile

            // COOP-04b: the same panel shows insertion readiness in co-op Spec Ops once nobody is loading.
            bool insert = false;
            try { insert = !barrier && CoopInsert.Active; } catch { }
            bool show = (barrier || insert) && LoadoutUi.IsOpen() && !Loading.Covering;
            if (!show) { if (root != null && root.activeSelf) root.SetActive(false); return; }
            if (root == null) Build();
            if (!root.activeSelf) root.SetActive(true);
            if (insert) { ShowInsert(); return; }
            meState.color = Theme.Success; peerState.color = Theme.TextSecondary;
            string other = CoopBridge.PeerName;
            heading.text = CoopLoadWait.Heading(host, other);
            meName.text = (string.IsNullOrEmpty(CoopBridge.LocalName) ? "You" : CoopBridge.LocalName) + (host ? " · host" : " · guest");
            meState.text = "READY";
            peerName.text = (string.IsNullOrEmpty(other) ? (host ? "Guest" : "Host") : other) + (host ? " · guest" : " · host");
            peerState.text = CoopLoadWait.PeerStatus(CoopBridge.PeerLoad, wait.Seconds(Time.unscaledTime));
            hint.text = CoopLoadWait.Hint(host);
        }

        static void ShowInsert()
        {
            var f = CoopInsert.Facts();
            bool host = f.Host;
            string other = f.PeerName;
            heading.text = CoopInsertModel.Heading(f, CoopInsert.Remaining);
            meName.text = (string.IsNullOrEmpty(CoopBridge.LocalName) ? "You" : CoopBridge.LocalName) + (host ? " · host" : " · guest");
            meState.text = CoopInsertModel.LocalStatus(f);
            meState.color = f.LocalReady ? Theme.Success : Theme.TextSecondary;
            peerName.text = (string.IsNullOrEmpty(other) ? (host ? "Guest" : "Host") : other) + (host ? " · guest" : " · host");
            peerState.text = CoopInsertModel.PeerStatus(f);
            peerState.color = peerState.text == "READY" || peerState.text == "INSERTED" ? Theme.Success : Theme.TextSecondary;
            hint.text = CoopInsertModel.Hint(f);
        }

        static void Ask()
        {
            string other = CoopBridge.PeerName;
            asked = true;
            Plugin.Log.LogInfo("[Coop] guest still loading after " + wait.Seconds(Time.unscaledTime) + " s: asking the host");
            ActionMenu.Show(CoopLoadWait.AskTitle(other), CoopLoadWait.AskText, new List<KeyValuePair<string, Action>>
            {
                new KeyValuePair<string, Action>("Keep waiting", null),
                new KeyValuePair<string, Action>(CoopLoadWait.StartWithout(other), () => CoopBridge.StartWithoutPeer()),
            });
        }

        static void Build()
        {
            // Under Kit screens (ActionMenu sorts from 22 up), over the deploy screen.
            root = Kit.MakeCanvas("RF Coop Loading", 18);
            root.GetComponent<GraphicRaycaster>().enabled = false;   // information only
            panel = Kit.Child("Panel", root.transform);
            Kit.Fill(panel, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-SpawnModel.Margin - W, 20 + Tokens.Metrics.PrimaryButtonHeight + 16), new Vector2(-SpawnModel.Margin, 20 + Tokens.Metrics.PrimaryButtonHeight + 16 + H));
            Kit.Img(panel, Theme.Surface, true);
            heading = Kit.Label(panel.transform, "", TS.ItemTitle, FontStyle.Bold, Theme.TextPrimary, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -52), new Vector2(-20, -12));
            Row(0, out meName, out meState);
            Row(1, out peerName, out peerState);
            hint = Kit.Label(panel.transform, "", TS.Secondary, FontStyle.Normal, Theme.TextSecondary, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(1, 0), new Vector2(20, 10), new Vector2(-20, 46));
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            root.SetActive(false);
        }

        static void Row(int i, out Text name, out Text state)
        {
            var go = Kit.Child("Player " + i, panel.transform);
            float top = -60 - i * (RowH + 6);
            Kit.Fill(go, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, top - RowH), new Vector2(-12, top));
            Kit.Img(go, Theme.Interactive, true);
            name = Kit.Label(go.transform, "", TS.Body, FontStyle.Normal, Theme.TextPrimary, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(14, 0), new Vector2(-150, 0));
            state = Kit.Label(go.transform, "", TS.SmallStatus, FontStyle.Bold, i == 0 ? Theme.Success : Theme.TextSecondary, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(-14, 0));
        }
    }
}
