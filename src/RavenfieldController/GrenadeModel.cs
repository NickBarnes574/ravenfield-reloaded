// Our own hand grenades: the M67 for your side, the RGD-5 for the enemy (weapon list of 1 Jan 2027). Unity-free (tests/GrenadeTests.cs):
// what each one does, who carries which, and how the model sits in the game's hand. Grenades.cs puts them into the game.
using System;

namespace RavenfieldController
{
    internal class GrenadeSpec
    {
        public string Name, Piece;                  // as the lists call it; its pieces in assets/weapons/grenades.bin: body, _lever, _pin
        public float Fuse;                          // seconds from the throw
        public float Damage, Kill, End;             // in the middle; deadly for a fresh soldier to Kill metres, harmless from End on
        public float Push, PushEnd;                 // how hard it knocks over (the game's "balance"), and how far
        public string Lever { get { return Piece + "_lever"; } }
        public string Pin { get { return Piece + "_pin"; } }

        public const float Soldier = 100f;          // health of a fresh one
        public const int Rounds = 1, Spare = 2;     // one in the hand, two on the belt, as the game's

        // Real ones: M67 400 g, 4 to 5 s, deadly to 5 m, hurts to 15 m. RGD-5 310 g, 3.2 to 4.2 s, deadly to 3 m. The game's frag: 3.5 s, 200 in the middle, deadly to 6 m, over at 12 m.
        public static readonly GrenadeSpec M67 = new GrenadeSpec { Name = "M67", Piece = "m67", Fuse = 4f, Damage = 200f, Kill = 6f, End = 15f, Push = 150f, PushEnd = 17f };
        public static readonly GrenadeSpec Rgd5 = new GrenadeSpec { Name = "RGD-5", Piece = "rgd5", Fuse = 3.5f, Damage = 170f, Kill = 4.5f, End = 12f, Push = 130f, PushEnd = 14f };
        public static readonly GrenadeSpec[] All = { M67, Rgd5 };

        // The fall of the damage as the game reads it: share of the distance to End, share of Damage. Two straight lines.
        public float KillAt { get { return Kill / End; } }
        public float KillShare { get { return Soldier / Damage; } }
        public float DamageAt(float metres)
        {
            float x = Math.Max(0f, metres) / End; if (x >= 1f) return 0f;
            return Damage * (x < KillAt ? 1f + (KillShare - 1f) * x / KillAt : KillShare * (1f - x) / (1f - KillAt));
        }
    }

    internal static class GrenadeModel
    {
        // null = he keeps the game's. You have the M67 everywhere; soldiers of both sides get ours on our own maps only, as with the guns (EnemyGuns).
        public static GrenadeSpec For(bool you, bool ownMap, int team, int yours)
        {
            if (you) return GrenadeSpec.M67;
            if (!ownMap || yours < 0 || yours > 1 || team < 0 || team > 1) return null;
            return team == yours ? GrenadeSpec.M67 : GrenadeSpec.Rgd5;
        }

        // Our model stands on its bottom, lever in front, ring to the right. The game's grenade has its fuze along z, the lever up, and the left hand comes
        // for the pin from -x: that is where this puts the ring (docs/weapons/source/fpnade.py).
        public static float[] Seat(float x, float y, float z) { return new[] { z, x, y }; }

        // The lever flies off as it leaves the hand. Only to look at, so none for throws further away than this.
        public const float LeverSeen = 60f, LeverLasts = 20f, LeverHalf = 0.007f;
    }
}
