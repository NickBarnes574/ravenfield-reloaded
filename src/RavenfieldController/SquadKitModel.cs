// Our own squad kit: the M18 smoke grenade, the medic bag, the ammo can and the tool kit (weapon list of 2 Jan 2027). Unity-free (tests/SquadKitTests.cs):
// which of the game's four each stands in for, who carries them, how the models sit in the game's hands, when a thrown bag opens and where the tool box
// stands. SquadKit.cs puts them into the game. What they do (smoke, healing, ammo, repair) is all the game's.
using System;

namespace RavenfieldController
{
    internal enum KitItem { Smoke, Medic, Ammo, Tools }

    internal static class SquadKitModel
    {
        public static readonly string[] Prefabs = { "Smoke Grenade", "Medic Bag", "Ammo Bag", "Wrench" };      // the game's, in the order of KitItem
        static readonly string[] names = { "M18", "Medic bag", "Ammo can", "Tool kit" };
        static readonly string[] pictures = { "art.kit-m18.png", "art.kit-bag.png", "art.kit-can.png", "art.kit-tools.png" };
        public static KitItem? Of(string prefab) { int i = Array.IndexOf(Prefabs, prefab); return i < 0 ? (KitItem?)null : (KitItem)i; }
        public static string Name(KitItem k) { return names[(int)k]; }
        public static string Picture(KitItem k) { return pictures[(int)k]; }
        public static bool Bag(KitItem k) { return k == KitItem.Medic || k == KitItem.Ammo; }

        // You have it everywhere; soldiers of both sides get it on our own maps only, as with the guns and grenades.
        public static bool Has(bool you, bool ownMap) { return you || ownMap; }

        // ---------------------------------------------------------------- pieces in assets/weapons/kit.bin. They stand upright: x right, y up, z away from you
        public static string Mark(bool yellow) { return yellow ? "m18_yellow" : "m18_white"; }      // yellow top and band = the smoke that calls a vehicle in (SignalKind.Vehicle's color)
        public static string Closed(KitItem k) { return k == KitItem.Medic ? "bag" : "can"; }
        public static string Open(KitItem k) { return k == KitItem.Medic ? "bag_open" : "can_open"; }
        // Into the space of the game's own piece. Its grenades have the fuze along z and the lever up (as GrenadeModel.Seat), its boxes have z up, the wrench lies like ours.
        public static float[] Seat(KitItem k, float x, float y, float z) { return k == KitItem.Smoke ? new[] { z, x, y } : k == KitItem.Tools ? new[] { x, y, z } : new[] { x, -z, y }; }
        // The bag is narrower than the game's box: this much closer to the hand that carries it.
        public static float Aside(KitItem k) { return k == KitItem.Medic ? 0.010f : 0f; }

        // ---------------------------------------------------------------- a bag that was thrown: flies upright, stands on the ground, opens once it lies still
        public static float[] Size(KitItem k) { return k == KitItem.Medic ? new[] { 0.27f, 0.17f, 0.18f } : new[] { 0.30f, 0.176f, 0.152f }; }      // what it bumps into things with, without handles
        public static float Turned(KitItem k) { return k == KitItem.Medic ? 180f : 0f; }      // the bag's pockets face the one who threw it
        public const float Still = 0.2f, OpensAfter = 0.4f, OpensAnyway = 1.5f, Foot = 0.07f;      // m/s; seconds still on the ground; seconds still on something else (a truck bed); how near the ground counts as on it
        public static bool Opens(float still, bool ground) { return still >= (ground ? OpensAfter : OpensAnyway); }

        // ---------------------------------------------------------------- the open tool box beside whoever repairs
        public const float ToolsStay = 15f, ToolsNear = 3f, ToolsFlat = 0.85f, ToolsFar = 40f;      // seconds after the last stroke; metres he may move on before it comes along; the ground's normal; how far away one is still seen
        public static readonly float[][] ToolsAt = { new[] { 0.75f, -0.1f }, new[] { -0.75f, -0.1f }, new[] { 0.6f, -0.6f }, new[] { -0.6f, -0.6f }, new[] { 0f, -0.9f } };      // right of him and ahead, his face to the vehicle; the first with room
        public static bool Comes(bool has, float from) { return !has || from > ToolsNear; }
    }
}
