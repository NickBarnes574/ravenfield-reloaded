using System;
using System.IO;
using System.Linq;
using RavenfieldController;

static class SoldierKitTests
{
    static int run, failed;
    static void check(bool c, string what) { run++; if (!c) { failed++; Console.WriteLine("FAIL SoldierKitTests " + what); } }

    public static int Run(string src)
    {
        var f = SoldierModelFile.Read(File.ReadAllBytes(Path.Combine(src, "../../assets/soldiers/soldiers.bin")));
        // every choice there is has its pieces, survives writing and reading, and stays small enough for a mesh
        int most = 0, mostFar = 0; var many = new int[SoldierBuild.Levels];
        foreach (var fa in SoldierBuild.All(SoldierSlot.Faction)) foreach (var v in SoldierBuild.All(SoldierSlot.Vest)) foreach (var h in SoldierBuild.All(SoldierSlot.Headgear))
            foreach (var p in SoldierBuild.All(SoldierSlot.Pack)) foreach (var e in SoldierBuild.All(SoldierSlot.Eyewear)) foreach (var k in SoldierBuild.All(SoldierSlot.Pads))
            {
                var b = SoldierBuild.Of(fa.Key, "blue").With(SoldierSlot.Vest, v.Key).With(SoldierSlot.Headgear, h.Key).With(SoldierSlot.Pack, p.Key).With(SoldierSlot.Eyewear, e.Key).With(SoldierSlot.Pads, k.Key);
                var miss = b.Pieces().Where(x => !f.Pieces.ContainsKey(x.Key)).Select(x => x.Key).ToArray();
                if (miss.Length > 0) { check(false, b + " misses " + string.Join(" ", miss)); continue; }
                if (SoldierBuild.Read(b.Write()).Write() != b.Write()) check(false, "round trip " + b);
                if (b.Pieces().Select(x => x.Key).Distinct().Count() != b.Pieces().Count) check(false, "a piece twice in " + b);
                most = Math.Max(most, b.Pieces().Sum(x => f.Pieces[x.Key][0].Count)); for (int l = 0; l < many.Length; l++) many[l] = Math.Max(many[l], b.Pieces().Sum(x => f.Pieces[x.Key][l].Count)); mostFar = many[2];
            }
        check(most > 0 && most < 80000, "most vertices near: " + most);
        check(many[1] < 26000 && mostFar < 12000 && many[3] < 5000, "most vertices middle, far, distant: " + many[1] + " " + mostFar + " " + many[3]);
        // rules
        var eagle = SoldierBuild.Of("eagle", "olive"); var raven = SoldierBuild.Of("raven", "red");
        check(eagle.With(SoldierSlot.Vest, "coat")[SoldierSlot.Pads] == "none", "a coat takes the pads off");
        check(!raven.Fits(SoldierSlot.Pads, "pads") && raven.With(SoldierSlot.Pads, "pads").Write() == raven.Write(), "no pads over a coat");
        check(!raven.Slots().Contains(SoldierSlot.Pads) && eagle.Slots().Contains(SoldierSlot.Pads), "a slot without a choice is left out");
        check(eagle.With(SoldierSlot.Eyewear, "goggles").With(SoldierSlot.Headgear, "beret")[SoldierSlot.Eyewear] == "none", "pushed-up goggles need a helmet or cap");
        check(eagle.With(SoldierSlot.Faction, "raven").Write() == SoldierBuild.Of("raven", "olive").Write(), "a faction brings its own gear, the color stays");
        check(eagle.With(SoldierSlot.Pack, "radio").With(SoldierSlot.Faction, "irregulars")[SoldierSlot.Pack] == "radio", "a pack you picked stays");
        check(eagle.InTeam("raven", "gray").Write() == "raven,gray,pasgt,visor,plate,small,pads", "your own parts in your team's color");
        check(SoldierBuild.Read(null).Write() == eagle.Write() && SoldierBuild.Read("x,y,z").Write() == eagle.Write(), "nonsense reads as the plain soldier");
        check(SoldierBuild.Read("raven,red,bogus,goggles,coat,ammo,pads").Write() == "raven,red,steel,goggles,coat,ammo,none", "unknown parts fall back, misfits come off");
        // who wears what: the defaults, and what is kept
        check(SideSoldiers.Default(0).Write() == "eagle,olive" && SideSoldiers.Default(1).Write() == "raven,red", "blue is green, red is red");
        foreach (var w in new[] { "raven,gray", "irregulars,tan", "game", "skin|123456|Name, with | signs" }) check(SideSoldiers.Read(w, 1).Write() == w, "kept: " + w);
        foreach (var w in new[] { null, "", "raven", "x,y", "raven,pink", "skin|x", "skin|1|" }) check(SideSoldiers.Read(w, 1).Write() == "raven,red" && SideSoldiers.Read(w, 0).Write() == "eagle,olive", "nonsense is the default: " + w);
        // every job: pieces exist, covered jobs look different from a rifleman
        foreach (GearRole r in Enum.GetValues(typeof(GearRole))) foreach (var fa in SoldierBuild.All(SoldierSlot.Faction))
        {
            var b = SoldierBuild.For(fa.Key, "tan", r);
            check(b.Pieces().All(x => f.Pieces.ContainsKey(x.Key)), "pieces of " + fa.Key + " " + r);
            if (r != GearRole.None && SoldierBuild.Covers(r)) check(b.Write() != SoldierBuild.Of(fa.Key, "tan").Write(), fa.Key + " " + r + " looks like a rifleman");
            if (!SoldierBuild.Covers(r)) check(b[SoldierSlot.Pack] == "none", r + " leaves room for the add-on gear");
        }
        // packs lie against the back whatever is worn, what hangs on the arms and belt stays
        var med = raven.With(SoldierSlot.Pack, "medic").Pieces();
        check(med.First(x => x.Key == "p:medic").Value < 0f && med.First(x => x.Key == "p:medic#").Value == 0f, "only the pack moves in");
        check(eagle.Pieces().All(x => x.Value == 0f), "nothing moves on the vest");
        // near and far
        Func<float, int, int, int> at = (m, lines, was) => SoldierBuild.Level(m, 60, lines, was);
        check(at(5, 720, -1) == 0 && at(12, 720, -1) == 1 && at(30, 720, -1) == 2 && at(100, 720, -1) == 3, "four levels");
        check(at(9, 720, 0) == 0 && at(9, 720, 1) == 1 && at(18, 720, 1) == 1 && at(18, 720, 2) == 2 && at(50, 720, 2) == 2 && at(50, 720, 3) == 3, "a gap at every border");
        check(at(200, 720, 0) == 3 && at(2, 720, 3) == 0, "jumps over levels");
        check(at(11, 1080, -1) == 0 && at(11, 480, -1) == 1 && at(20, 4320, -1) == at(20, 1080, -1), "a larger picture keeps the detail longer, up to a point");
        check(SoldierBuild.Level(50, 8, 720, 3) == 0, "a scope brings the detail back");
        // the file
        foreach (var c in SoldierBuild.All(SoldierSlot.Color)) { var n = f.Colors[c.Key]; bool one = true; for (int s = 0; s < f.Shades; s++) for (int k = 0; k < 3; k++) one &= n[(s * f.Paints) * 3 + k] == n[(s * f.Paints + f.Paints - 1) * 3 + k]; check(one, "usual uniform is one cloth: " + c.Key); }
        foreach (var c in SoldierBuild.All(SoldierSlot.Color)) foreach (var foe in new[] { false, true })
        {
            byte[] w; check(f.Colors.TryGetValue(SoldierWinter.Paints(c.Key, foe), out w), "winter paints " + c.Key + " " + foe); if (w == null) continue;
            // friend white, enemy a clearly darker gray, and only the enemy's shoulders (the last paint) in his color: told apart at 50 m, from behind too
            int mid = f.Shades / 2 * f.Paints * 3, yoke = mid + (f.Paints - 1) * 3; int least = Math.Min(w[mid], Math.Min(w[mid + 1], w[mid + 2]));
            check(foe ? least > 90 && least < 150 : least > 180, "winter cloth, friend white and enemy gray: " + c.Key + " " + foe + " " + least);
            check((w[yoke] == w[mid] && w[yoke + 1] == w[mid + 1] && w[yoke + 2] == w[mid + 2]) == !foe, "shoulders in the team's color on the enemy only: " + c.Key + " " + foe);
        }
        check(!SoldierWinter.Enemy(0, 0) && SoldierWinter.Enemy(1, 0) && SoldierWinter.Enemy(0, 1) && !SoldierWinter.Enemy(1, 1) && SoldierWinter.Enemy(1, -1), "white is always the player's side");
        check(f.Paints == 34 && f.Shades == 8 && SoldierBuild.All(SoldierSlot.Color).All(c => f.Colors.ContainsKey(c.Key)), "every color has its paints");
        foreach (var p in f.Pieces) for (int l = 0; l < SoldierBuild.Levels; l++)
        {
            var g = p.Value[l]; bool weights = true, bones = true, tris = true, wind = true, paint = g.Color.All(c => c < f.Paints), size = g.Pos.All(x => Math.Abs(x) < 2.5f);
            for (int i = 0; i < g.Count; i++) { weights &= g.Weight[i * 4] + g.Weight[i * 4 + 1] + g.Weight[i * 4 + 2] + g.Weight[i * 4 + 3] == 255; for (int c = 0; c < 4; c++) bones &= g.Bone[i * 4 + c] < 19; }
            for (int t = 0; t < g.Tris.Length; t += 3)
            {
                int a = g.Tris[t] * 3, b = g.Tris[t + 1] * 3, c = g.Tris[t + 2] * 3; if (a >= g.Pos.Length || b >= g.Pos.Length || c >= g.Pos.Length) { tris = false; break; }
                float ux = g.Pos[b] - g.Pos[a], uy = g.Pos[b + 1] - g.Pos[a + 1], uz = g.Pos[b + 2] - g.Pos[a + 2], vx = g.Pos[c] - g.Pos[a], vy = g.Pos[c + 1] - g.Pos[a + 1], vz = g.Pos[c + 2] - g.Pos[a + 2];
                wind &= (uy * vz - uz * vy) * g.Normal[a] + (uz * vx - ux * vz) * g.Normal[a + 1] + (ux * vy - uy * vx) * g.Normal[a + 2] > 0f;
            }
            check(weights && bones && tris && wind && paint && size, p.Key + " level " + l + ": weights " + weights + " bones " + bones + " triangles " + tris + " facing " + wind + " paint " + paint + " size " + size);
        }
        Console.WriteLine("SoldierKitTests: " + run + " checks, " + failed + " failed (near " + most + ", far " + mostFar + " vertices at most)");
        return failed;
    }
}
