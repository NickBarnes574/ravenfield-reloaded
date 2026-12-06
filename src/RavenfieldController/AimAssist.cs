// On-foot aim assist: slows the right stick while the crosshair is over (or just next to) a visible enemy.
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static class AimAssist
    {
        static ConfigEntry<bool> on;
        static ConfigEntry<float> strength;
        static float factor = 1f;

        public static void Bind(ConfigFile c)
        {
            on = c.Bind("Look", "AimAssist", true, "On foot, the right stick slows down while your crosshair is over an enemy, so it's easier to stay on target.");
            strength = c.Bind("Look", "AimAssistStrength", 0.4f, new ConfigDescription("How much the aim slows over enemies. 0 = none, 0.8 = a lot. Stronger while aiming down sights.", new AcceptableValueRange<float>(0f, 0.8f)));
        }

        // Multiplier for the look speed this frame.
        public static float Factor(bool ads, float dt)
        {
            float target = 1f;
            if (on != null && on.Value && strength.Value > 0f)
            {
                float close = Closeness();
                target = 1f - strength.Value * close * (ads ? 1f : 0.75f);
            }
            // Ease in quickly, ease out a little slower so it doesn't feel sticky-jumpy.
            float rate = target < factor ? 12f : 6f;
            factor = Mathf.MoveTowards(factor, target, rate * dt);
            return factor;
        }

        static float Closeness()
        {
            var me = LocalPlayer.actor;
            var ctrl = LocalPlayer.controller;
            if (me == null || me.dead || me.IsSeated() || ctrl == null || ActorManager.instance == null) return 0f;
            var cam = ctrl.GetActiveCamera();
            if (cam == null) return 0f;
            Vector3 eye = cam.transform.position, fwd = cam.transform.forward;
            float best = 0f; Actor bestActor = null; float bestDist = 0f;
            foreach (var a in ActorManager.instance.actors)
            {
                if (a == null || a == me || a.dead || a.team == me.team) continue;
                Vector3 to = a.CenterPosition() - eye;
                float d = to.magnitude;
                if (d < 1f || d > 250f) continue;
                float ang = Vector3.Angle(fwd, to);
                float body = Mathf.Max(0.6f, Mathf.Atan2(0.55f, d) * Mathf.Rad2Deg);
                if (ang > body * 2.5f) continue;
                float c = 1f - Mathf.InverseLerp(body, body * 2.5f, ang);
                if (c > best) { best = c; bestActor = a; bestDist = d; }
            }
            if (bestActor == null) return 0f;
            // Only through clear line of sight.
            Vector3 dir = (bestActor.CenterPosition() - eye) / bestDist;
            if (Physics.Raycast(eye, dir, out var hit, bestDist, ~0, QueryTriggerInteraction.Ignore) && hit.distance < bestDist - 1.2f)
            {
                var hitActor = hit.collider.GetComponentInParent<Actor>();
                if (hitActor == me) return best; // own body, ignore
                if (hitActor != bestActor) return 0f;
            }
            return best;
        }
    }
}
