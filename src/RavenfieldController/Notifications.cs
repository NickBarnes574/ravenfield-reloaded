// The notification box: every short event message in the game and the menus (controller connected, who you play now,
// squad orders, "No grenades", the game's own overlay text). Icon, title and an optional second line on one panel;
// newer messages push older ones up. This file is the whole look, so a restyle is made in Draw only; wording, icons,
// times and stacking are NoticeModel.cs.
// IMGUI on purpose: the PDA, wheels and drone view are IMGUI and would cover a uGUI box.
using HarmonyLib;
using UnityEngine;

namespace RavenfieldController
{
    internal static class Toast
    {
        static readonly NoticeQueue queue = new NoticeQueue();
        static GUIStyle title, detail;

        public static void Show(string t) { Show(t, 0f); }
        public static void Show(string t, float seconds) { if (!string.IsNullOrEmpty(t)) Show(NoticeModel.Parse(t), seconds); }
        public static void Show(Notice n, float seconds = 0f) 
        {
            queue.Add(n, seconds, Time.unscaledTime, Covered);
            if (MenuNav.MenuMode && (n.Tone == NoticeTone.Warning || n.Tone == NoticeTone.Bad)) UiSounds.Play(UiSound.Refuse);
        }

        public static bool Showing => queue.Items.Exists(i => Time.unscaledTime < i.Until);

        static bool Covered => Loading.Covering || Blackout.Covering || Startup.Showing || IntroVideo.Showing;

        // ================================================================ controllers
        static float connectedAt = -10f;
        public static void Controller(bool connected, string name)
        {
            connectedAt = connected ? Time.unscaledTime : -10f;
            Show(NoticeModel.Controller(connected, name, null), 3f);
        }

        // Profiles: this controller's settings (or the shared ones) are live now. Right after connecting it is one message.
        public static void ControllerSettings(string name, bool shared)
        {
            bool justConnected = Time.unscaledTime - connectedAt < 3f;
            if (justConnected) Show(NoticeModel.Controller(true, shared ? Plugin.Pad.Name : name, !shared), 3f);
            else Show(new Notice { Title = "Controller settings", Detail = shared ? "Shared by all controllers" : NoticeModel.Pretty(name), Icon = IconId.Gamepad2, Key = NoticeModel.ControllerKey }, 2.5f);
        }

        // ================================================================ the box (Plugin.OnGUI, last)
        const float TileSize = 40f, IconPx = 24f, MaxText = 560f, MinWidth = 260f, Rise = 16f;

        static int hiddenFrame = -1;
        public static void HideThisFrame() { hiddenFrame = Time.frameCount; }   // a picture is being taken

        public static void Draw()
        {
            if (Event.current.type != EventType.Repaint || hiddenFrame == Time.frameCount) return;
            float now = Time.unscaledTime; bool covered = Covered;
            queue.Step(now, covered);
            if (covered || queue.Items.Count == 0) return;
            Styles();
            float scale = Screen.height / 1080f;
            var old = GUI.matrix; var oldColor = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, bottom = Screen.height / scale * 0.77f;    // above the prompts, below the crosshair
            float up = 0f;
            for (int k = queue.Items.Count - 1; k >= 0; k--)
            {
                var i = queue.Items[k];
                float there = NoticeQueue.Presence(i, now);
                i.Offset = i.Offset < 0f ? up : Mathf.Lerp(i.Offset, up, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                float h = Box(i.Notice, w / 2f, bottom - i.Offset + Rise * (1f - there), there);
                up += (h + Tokens.Metrics.CardGap) * (now < i.Until - NoticeQueue.OutSeconds ? 1f : there);    // closes the gap as it leaves
            }
            GUI.matrix = old; GUI.color = oldColor;
        }

        // One message with its lower edge at bottom; returns its height.
        static float Box(Notice n, float center, float bottom, float alpha)
        {
            const float pad = Tokens.Space.M;
            var t = new GUIContent(n.Title); var d = new GUIContent(n.Detail);
            bool two = n.Detail.Length > 0;
            float tw = Mathf.Min(MaxText, title.CalcSize(t).x + 2f), dw = two ? Mathf.Min(MaxText, detail.CalcSize(d).x + 2f) : 0f;
            float text = Mathf.Max(MinWidth - TileSize - 3f * pad, Mathf.Max(tw, dw));
            float th = title.CalcHeight(t, text), dh = two ? detail.CalcHeight(d, text) : 0f;
            float height = Mathf.Max(TileSize, th + dh) + 2f * pad, width = TileSize + text + 3.5f * pad;
            float s = Screen.height / 1080f, half = Screen.height / 2f; center = Screen.width / 2f / s + VehicleSightScreen.Beside(center * s - Screen.width / 2f, width / 2f * s, half - bottom * s, half - (bottom - height) * s) / s;      // off the numbers on a pilot's glass
            var r = new Rect(center - width / 2f, bottom - height, width, height);

            GUI.color = Color.white;    // the rounded fills take their alpha from their own color
            ImguiKit.Raised(r, Theme.Background, 0.94f * alpha, Tokens.Metrics.PanelRadius);    // the shared look: light from above, soft shadow
            var tile = new Rect(r.x + pad, r.center.y - TileSize / 2f, TileSize, TileSize);
            ImguiKit.Raised(tile, Theme.Interactive, alpha, Tokens.Metrics.SmallRadius, false);
            var art = Icons.Tex(n.Icon);
            if (art != null)
            {
                GUI.color = Theme.Alpha(ColorOf(n.Tone), alpha);
                GUI.DrawTexture(new Rect(tile.center.x - IconPx / 2f, tile.center.y - IconPx / 2f, IconPx, IconPx), art, ScaleMode.ScaleToFit, true);
            }
            GUI.color = Theme.White(alpha);
            float x = tile.xMax + pad, y = r.center.y - (th + dh) / 2f;
            GUI.Label(new Rect(x, y, text, th), t, title);
            if (two) GUI.Label(new Rect(x, y + th, text, dh), d, detail);
            return height;
        }

        static Color ColorOf(NoticeTone t) => t == NoticeTone.Good ? Theme.Success : t == NoticeTone.Warning ? Theme.Warning : t == NoticeTone.Bad ? Theme.Danger : Theme.TextPrimary;

        static void Styles()
        {
            if (title != null) return;
            title = new GUIStyle(ImguiKit.Label) { fontSize = Tokens.TypeScale.Body, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false, padding = new RectOffset(), margin = new RectOffset() };
            title.normal.textColor = Theme.TextPrimary;
            detail = new GUIStyle(title) { fontSize = Tokens.TypeScale.Secondary, fontStyle = FontStyle.Normal };
            detail.normal.textColor = Theme.TextSecondary;
        }

        internal static class Patches
        {
            // The game's own overlay text (flag captured, reinforcements, waves, Workshop scripts) comes here instead. A postfix,
            // so scripts listening for it still hear it; its text is emptied, which leaves nothing for the game to show.
            [HarmonyPatch(typeof(IngameUI), nameof(IngameUI.ShowOverlayText))]
            [HarmonyPostfix]
            static void GameText(string __0, float __1)
            {
                try
                {
                    var ui = IngameUI.instance;
                    var own = ui != null ? overlayText.GetValue(ui) as UnityEngine.UI.Text : null;
                    if (own == null) return;
                    own.text = "";
                    if (string.IsNullOrEmpty(__0) || __0.Trim().Length == 0 || own.canvas == null || !own.canvas.enabled) return;   // HUD hidden
                    Show(NoticeModel.FromGame(__0), __1);
                }
                catch (System.Exception e) { Plugin.Log.LogWarning("[Notice] game text: " + e.Message); }
            }
            static readonly System.Reflection.FieldInfo overlayText = AccessTools.Field(typeof(IngameUI), "overlayText");
        }
    }
}
