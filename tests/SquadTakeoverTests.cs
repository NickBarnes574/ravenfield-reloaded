// Spec Ops squad takeover rules (SquadTakeoverModel.cs): who is next, roster numbers, radio lines, defeat check patch.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RavenfieldController;

static class SquadTakeoverTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static bool[] B(string s) { var r = new bool[s.Length]; for (int i = 0; i < s.Length; i++) r[i] = s[i] == '1'; return r; }

    class Man { public bool dead = false; }
    class Manager { public Man player = null, other = null; }
    static bool Lost(Man m) { return false; }

    public static int Run()
    {
        // Next in roster order; knocked over or swimming only when nobody else is left.
        Eq(1, SquadTakeoverModel.Next(B("0111"), B("0000")), "the next one");
        Eq(2, SquadTakeoverModel.Next(B("0011"), B("0000")), "skips the dead");
        Eq(3, SquadTakeoverModel.Next(B("0011"), B("0010")), "skips the knocked over");
        Eq(2, SquadTakeoverModel.Next(B("0010"), B("0010")), "takes him if he is the last");
        Eq(-1, SquadTakeoverModel.Next(B("0000"), B("0000")), "nobody left");

        // Numbers: 1 dies -> you are 2; 2 dies -> you are 3. Every number stays used exactly once.
        var n = new[] { 0, 1, 2, 3 };
        SquadTakeoverModel.Swap(n, 1);
        Eq("1,0,2,3", string.Join(",", n), "first takeover");
        SquadTakeoverModel.Swap(n, 2);
        Eq("2,0,1,3", string.Join(",", n), "second takeover");
        SquadTakeoverModel.Swap(n, 9); SquadTakeoverModel.Swap(n, -1); SquadTakeoverModel.Swap(null, 1);
        Eq("2,0,1,3", string.Join(",", n), "bad slots change nothing");

        // Lines.
        Eq(true, SquadTakeoverModel.ManDown("TALON-1", "TALON-2").Contains("We lost TALON-1. TALON-2"), "man down");
        Eq(true, SquadTakeoverModel.Acknowledge("TALON-4", 0).Contains("last one standing"), "last man");
        Eq(true, SquadTakeoverModel.Acknowledge("TALON-3", 1).Contains("One soldier still"), "one left");
        Eq(true, SquadTakeoverModel.Acknowledge("TALON-2", 2).Contains("2 soldiers still"), "two left");

        // Settings: On by default, in Native too.
        Eq(true, So01Settings.From(null).Takeover, "default on");
        Eq(false, So01Settings.From(new Dictionary<string, string> { { SquadTakeoverModel.KOn, "0" } }).Takeover, "off");
        Eq(true, SquadTakeoverModel.KOn.StartsWith("x:"), "a Reloaded field");

        // The defeat check: only player.dead is replaced, labels stay.
        var player = typeof(Manager).GetField("player"); var other = typeof(Manager).GetField("other"); var dead = typeof(Man).GetField("dead");
        var check = typeof(SquadTakeoverTests).GetMethod("Lost", BindingFlags.NonPublic | BindingFlags.Static);
        var codes = new List<CodeInstruction>
        {
            new CodeInstruction(OpCodes.Ldfld, other), new CodeInstruction(OpCodes.Ldfld, dead),
            new CodeInstruction(OpCodes.Ldfld, player), new CodeInstruction(OpCodes.Ldfld, dead), new CodeInstruction(OpCodes.Ret),
        };
        Eq(1, SquadTakeoverModel.Patch(codes, player, dead, check), "one replaced");
        Eq(OpCodes.Ldfld, codes[1].opcode, "other actors keep the game's check");
        Eq(true, codes[3].opcode == OpCodes.Call && Equals(codes[3].operand, check), "player check is ours");

        Console.WriteLine("SquadTakeoverTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
