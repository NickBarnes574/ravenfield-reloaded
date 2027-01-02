using System;
using System.IO;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.FlashModel;

static class FlashTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL FlashTests " + what); } }

    public static int Run(string src)
    {
        check(M.OwnPrefab.StartsWith(GunSpec.OwnPrefab) && SquadKitModel.Of(M.OwnPrefab) == null && SquadKitModel.Of(M.Carrier) == KitItem.Smoke, "a place of its own, not taken for the M18");
        check(File.Exists(Path.Combine(src, "..", "..", "assets", "art", "m84.png")), "its picture");
        var file = GunModelFile.Read(File.ReadAllBytes(Path.Combine(src, "..", "..", "assets", "weapons", "flash.bin"))); foreach (var n in new[] { "m84", "m84_lever", "m84_pin" }) check(file.Pieces.ContainsKey(n), "piece " + n);
        var m = file.Pieces["m84"]; float lo = 9f, hi = -9f; for (int i = 0; i < m.Count; i++) { lo = Math.Min(lo, m.Pos[i * 3 + 1]); hi = Math.Max(hi, m.Pos[i * 3 + 1]); } check(hi - lo > .115f && hi - lo < .135f, "as tall as the real one without its lever: " + (hi - lo));

        // What reaches him.
        check(M.Light(3f, 1f, true, false) == 1f && M.Light(3f, 1f, false, true) == 0f && M.Light(M.Far, 1f, true, false) == 0f && M.Light(M.Far, 1f, true, true) > 0f, "near, behind a wall, far, in a room");
        check(M.Light(3f, -1f, true, false) < .25f && M.Light(3f, -1f, true, true) == .5f && M.Light(3f, 0f, true, false) > M.Light(3f, -1f, true, false), "turning away helps, less in a room");
        for (float d = 0f; d < 30f; d += .5f) foreach (float face in new[] { -1f, 0f, 1f }) foreach (bool room in new[] { false, true })
        {
            float l = M.Light(d, face, true, room), b = M.Bang(d, true, room);
            if (l < 0f || l > 1f || b < 0f || b > 1f || M.Light(d + .5f, face, true, room) > l || M.Bang(d + .5f, true, room) > b || M.Bang(d, false, room) > b) { check(false, "falls with the distance, at " + d); break; }
            if (d >= M.Reach && (l > 0f || b > 0f)) { check(false, "nothing beyond its reach"); break; }
        }

        // Soldiers.
        check(Math.Abs(M.Dazed(1f, 1f, false) - M.BlindMost) < .01f && M.Dazed(1f, 1f, true) == M.BlindMost * M.Warned, "six seconds, your side half of it");
        check(M.Dazed(0f, 1f, false) == M.DeafMost && M.Dazed(.05f, .05f, false) == 0f && M.Dazed(0f, 0f, false) == 0f, "the bang alone, hardly anything, nothing");
        check(M.Dazed(M.Light(8f, 1f, true, true), 0f, false) > 4f, "through the door of a room, 8 m: time to get in");

        // You.
        check(M.White(1f, 0f) == 1f && M.White(1f, M.WhiteHold) == 1f && M.White(1f, M.WhiteLasts(1f)) == 0f && M.White(.05f, 0f) == 0f && M.White(1f, -1f) == 0f, "white, and over");
        check(M.White(.3f, 0f) < .7f && M.WhiteLasts(.3f) < 1.5f && M.WhiteLasts(1f) < 5f, "a weak one is short");
        for (float t = 0f; t < 6f; t += .05f) if (M.White(1f, t + .05f) > M.White(1f, t) || M.Deaf(1f, t + .05f) > M.Deaf(1f, t)) { check(false, "only ever gets better"); break; }
        check(M.Deaf(1f, 0f) == 1f && M.Deaf(1f, M.RingMost) == 0f && M.Deaf(.05f, 0f) == 0f && Math.Abs(M.Cutoff(0f) - M.Open) < 1f && Math.Abs(M.Cutoff(1f) - M.Shut) < 1f, "deaf, and over");
        var s = M.Ring(); check(s.Max() <= 1f && s.Min() >= -1f && Math.Abs(s[0] - (s[s.Length - 1] + (s[1] - s[0]))) < .1f, "the ringing goes round without a click");

        check(FxRecipes.KindFor(BlastKind.Flash, 2.6f) == BlastKind.Flash, "a flash, no mushroom cloud");
        Console.WriteLine("FlashTests: " + (run - failed) + "/" + run); return failed;
    }
}
