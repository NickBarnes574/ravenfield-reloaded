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

        static readonly System.Reflection.MethodInfo switchWeapon = HarmonyLib.AccessTools.Method(typeof(Actor), "SwitchFireMode");

        // The next thing the gun can shoot: full auto, semi-auto, its second weapon (a grenade launcher), full auto again.
        public static void Toggle()
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.activeWeapon == null) return;
            Weapon gun = a.activeWeapon;
            if (gun is ThrowableWeapon) return;
            int id = gun.GetInstanceID(), subs = gun.alternativeWeapons != null ? gun.alternativeWeapons.Count : 0;
            if (!originalAuto.TryGetValue(id, out bool orig)) originalAuto[id] = orig = gun.configuration.auto;
            try
            {
                switch (FireModeModel.Next(gun.activeSubWeaponIndex, subs, orig, gun.configuration.auto))
                {
                    case FireModeModel.Step.None: Toast.Show("Semi-auto only"); return;
                    case FireModeModel.Step.Semi: gun.SetSingleFire(); Toast.Show("Semi-auto"); break;
                    case FireModeModel.Step.Auto: gun.SetAutoFire(); Toast.Show("Full auto"); break;
                    case FireModeModel.Step.NextWeapon:
                        int before = gun.activeSubWeaponIndex;
                        switchWeapon.Invoke(a, null);                       // the game's own switch, as on the keyboard; it refuses while reloading
                        if (gun.activeSubWeaponIndex == before) return;
                        if (gun.activeSubWeaponIndex >= 0) Toast.Show(gun.GetActiveSubWeapon().displayName);
                        else { if (orig && !gun.configuration.auto) gun.SetAutoFire(); Toast.Show(orig ? "Full auto" : gun.displayName); }
                        break;
                }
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

        // Called every frame. pressed/held are the grenade button (pad or keyboard); hold sets a bind for this frame.
        // Weapon switches go through ExtraSlots.RequestSwitch, since the grenade slot (6) has no key bind.
        public static void Update(bool pressed, bool held, float dt, System.Action<SteelInput.KeyBinds> hold)
        {
            var a = LocalPlayer.actor;
            if (a == null || a.dead || a.IsSeated()) { state = State.Idle; return; }

            if (state == State.Idle)
            {
                if (!pressed) return;
                grenadeSlot = FindGrenade(a);
                if (grenadeSlot < 0) { Toast.Show("No grenades"); return; }
                prevSlot = a.activeWeaponSlot;
                timer = 0f;
                state = State.Equipping;
                if (prevSlot >= ExtraSlots.GrenadeSlot) prevSlot = -1; // from binoculars: come back to the main weapon
                if (a.activeWeaponSlot != grenadeSlot) ExtraSlots.RequestSwitch(grenadeSlot);
                return;
            }

            timer += dt;
            var g = grenadeSlot < a.weapons.Length ? a.weapons[grenadeSlot] : null;
            if (g == null) { state = State.Idle; return; }

            switch (state)
            {
                case State.Equipping:
                    if (timer > 3f) { Return(); break; }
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
                        if ((thrownAt >= 0f && timer - thrownAt > 0.35f) || timer > 4f || (!started && timer > 1.2f)) Return();
                    }
                    break;
                case State.Returning:
                    if (timer > 0.5f) state = State.Idle;
                    break;
            }
        }

        static void Return()
        {
            var a = LocalPlayer.actor;
            if (a != null && prevSlot != grenadeSlot && prevSlot >= 0 && prevSlot < a.weapons.Length && a.weapons[prevSlot] != null)
                ExtraSlots.RequestSwitch(prevSlot);
            else if (a != null && prevSlot < 0 && grenadeSlot >= ExtraSlots.GrenadeSlot && ExtraSlots.MainSlot(a) >= 0)
                ExtraSlots.RequestSwitch(ExtraSlots.MainSlot(a));
            state = State.Returning; timer = 0f;
        }

        // The dedicated grenade slot first, then whatever grenade is in hand or in the normal slots.
        static int FindGrenade(Actor a)
        {
            int g = ExtraSlots.GrenadeSlot;
            if (ExtraSlots.GrenadeOn && a.weapons.Length > g && a.weapons[g] is ThrowableWeapon && a.weapons[g].HasAnyAmmo()) return g;
            if (a.activeWeapon is ThrowableWeapon && a.activeWeapon.HasAnyAmmo()) return a.activeWeaponSlot;
            for (int i = 0; i < a.weapons.Length && i < ExtraSlots.GrenadeSlot; i++)
                if (a.weapons[i] is ThrowableWeapon && a.weapons[i].HasAnyAmmo()) return i;
            return -1;
        }
    }
}
