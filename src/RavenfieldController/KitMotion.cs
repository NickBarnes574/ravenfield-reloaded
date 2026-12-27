// Menu motion (approved by Nick 27 Dec 2026; docs/UI_DESIGN_SYSTEM.md 9): the highlighted control rises, presses down when
// used, and its picture grows a little. Off with Interface.MenuAnimations (the raised shadow then just appears).
// Looks only: actions run at once and nothing here waits.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class KitMotion
    {
        class Item
        {
            public KitDepth Depth;
            public RectTransform Rt;
            public Transform Pic;
            public float On, Offset;
            public Vector2 Home, Put;      // where the layout wants it, and where we last put it
            public bool Moved;
        }
        static readonly List<Item> items = new List<Item>();
        static float pressedAt = -10f;
        static bool hooked;

        // Every frame, after MenuNav has moved the highlight.
        public static void Tick()
        {
            if (!hooked)
            {
                hooked = true;
                // After uGUI's own layout pass, which would put a raised row back: touch it first so it is called before us.
                CanvasUpdateRegistry.IsRebuildingLayout();
                Canvas.willRenderCanvases += Place;
            }
            var focus = MenuNav.MenuMode ? MenuNav.CurrentFocus : null;
            var d = focus != null && focus.activeInHierarchy ? focus.GetComponent<KitDepth>() : null;
            if (d != null && !d.Moves) d = null;
            Item current = null;
            foreach (var i in items) if (i.Depth == d) current = i;
            if (d != null && current == null)
            {
                items.Add(current = new Item { Depth = d, Rt = (RectTransform)d.transform, Pic = d.Zoom != null ? d.Zoom : d.transform.Find("Picture/Pic") });
            }
            if (current != null && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return) || (Plugin.Pad != null && Plugin.Pad.Pressed(Btn.A)))) pressedAt = Time.unscaledTime;

            for (int k = items.Count - 1; k >= 0; k--)
            {
                var i = items[k];
                if (i.Depth == null) { items.RemoveAt(k); continue; }
                bool on = i == current;
                bool gone = !i.Depth.gameObject.activeInHierarchy;
                i.On = !Kit.Animations || gone ? (on && !gone ? 1f : 0f) : MotionModel.Step(i.On, on, Time.unscaledDeltaTime, Tokens.Motion.FocusMs);
                float e = MotionModel.Ease(i.On), press = on && Kit.Animations ? MotionModel.Press(Time.unscaledTime - pressedAt) : 0f;
                i.Depth.Lift = e * (1f - press);
                i.Offset = Kit.Animations && i.Depth.Level == DepthLevel.Item ? Tokens.Depth.FocusRise * e * (1f - press) : 0f;
                if (i.Pic != null) { float z = Kit.Animations ? Mathf.Lerp(1f, Tokens.Depth.PictureZoom, e) : 1f; if (!Mathf.Approximately(i.Pic.localScale.x, z)) i.Pic.localScale = new Vector3(z, z, 1f); }
                if (i.On <= 0f && !on) { PlaceOne(i); items.RemoveAt(k); }
            }
        }

        static void Place() { foreach (var i in items) if (i.Rt != null) PlaceOne(i); }

        static void PlaceOne(Item i)
        {
            // Someone (a layout group, the screen) set a new position since: that is its place now.
            if (!i.Moved || i.Rt.anchoredPosition != i.Put) i.Home = i.Rt.anchoredPosition;
            var want = i.Home + new Vector2(0f, i.Offset);
            if (i.Rt.anchoredPosition != want) i.Rt.anchoredPosition = want;
            i.Put = i.Rt.anchoredPosition; i.Moved = i.Offset != 0f;
        }
    }
}
