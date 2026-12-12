// Pure rules for the on-foot trigger (no Unity): the controller sprint latch, and why a held trigger
// did not fire (used by FireDiag to explain "I held RT and nothing happened" in the log).
using System.Collections.Generic;

namespace RavenfieldController
{
    // Everything FireDiag reads from the game for one frame while the trigger is held.
    internal struct FireFacts
    {
        public string Weapon;
        public bool CursorFree, Sprinting, SprintCooldown, Kicking, InputDisabled;
        public bool Unholstered, Reloading, Locked, Overheating, CoolingDown;
        public int Ammo;                      // loaded rounds, -1 = unlimited
        public bool Auto, FiredThisTrigger;   // semi-auto that already fired needs a fresh pull
        public bool UsesCharge, HoldingFire;
        public float ChargeLeft;              // seconds until charged (<= 0 = charged)
        public bool HasTracker, TrackerCanFire;
    }

    internal static class FireModel
    {
        // Controller sprint latch (Controls.SprintAutoHold). Clicking the left stick latches sprint; it is
        // released when the stick returns to centre, when you aim, or (0.77.4.6) when you pull the trigger:
        // the game never fires while sprinting, so a latched sprint used to swallow RT until you stopped.
        public static bool NextSprintLatch(bool latched, bool clicked, float stick, bool aimHeld, bool fireHeld)
        {
            if (clicked) latched = !latched;
            if (stick < 0.3f || aimHeld || fireHeld) latched = false;
            return latched;
        }

        // Why the game is not firing, in the order it checks (FpsActorController.WantsToFire, Weapon.Fire,
        // Weapon.CanFire). Empty = nothing blocks it.
        public static List<string> Blockers(FireFacts f)
        {
            var r = new List<string>();
            if (f.InputDisabled) r.Add("player input disabled");
            if (f.CursorFree) r.Add("cursor is free (menu mode)");
            if (f.Sprinting) r.Add("sprinting");
            else if (f.SprintCooldown) r.Add("just stopped sprinting");
            if (f.Kicking) r.Add("kicking");
            if (!f.Unholstered) r.Add("still drawing the weapon");
            if (f.Locked) r.Add("weapon locked");
            if (f.Overheating) r.Add("overheated");
            if (f.Reloading) r.Add("reloading");
            if (f.Ammo == 0) r.Add("no loaded ammo");
            if (!f.Auto && f.FiredThisTrigger) r.Add("semi-auto: already fired this pull, release the trigger");
            if (f.CoolingDown) r.Add("cooling down between shots");
            if (f.HasTracker && !f.TrackerCanFire) r.Add("needs a lock-on");
            if (f.UsesCharge && (!f.HoldingFire || f.ChargeLeft > 0f)) r.Add(f.HoldingFire ? "charging (" + f.ChargeLeft.ToString("0.00") + " s left)" : "charge not started");
            return r;
        }

        public static string Describe(FireFacts f, float heldFor)
        {
            var b = Blockers(f);
            return "'" + f.Weapon + "' held " + heldFor.ToString("0.0") + " s, ammo " + f.Ammo + ": " + (b.Count == 0 ? "nothing blocks it" : string.Join(", ", b.ToArray()));
        }
    }
}
