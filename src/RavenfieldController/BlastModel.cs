// How far rockets, missiles, shells and bombs reach against soldiers and soft vehicles. Pure rules, no Unity; tests/BlastTests.cs.
// The game's own numbers are small for some weapons: the helicopter's rockets do 110 damage at the very center, so a soldier
// (100 health) only dies from a near direct hit. What is here is a floor: a weapon that is stronger by itself stays as it is.
using System;

namespace RavenfieldController
{
    internal struct BlastReach
    {
        public float Kill, End;      // meters from the middle of a soldier: dead up to Kill, hurt up to End
        public BlastReach(float kill, float end) { Kill = kill; End = end; }
        public bool Any { get { return End > 0f; } }
    }

    internal static class BlastModel
    {
        public const float Health = 100f, Most = 150f, Push = 250f, RocketKill = 4f;
        const float LeastRange = 2.5f, LeastShell = 5f, LeastDamage = 50f;      // below these it is a small or a harmless round

        // kind = FxRecipes.WeaponKind; flies = ShotPathModel.KindOf says it is a real rocket, not a tank shell made as one.
        public static BlastReach For(BlastKind kind, bool flies, float damage, float range, bool auto, float cooldown)
        {
            if (damage < LeastDamage || range < LeastRange) return new BlastReach();
            if (kind == BlastKind.Missile) return new BlastReach(7f, 13f);
            if (kind == BlastKind.Big) return new BlastReach(12f, 22f);
            if (kind == BlastKind.Rocket && flies) return new BlastReach(RocketKill, 9f);
            if (kind != BlastKind.Rocket && kind != BlastKind.Shell && kind != BlastKind.Frag) return new BlastReach();
            // Autocannons and flak fire many rounds a second and keep the game's numbers.
            if (range < LeastShell || auto && cooldown < .5f) return new BlastReach();
            return kind == BlastKind.Frag ? new BlastReach(4f, 9f) : new BlastReach(5f, 10f);
        }

        // Damage to a soldier: 100 at Kill, falling evenly to nothing at End.
        public static float Damage(BlastReach r, float distance)
        {
            if (!r.Any || distance >= r.End) return 0f;
            return Math.Min(Most, Health * (r.End - distance) / (r.End - r.Kill));
        }

        // Light vehicles: those rifles can hurt, and those with an open driver's seat unless only anti-tank weapons hurt them.
        // The game's jeep is the second kind: rifles do nothing to it. A closed one that needs heavy arms counts as armor.
        public static bool Light(bool riflesHurt, bool heavyArmsHurt, bool openDriver) { return riflesHurt || heavyArmsHurt && openDriver; }

        // Share of the full force (knocks over at 100 of 250) and, for soft vehicles, of the weapon's own damage.
        public static float Share(BlastReach r, float distance) { return Math.Min(1f, Damage(r, distance) / Health); }
    }
}
