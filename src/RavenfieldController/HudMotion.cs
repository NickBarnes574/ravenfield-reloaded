// Motion in a match (approved by Nick 27 Dec 2026; docs/UI_DESIGN_SYSTEM.md 9): only a value that just changed moves, for at
// most 0.7 s (Tokens.Motion.ValueMs), and nothing loops. Off with Interface.MenuAnimations, like the menu motion.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    // A health bar's extras: the part just lost stays for a moment in red and drains; the number flashes red.
    internal class HudDamage
    {
        readonly Image fill, lost;
        readonly Text number;
        float from, value = -1f, hitAt = -10f;
        bool low;

        // Just under the fill, same shape. fill = a Hud.Bar's fill.
        public HudDamage(Image fill, Text number)
        {
            this.fill = fill; this.number = number;
            var go = Kit.Child("Lost", fill.transform.parent);
            go.transform.SetSiblingIndex(fill.transform.GetSiblingIndex());
            Kit.Fill(go, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lost = go.AddComponent<Image>(); lost.raycastTarget = false;
            lost.sprite = fill.sprite; lost.type = Image.Type.Filled; lost.fillMethod = Image.FillMethod.Horizontal; lost.fillAmount = 0f;
        }

        // Every frame while the panel shows. fraction 0..1; low = the bar itself is already red.
        public void Tick(float fraction, bool isLow)
        {
            float now = Time.unscaledTime;
            float shown = lost.fillAmount;
            if (value < 0f || !Kit.Animations) { from = fraction; hitAt = -10f; }
            else if (fraction < value - 0.004f) { from = Mathf.Max(shown, value); hitAt = now; }
            else if (fraction > value) from = Mathf.Max(fraction, from);
            value = fraction; low = isLow;
            float at = MotionModel.Drain(from, value, now - hitAt);
            if (at <= value + 0.001f) at = 0f;     // nothing to show behind the fill
            if (!Mathf.Approximately(shown, at)) lost.fillAmount = at;
            var c = low ? Theme.TextSecondary : Theme.Danger;    // on a red bar the lost part is grey
            if (lost.color != c) lost.color = c;
            var steady = low ? Theme.Danger : Theme.TextPrimary;
            var n = Color.Lerp(steady, Theme.Danger, MotionModel.Fade(now - hitAt, Tokens.Motion.ValueMs * 0.6f));
            if (number.color != n) number.color = n;
        }

        // Another body or vehicle: its health is not a change.
        public void Reset() { value = -1f; }
    }

    internal static class HudMotion
    {
        // The ammo count ticks: a little larger on the shot, back in a tenth of a second.
        const float TickMs = 100f, TickScale = 0.07f;
        static readonly Dictionary<Transform, float> ticking = new Dictionary<Transform, float>();
        static readonly List<Transform> done = new List<Transform>();

        public static void Tick(Text number) { if (Kit.Animations && number != null) ticking[number.transform] = Time.unscaledTime; }

        public static void Update()
        {
            if (ticking.Count == 0) return;
            done.Clear();
            foreach (var kv in ticking)
            {
                if (kv.Key == null) { done.Add(kv.Key); continue; }
                float k = MotionModel.Fade(Time.unscaledTime - kv.Value, TickMs), z = 1f + TickScale * k;
                kv.Key.localScale = new Vector3(z, z, 1f);
                if (k <= 0f) done.Add(kv.Key);
            }
            foreach (var t in done) ticking.Remove(t);
        }
    }
}
