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

        // The button: a tap for semi or full auto, two quick ones for the second weapon (a grenade launcher), one to come back.
        static Weapon tapped; static float tapAt = -9f; static bool tapFromGun, autoBefore;
        public static void Toggle()
        {
            Weapon gun; int subs; bool orig; if (!Ready(out gun, out subs, out orig)) return;
            try
            {
                if (gun == tapped && FireModeModel.Second(gun.activeSubWeaponIndex, subs, Time.unscaledTime - tapAt, tapFromGun))
                {
                    tapAt = -9f; if (gun.configuration.auto != autoBefore) Set(gun, autoBefore);      // the first tap didn't mean the fire mode
                    Second(gun); return;
                }
                tapped = gun; tapAt = Time.unscaledTime; tapFromGun = gun.activeSubWeaponIndex < 0; autoBefore = gun.configuration.auto;
                Step(gun, subs, orig);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("Fire mode switch failed: " + e.Message); }
        }

        // The gun wheel's places: the same without counting taps.
        public static void Mode()
        {
            Weapon gun; int subs; bool orig; if (!Ready(out gun, out subs, out orig)) return;
            try { Step(gun, subs, orig); } catch (System.Exception e) { Plugin.Log.LogWarning("Fire mode switch failed: " + e.Message); }
        }
        public static void SecondWeapon()
        {
            Weapon gun; int subs; bool orig; if (!Ready(out gun, out subs, out orig) || subs == 0) return;
            try { Second(gun); } catch (System.Exception e) { Plugin.Log.LogWarning("Second weapon switch failed: " + e.Message); }
        }
        public static bool HasSecond { get { var a = LocalPlayer.actor; var w = a != null ? a.activeWeapon : null; return w != null && w.alternativeWeapons != null && w.alternativeWeapons.Count > 0; } }
        public static bool OnSecond { get { return HasSecond && LocalPlayer.actor.activeWeapon.activeSubWeaponIndex >= 0; } }

        static bool Ready(out Weapon gun, out int subs, out bool orig)
        {
            gun = null; subs = 0; orig = false; var a = LocalPlayer.actor;
            if (a == null || a.dead || a.activeWeapon == null || a.activeWeapon is ThrowableWeapon) return false;
            gun = a.activeWeapon; int id = gun.GetInstanceID(); subs = gun.alternativeWeapons != null ? gun.alternativeWeapons.Count : 0;
            if (!originalAuto.TryGetValue(id, out orig)) originalAuto[id] = orig = gun.configuration.auto;
            return true;
        }

        static void Set(Weapon gun, bool auto) { if (auto) gun.SetAutoFire(); else gun.SetSingleFire(); }

        static void Step(Weapon gun, int subs, bool orig)
        {
            switch (FireModeModel.Next(gun.activeSubWeaponIndex, subs, orig, gun.configuration.auto, GunKit.Holding))
            {
                case FireModeModel.Step.None: Toast.Show("Semi-auto only"); return;
                case FireModeModel.Step.Semi: Set(gun, false); Toast.Show("Semi-auto"); break;
                case FireModeModel.Step.Auto: Set(gun, true); Toast.Show(FireModeModel.Word(true, GunKit.BurstSize(gun))); break;
                case FireModeModel.Step.NextWeapon: Second(gun); return;
            }
            Plugin.Rumble(0.1f, 0.25f, 40);
        }

        static void Second(Weapon gun)
        {
            int before = gun.activeSubWeaponIndex;
            switchWeapon.Invoke(LocalPlayer.actor, null);               // the game's own switch, as on the keyboard; it refuses while reloading
            if (gun.activeSubWeaponIndex == before) return;
            Toast.Show(gun.activeSubWeaponIndex >= 0 ? gun.GetActiveSubWeapon().displayName : FireModeModel.Word(gun.configuration.auto, GunKit.BurstSize(gun)));
            Plugin.Rumble(0.1f, 0.25f, 40);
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
                if (Gadgets.InGrenadeSlot(a)) { Gadgets.TakeOrPutAway(a); return; }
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
            if (a.activeWeapon is ThrowableWeapon && !(a.activeWeapon is RemoteDetonatorWeapon) && a.activeWeapon.HasAnyAmmo()) return a.activeWeaponSlot;
            for (int i = 0; i < a.weapons.Length && i < ExtraSlots.GrenadeSlot; i++)
                if (a.weapons[i] is ThrowableWeapon && !(a.weapons[i] is RemoteDetonatorWeapon) && a.weapons[i].HasAnyAmmo()) return i;
            return -1;
        }
    }
}
