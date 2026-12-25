// Spec Ops squad takeover (Nick 25 Dec): the pure rules. Who takes command next, how the roster numbers move, the radio
// lines, and the transpiler that turns the game's "player dead = defeat" check into ours. See SquadTakeover.cs.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace RavenfieldController
{
    internal static class SquadTakeoverModel
    {
        public const string KOn = "x:so01.takeover";   // Spec Ops match rule, default On ("0" = off)
        public const float CardSeconds = 2.5f;         // the death card, before the view moves
        public const float ViewSeconds = 2f;           // looking down on the soldier you are about to take over
        public const float FadeSeconds = 0.5f;
        public const float Timeout = 20f;              // safety net: never leave the player dead in a running mission

        // The next soldier in roster order. One who is knocked over or swimming only if nobody else is left. -1 = none.
        public static int Next(IList<bool> alive, IList<bool> awkward)
        {
            int fallback = -1;
            for (int i = 0; i < alive.Count; i++)
            {
                if (!alive[i]) continue;
                if (!awkward[i]) return i;
                if (fallback < 0) fallback = i;
            }
            return fallback;
        }

        // Roster numbers: the player (slot 0) becomes the soldier taken over, and the body left behind gets the old number.
        public static void Swap(int[] numbers, int slot)
        {
            if (numbers == null || slot <= 0 || slot >= numbers.Length) return;
            int n = numbers[0]; numbers[0] = numbers[slot]; numbers[slot] = n;
        }

        public static string ManDown(string fallen, string next) { return "Man down! We lost " + fallen + ". " + next + " is taking command!"; }

        // HQ's answer. left = AI soldiers still with the player after the takeover.
        public static string Acknowledge(string name, int left)
        {
            if (left <= 0) return "Copy, " + name + ". You're the last one standing. Finish the mission.";
            return "Copy, " + name + ". You have command. " + (left == 1 ? "One soldier" : left + " soldiers") + " still with you. Continue the mission.";
        }

        // SpecOpsMode.Update: "ActorManager.instance.player.dead" -> check(player). RavenM's own transpiler on the same
        // method only changes two call operands, so the order of the two doesn't matter. Returns how many were replaced.
        public static int Patch(List<CodeInstruction> codes, FieldInfo player, FieldInfo dead, MethodInfo check)
        {
            int n = 0;
            for (int i = 1; i < codes.Count; i++)
            {
                if (codes[i].opcode != OpCodes.Ldfld || !Equals(codes[i].operand, dead)) continue;
                if (codes[i - 1].opcode != OpCodes.Ldfld || !Equals(codes[i - 1].operand, player)) continue;
                codes[i].opcode = OpCodes.Call; codes[i].operand = check;
                n++;
            }
            return n;
        }
    }
}
