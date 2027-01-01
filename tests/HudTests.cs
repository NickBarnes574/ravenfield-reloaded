// Infantry HUD formatting (HudModel.cs).
using System;
using System.Linq;
using RavenfieldController;

static class HudTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        var f = new HudFacts { Health = 0.4f };
        Eq("1", HudModel.HealthText(f.Health), "alive shows at least 1");
        Eq("85", HudModel.HealthText(85.9f), "health truncates like the game");
        Eq("True", HudModel.HealthLow(new HudFacts { Health = 29f }).ToString(), "under 30 is low");
        Eq("False", HudModel.HealthLow(new HudFacts { Health = 30f }).ToString(), "30 is not low");
        Eq("0.5", HudModel.HealthFraction(new HudFacts { Health = 100f, MaxHealth = 200f }).ToString(), "fraction uses max health");
        Eq("1", HudModel.HealthFraction(new HudFacts { Health = 150f }).ToString(), "fraction clamps");

        Eq("∞", HudModel.MagText(new HudFacts { Mag = -1 }), "infinite magazine");
        Eq("/ ∞", HudModel.SpareText(new HudFacts { Spare = 40, InfiniteSpare = true }), "infinite spare flag");
        Eq("/ ∞", HudModel.SpareText(new HudFacts { Spare = -1 }), "negative spare is infinite");
        Eq("/ 28", HudModel.SpareText(new HudFacts { Spare = 28 }), "spare");
        Eq("True", HudModel.MagLow(new HudFacts { Mag = 7, MagSize = 30 }).ToString(), "7 of 30 is low");
        Eq("False", HudModel.MagLow(new HudFacts { Mag = 8, MagSize = 30 }).ToString(), "8 of 30 is not low");
        Eq("False", HudModel.MagLow(new HudFacts { Mag = 0, MagSize = 1 }).ToString(), "launchers never low");
        Eq("False", HudModel.MagLow(new HudFacts { Mag = -1, MagSize = 30 }).ToString(), "infinite never low");
        Eq("True", HudModel.MagEmpty(new HudFacts { Mag = 0 }).ToString(), "empty");

        Eq("Auto", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true }), "auto");
        Eq("Burst", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true, Burst = 3 }), "burst"); Eq("Semi", HudModel.ModeText(new HudFacts { MagSize = 30, Burst = 3 }), "burst gun set to semi");
        Eq("Semi", HudModel.ModeText(new HudFacts { MagSize = 10 }), "semi");
        Eq("", HudModel.ModeText(new HudFacts { MagSize = 1 }), "single shot: no mode");
        Eq("Auto", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true, Weapon = "RK-5C", Sight = "RK-5C" }), "sight named after the weapon is skipped");
        Eq("4x scope", HudModel.ModeText(new HudFacts { MagSize = 30, Auto = true, Sight = "4x scope" }), "sight mode wins");

        var s = new HudFacts { Slots = new[] { "Rifle", null, "Medkit", "", "A very long weapon name" } };
        var strip = HudModel.SlotStrip(s);
        Eq("1 Rifle|3 Medkit|5 A very long w…", string.Join("|", strip.Select(x => x.Value).ToArray()), "slot strip skips empty, cuts long");
        Eq("0,2,4", string.Join(",", strip.Select(x => x.Key.ToString()).ToArray()), "slot strip keeps slot index");

        Eq("Frag  ×2", HudModel.GrenadeText(new HudFacts { Grenade = "Frag", GrenadeCount = 2 }), "grenades");
        Eq("Frag  ×∞", HudModel.GrenadeText(new HudFacts { Grenade = "Frag", GrenadeCount = -1 }), "infinite grenades");
        Eq("null", HudModel.GrenadeText(new HudFacts()) ?? "null", "no grenade slot");
        Eq("×2", HudModel.GrenadeShort(new HudFacts { Grenade = "Frag", GrenadeCount = 2 }), "grenades in weapon panel");
        Eq("null", HudModel.GrenadeShort(new HudFacts()) ?? "null", "no grenade slot (panel)");
        Eq("null", HudModel.BinocularsText(new HudFacts()) ?? "null", "no binoculars");
        Eq("Binoculars", HudModel.BinocularsText(new HudFacts { Binoculars = " Binoculars " }), "binoculars trimmed");
        Eq("", HudModel.Short(null, 5), "null name");

        Eq("SQUAD", HudModel.LeftTitle(new HudFacts { SquadCount = 6 }, true), "squad title");
        Eq("SQUAD  +3", HudModel.LeftTitle(new HudFacts { SquadCount = 11 }, true), "squad title, more than fit");
        Eq("SQUAD  ·  ON YOUR SHOT", HudModel.LeftTitle(new HudFacts { SquadCount = 6, SquadOnShot = true }, true), "they wait for your shot");
        Eq("SOLDIER", HudModel.LeftTitle(new HudFacts { SquadCount = 6 }, false), "squad gone quiet, on foot");
        Eq("VEHICLE", HudModel.LeftTitle(new HudFacts { Seated = true }, false), "squad gone quiet, seated");
        Eq("1", HudModel.SquadRows(new HudFacts { SquadCount = 3 }).ToString(), "three: one row");
        Eq("2", HudModel.SquadRows(new HudFacts { SquadCount = 4 }).ToString(), "four: two rows");
        Eq("3", HudModel.SquadRows(new HudFacts { SquadCount = 12 }).ToString(), "capped: three rows");
        Func<float, bool, bool, PostKind?, bool, int, string> St = (h, dead, aboard, post, there, order) => HudModel.MemberStatus(h, dead, aboard, post, there, order);
        Eq("Down", St(0f, true, false, PostKind.Hold, true, 0), "down before anything else");
        Eq("Wounded", St(20f, false, true, PostKind.Cover, true, 0), "wounded before his place");
        Eq("On the way", St(90f, false, false, PostKind.Overwatch, false, 0), "not there yet");
        Eq("Overwatch|In the ring|Suppressing|Covering|In position", string.Join("|", new[] { PostKind.Overwatch, PostKind.Surround, PostKind.Suppress, PostKind.Cover, PostKind.Hold }.Select(k => St(90f, false, false, k, true, 0)).ToArray()), "in his place");
        Eq("On board", St(90f, false, true, null, false, 0), "in a vehicle");
        Eq("Following|Moving|Holding", string.Join("|", new[] { 0, 1, 2 }.Select(o => St(90f, false, false, null, false, o)).ToArray()), "the squad's order");
        Eq("0.5|0|1", string.Join("|", new[] { HudModel.MemberFraction(50f, 100f, false), HudModel.MemberFraction(50f, 100f, true), HudModel.MemberFraction(120f, 0f, false) }.Select(x => x.ToString()).ToArray()), "member bar");
        Eq("0.5|1|0|1", string.Join("|", new[] { new HudFacts { Mag = 15, MagSize = 30 }, new HudFacts { Mag = -1, MagSize = 30 }, new HudFacts { Mag = 0, MagSize = 30 }, new HudFacts { Mag = 1 } }.Select(x => HudModel.MagFraction(x).ToString()).ToArray()), "magazine bar");
        Eq("53|62|0", HudModel.SlotWidth(4, 212f) + "|" + HudModel.SlotWidth(2, 212f) + "|" + HudModel.SlotWidth(0, 212f), "slot cells");
        Eq("True", HudModel.MemberCritical(22f, false).ToString(), "critical");
        Eq("False", HudModel.MemberCritical(22f, true).ToString(), "dead not critical");
        Eq("3", HudModel.SquadShown(new HudFacts { SquadCount = 3 }).ToString(), "squad shown");
        Eq("8", HudModel.SquadShown(new HudFacts { SquadCount = 11 }).ToString(), "squad capped at 8");
        Eq("+3", HudModel.SquadExtra(new HudFacts { SquadCount = 11 }), "squad extra");
        Eq("null", HudModel.SquadExtra(new HudFacts { SquadCount = 8 }) ?? "null", "no extra at 8");

        // Objectives bar and capture (v0.54.3). Player on team 0.
        Func<int, int, int, float, bool, BarFacts> P = (owner, pending, dominant, control, contested) => new BarFacts
            { InPoint = true, PlayerTeam = 0, PointOwner = owner, Pending = pending, Dominant = dominant, Control = control, PointContested = contested, PointLetter = "C", PointName = "FARM HOUSE" };
        Eq("None", BarModel.Capture(new BarFacts()).ToString(), "not in a point");
        Eq("Capturing", BarModel.Capture(P(-1, 0, 0, 0.4f, false)).ToString(), "capturing neutral");
        Eq("Neutralizing", BarModel.Capture(P(1, 1, 0, 0.6f, true)).ToString(), "neutralizing enemy point");
        Eq("Holding", BarModel.Capture(P(0, 0, 0, 1f, false)).ToString(), "holding own point");
        Eq("Capturing", BarModel.Capture(P(0, 0, 0, 0.7f, false)).ToString(), "re-securing own point");
        Eq("Contested", BarModel.Capture(P(0, 0, -1, 0.7f, true)).ToString(), "equal numbers: contested");
        Eq("Holding", BarModel.Capture(P(0, 0, -1, 1f, false)).ToString(), "alone in own point");
        Eq("Idle", BarModel.Capture(P(1, 1, -1, 1f, false)).ToString(), "no change on enemy point");
        Eq("Losing", BarModel.Capture(P(0, 0, 1, 0.8f, true)).ToString(), "enemy outnumbers");
        var locked = P(1, 1, 0, 1f, false); locked.CanCapture = false;
        Eq("Locked", BarModel.Capture(locked).ToString(), "cannot capture");
        Eq("CAPTURING C  ·  Farm House", BarModel.CaptureLabel(P(-1, 0, 0, 0.4f, false)), "capture label");
        var noLetter = P(-1, 0, 0, 0.4f, false); noLetter.PointLetter = null;
        Eq("CAPTURING  ·  Farm House", BarModel.CaptureLabel(noLetter), "label without letter");
        Eq("null", BarModel.CaptureLabel(new BarFacts()) ?? "null", "no label outside");
        Eq("True", BarModel.CaptureWarn(P(0, 0, 1, 0.8f, true)).ToString(), "losing warns");
        Eq("False", BarModel.CaptureWarn(P(-1, 0, 0, 0.4f, false)).ToString(), "capturing does not warn");
        Eq("1", BarModel.CaptureFraction(P(0, 0, 0, 1.4f, false)).ToString(), "fraction clamps");
        var b = new BarFacts { Bar = true, Reserve = new[] { 2, 3 }, Score = new[] { 312, -1 } };
        Eq("●●○", BarModel.ReserveText(b, 0), "left pips");
        Eq("●●●", BarModel.ReserveText(b, 1), "right pips full");
        b.Reserve[1] = 1;
        Eq("○○●", BarModel.ReserveText(b, 1), "right pips filled outside");
        Eq("", BarModel.ReserveText(new BarFacts(), 0), "no reserve");
        Eq("312", BarModel.ScoreText(b, 0), "score");
        Eq("", BarModel.ScoreText(b, 1), "no score");
        Eq("True", BarModel.BarShown(b).ToString(), "bar with score");
        Eq("False", BarModel.BarShown(new BarFacts { Bar = true }).ToString(), "bar with nothing");
        Eq("False", BarModel.BarShown(new BarFacts { Bar = false, Flags = 3 }).ToString(), "mode keeps its own banner");

        // Game prompts (v0.54.8).
        Eq("hold:X|E", GamePrompt.Spec(GamePromptKind.Single, "Use", null, "E"), "use = hold X");
        Eq("DUp|V", GamePrompt.Spec(GamePromptKind.Single, "FireMode", null, "V"), "fire mode");
        Eq("LT+RS|Mouse1", GamePrompt.Spec(GamePromptKind.Combination, "Aim", "AimX", "Mouse1"), "combination");
        Eq("|Q", GamePrompt.Spec(GamePromptKind.Compound, "PreviousScope", "NextScope", "Q"), "no pad bind");
        Eq("RT|None", GamePrompt.Spec(GamePromptKind.Single, "Fire", null, null), "no key");
        Eq("null", PromptModel.Parts("|Q", PromptDevice.Xbox) == null ? "null" : "parts", "no pad prompt on pad");
        Eq("Key:E", string.Join(",", PromptModel.Parts("hold:X|E", PromptDevice.Keyboard).Select(x => x.ToString()).ToArray()), "keyboard drops hold");
        Eq("Hold:Hold,Glyph:X", string.Join(",", PromptModel.Parts("hold:X|E", PromptDevice.Xbox).Select(x => x.ToString()).ToArray()), "pad keeps hold");

        // Context prompts (v0.54.9).
        Eq("Drive Skirmisher GP", InteractModel.Label(new InteractFacts { LookSeat = true, Driver = true, Vehicle = "Skirmisher GP" }), "driver seat");
        Eq("Gunner seat  ·  Jeep", InteractModel.Label(new InteractFacts { LookSeat = true, Gunner = true, Vehicle = "Jeep" }), "gunner seat");
        Eq("Passenger seat  ·  Jeep  (take over)", InteractModel.Label(new InteractFacts { LookSeat = true, TakenByFriend = true, Vehicle = "Jeep" }), "friend in seat");
        Eq("null", InteractModel.Label(new InteractFacts { LookSeat = true, Locked = true, Vehicle = "Tank" }) ?? "null", "locked: no prompt");
        Eq("null", InteractModel.Label(new InteractFacts { LookSeat = true, TakenByEnemy = true }) ?? "null", "enemy in seat");
        Eq("Climb ladder", InteractModel.Label(new InteractFacts { NearLadder = true }), "ladder");
        Eq("Drive Jeep", InteractModel.Label(new InteractFacts { NearLadder = true, LookSeat = true, Driver = true, Vehicle = "Jeep" }), "seat before ladder");
        Eq("Get off ladder", InteractModel.Label(new InteractFacts { OnLadder = true }), "on ladder");
        Eq("null", InteractModel.Label(new InteractFacts()) ?? "null", "nothing");

        // HUD layout (v0.55).
        var on = Enumerable.Repeat(true, HudLayout.Count).ToArray();
        var hundred = Enumerable.Repeat(100, HudLayout.Count).ToArray();
        Eq("Standard", HudLayout.Detect(HudPreset.Standard, on, hundred, hundred).ToString(), "defaults = Standard");
        Eq("Detailed", HudLayout.Detect(HudPreset.Detailed, on, hundred, hundred).ToString(), "Detailed kept while it matches");
        var minimal = Enumerable.Range(0, HudLayout.Count).Select(i => HudLayout.Shows(HudPreset.Minimal, (HudElement)i)).ToArray();
        Eq("Minimal", HudLayout.Detect(HudPreset.Custom, minimal, hundred, hundred).ToString(), "edited into Minimal");
        Eq("False,True,False,False,False,True,True,False", string.Join(",", minimal.Select(x => x.ToString()).ToArray()), "minimal shape");
        Eq("False", minimal[(int)HudElement.Health].ToString(), "minimal hides health");
        Eq("True", minimal[(int)HudElement.Weapon].ToString(), "minimal keeps ammo");
        var dim = (int[])hundred.Clone(); dim[2] = 85;
        Eq("Custom", HudLayout.Detect(HudPreset.Standard, on, dim, hundred).ToString(), "opacity edit = Custom");
        Eq("0.75", HudLayout.Scale(150, 50).ToString(), "element x global scale");
        Eq("57.6", HudLayout.SafeInset(3, 1920f).ToString(), "safe area 3%");
        Eq("192", HudLayout.SafeInset(25, 1920f).ToString(), "safe area capped at 10%");

        Console.WriteLine("HUD: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
