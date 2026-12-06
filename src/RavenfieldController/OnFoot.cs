// On-foot extras: semi/full-auto toggle, quick grenade throw, and a small on-screen toast.
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal static class FireMode
    {
        // Each weapon's original mode, so semi-only guns can't be made automatic.
        static readonly Dictionary<int, bool> originalAuto = new Dictionary<int, bool>();
        static readonly System.Reflection.FieldInfo loopPlaying = HarmonyLib.AccessTools.Field(typeof(Weapon), "fireLoopPlaying");
        static readonly System.Reflection.FieldInfo stopLoop = HarmonyLib.AccessTools.Field(typeof(Weapon), "stopFireLoop");

        static readonly System.Reflection.FieldInfo volField = HarmonyLib.AccessTools.Field(typeof(Weapon), "weaponVolume");
        static readonly System.Reflection.FieldInfo audioField = HarmonyLib.AccessTools.Field(typeof(Weapon), "audio");
        static System.Reflection.MethodInfo getSingleShot;
        static bool lookedUp;

        static AudioClip SingleShot(Weapon w)
        {
            if (!lookedUp)
            {
                lookedUp = true;
                foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    var type = asm.GetType("RavenfieldSounds.Plugin", false);
                    if (type == null) continue;
                    getSingleShot = type.GetMethod("GetSingleShot", new[] { typeof(Weapon) });
                    if (getSingleShot != null) { Plugin.Log.LogInfo("Using RavenfieldSounds single shots for semi-auto"); break; }
                }
            }
            if (getSingleShot == null) return null;
            try { return getSingleShot.Invoke(null, new object[] { w }) as AudioClip; }
            catch { return null; }
        }

        // An automatic gun switched to semi still plays its looping full-auto clip in full for every shot.
        // After each shot, start the game's own short fade-out so you hear a single report instead.
        public static void AfterShot(Weapon w)
        {
            if (w.configuration.auto || w.audioMode != Weapon.AudioMode.Looped) return;
            if (!originalAuto.TryGetValue(w.GetInstanceID(), out bool orig) || !orig) return;
            try
            {
                // If the RavenfieldSounds plugin has a recorded single shot for this gun, play that instead.
                var single = SingleShot(w);
                if (single != null)
                {
                    var src = (AudioSource)audioField.GetValue(w);
                    if (src != null) { src.Stop(); src.volume = (float)volField.GetValue(w); src.PlayOneShot(single); return; }
                }
                var t = (TimedAction)stopLoop.GetValue(w); // struct: modify a copy, then store it back
                t.Start();
                stopLoop.SetValue(w, t);
                loopPlaying.SetValue(w, false);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Semi-auto sound fix failed: " + e.Message); }
        }

        public static void Toggle()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.activeWeapon == null) return;
            Weapon w = a.activeWeapon.GetActiveSubWeapon() ?? a.activeWeapon;
            if (w is ThrowableWeapon) return;
            int id = w.GetInstanceID();
            if (!originalAuto.TryGetValue(id, out bool orig)) originalAuto[id] = orig = w.configuration.auto;
            if (!orig) { Toast.Show("SEMI-AUTO ONLY"); return; }
            try
            {
                if (w.configuration.auto) { w.SetSingleFire(); Toast.Show("SEMI-AUTO"); }
                else { w.SetAutoFire(); Toast.Show("FULL AUTO"); }
                Plugin.Rumble(0.1f, 0.25f, 40);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Fire mode switch failed: " + e.Message); }
        }
    }

    // Quick grenade: switch to the throwable, throw it (on release if the button is held to aim), switch back.
    internal static class QuickGrenade
    {
        enum State { Idle, Equipping, Throwing, Returning }
        static State state;
        static int prevSlot, grenadeSlot;
        static float timer, fireUntil, thrownAt;
        static bool started;
        static readonly System.Reflection.FieldInfo preparingField = HarmonyLib.AccessTools.Field(typeof(ThrowableWeapon), "isPreparingToThrowProjectile");
        static bool Preparing(Weapon g)
        {
            try { return preparingField != null && g is ThrowableWeapon && (bool)preparingField.GetValue(g); } catch { return false; }
        }

        public static bool Busy => state != State.Idle;

        // Called every gameplay frame. pressed/held are the grenade button. Returns binds to pulse through the callback.
        public static void Update(bool pressed, bool held, float dt, System.Action<SteelInput.KeyBinds> pulse, System.Action<SteelInput.KeyBinds> hold)
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.IsSeated()) { state = State.Idle; return; }

            if (state == State.Idle)
            {
                if (!pressed) return;
                grenadeSlot = FindGrenade(a);
                if (grenadeSlot < 0) { Toast.Show("NO GRENADES"); return; }
                prevSlot = a.activeWeaponSlot;
                timer = 0f;
                state = State.Equipping;
                if (prevSlot != grenadeSlot) pulse(SteelInput.KeyBinds.Weapon1 + grenadeSlot);
                return;
            }

            timer += dt;
            var g = grenadeSlot < a.weapons.Length ? a.weapons[grenadeSlot] : null;
            if (g == null) { state = State.Idle; return; }

            switch (state)
            {
                case State.Equipping:
                    if (timer > 3f) { Return(pulse); break; }
                    // Throw once it's ready and the button is released (hold to aim the throw).
                    if (a.activeWeapon == g && g.unholstered && g.CanFire() && !held)
                    {
                        state = State.Throwing; timer = 0f; fireUntil = 0.15f; started = false; thrownAt = -1f;
                    }
                    break;
                case State.Throwing:
                    {
                        // The throw is an animation: the grenade only leaves the hand at its "spawn" event.
                        // Switching weapons before that cancels it, so wait for the throw to really happen.
                        bool preparing = Preparing(g);
                        if (preparing) started = true;
                        if (timer < fireUntil) hold(SteelInput.KeyBinds.Fire);
                        else if (!started && timer > fireUntil + 0.1f && timer < 1f && g.CanFire()) { fireUntil = timer + 0.15f; } // press didn't register: press again
                        if (started && !preparing && thrownAt < 0f) thrownAt = timer;
                        if ((thrownAt >= 0f && timer - thrownAt > 0.35f) || timer > 4f || (!started && timer > 1.2f)) Return(pulse);
                    }
                    break;
                case State.Returning:
                    if (timer > 0.5f) state = State.Idle;
                    break;
            }
        }

        static void Return(System.Action<SteelInput.KeyBinds> pulse)
        {
            var a = LocalPlayer.actor;
            if (a != null && prevSlot != grenadeSlot && prevSlot >= 0 && prevSlot < 5 && a.weapons[prevSlot] != null)
                pulse(SteelInput.KeyBinds.Weapon1 + prevSlot);
            state = State.Returning; timer = 0f;
        }

        static int FindGrenade(Actor a)
        {
            if (a.activeWeapon is ThrowableWeapon && a.activeWeapon.HasAnyAmmo()) return a.activeWeaponSlot;
            for (int i = 0; i < a.weapons.Length && i < 5; i++)
                if (a.weapons[i] is ThrowableWeapon && a.weapons[i].HasAnyAmmo()) return i;
            return -1;
        }
    }

    internal static class Toast
    {
        static string text;
        static float until;
        static GUIStyle style;

        public static void Show(string t) { text = t; until = Time.unscaledTime + 1.3f; }

        public static void Draw()
        {
            if (text == null || Time.unscaledTime > until) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float s = Screen.height / 1080f;
            style.fontSize = Mathf.RoundToInt(26 * s);
            float alpha = Mathf.Clamp01((until - Time.unscaledTime) / 0.3f);
            var r = new Rect(0, Screen.height * 0.72f, Screen.width, 40 * s);
            var sh = r; sh.x += 2; sh.y += 2;
            style.normal.textColor = new Color(0, 0, 0, 0.7f * alpha); GUI.Label(sh, text, style);
            style.normal.textColor = new Color(1f, 0.85f, 0.4f, alpha); GUI.Label(r, text, style);
        }
    }
}
