// After Action Report rules (AarModel.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class AarTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static MatchRecord Battle(int winner) => new MatchRecord { Winner = winner, PlayerTeam = 0, Mode = "Battle", Map = "Dustbowl", Seconds = 1458f,
        HasTracker = true, Kills = 18, Deaths = 3, Vehicles = 2, Streak = 7, TeamName = new[] { "EAGLE", "RAVEN" } };

    static MatchRecord Spec(bool won)
    {
        var r = new MatchRecord { Winner = won ? 0 : 1, PlayerTeam = 0, SpecOps = true, Mode = "Spec Ops", Map = "Mountain Range", Seconds = 768f, HasTracker = true, Kills = 9, Deaths = 1 };
        r.Objectives.Add(new AarObjective { Text = "Neutralize infantry patrol", Done = true });
        r.Objectives.Add(new AarObjective { Text = "Destroy ammo crates", Progress = "2 / 3" });
        r.Objectives.Add(new AarObjective { Text = "Clear Blue Gate", Done = won });
        return r;
    }

    public static int Run()
    {
        // Who handles the end of the match.
        Eq(true, AarModel.Handles(true, true, false, false, false), "single match: AAR");
        Eq(false, AarModel.Handles(true, false, false, false, false), "neverending / script consumed: vanilla");
        Eq(false, AarModel.Handles(true, true, true, false, false), "campaign: vanilla");
        Eq(false, AarModel.Handles(true, true, false, true, false), "spectator: vanilla");
        Eq(false, AarModel.Handles(true, true, false, false, true), "map list: list flow (until v0.60.1)");
        Eq(false, AarModel.Handles(false, true, false, false, false), "setting off");

        // When it opens.
        Eq(false, AarModel.ShouldOpen(6f, false), "lets the victory camera play");
        Eq(true, AarModel.ShouldOpen(10f, false), "opens after 10 s");
        Eq(0f, AarModel.Alpha(0f), "fade starts transparent");
        Eq(0.5f, AarModel.Alpha(0.4f), "fade halfway");
        Eq(1f, AarModel.Alpha(2f), "fade ends opaque");
        Eq(false, AarModel.ShouldOpen(0.5f, true), "a press already in flight doesn't open it");
        Eq(true, AarModel.ShouldOpen(1.5f, true), "a button opens it sooner");

        // Outcomes.
        Eq(AarOutcome.Victory, AarModel.Outcome(Battle(0)), "victory");
        Eq(AarOutcome.Defeat, AarModel.Outcome(Battle(1)), "defeat");
        Eq(AarOutcome.Draw, AarModel.Outcome(Battle(-1)), "draw");
        Eq(AarOutcome.MissionComplete, AarModel.Outcome(Spec(true)), "mission complete");
        Eq(AarOutcome.MissionFailed, AarModel.Outcome(Spec(false)), "mission failed");
        Eq("DRAW", AarModel.Word(AarOutcome.Draw), "draw word");
        Eq(false, AarModel.Good(AarOutcome.Draw) || AarModel.Bad(AarOutcome.Draw), "draw is neutral");
        Eq("Eagle wins the battle", AarModel.Line(Battle(0)), "battle line");
        Eq("Raven wins the battle", AarModel.Line(Battle(1)), "battle line loss");
        Eq("No winner", AarModel.Line(Battle(-1)), "draw line");
        Eq("1 of 3 objectives", AarModel.Line(Spec(false)), "spec ops line");
        Eq("Battle  ·  Dustbowl  ·  24 min", AarModel.Header(Battle(0)), "header");
        Eq("12:48", AarModel.Clock(768f), "clock");
        Eq("1:02:05", AarModel.Clock(3725f), "clock hours");
        Eq("1 h 02", AarModel.Minutes(3725f), "minutes hours");

        // Tiles: only reported values.
        Eq("18,3,2,7", string.Join(",", AarModel.Tiles(Battle(0)).Select(t => t.Key)), "battle tiles");
        Eq("12:48,9,1,1 / 3", string.Join(",", AarModel.Tiles(Spec(false)).Select(t => t.Key)), "spec ops tiles");
        var none = Battle(0); none.HasTracker = false;
        Eq(0, AarModel.Tiles(none).Count, "no tracker, no tiles");

        // Actions (section 6 table) and focus = first.
        Eq("Retry,EndGame", string.Join(",", AarModel.Actions(Battle(1), false, false)), "v0.60.0 actions");
        Eq("Retry,ChangeMap,EditSettings,EndGame", string.Join(",", AarModel.Actions(Battle(0), true, true)), "victory order");
        Eq("Retry,EditSettings,ChangeMap,EndGame", string.Join(",", AarModel.Actions(Battle(1), true, true)), "defeat order");
        Eq("Play again", AarModel.Label(AarAction.Retry, Battle(0)), "play again");
        Eq("Retry", AarModel.Label(AarAction.Retry, Battle(1)), "retry");
        Eq("Retry mission", AarModel.Label(AarAction.Retry, Spec(false)), "retry mission");
        Eq("Play again", AarModel.Label(AarAction.Retry, Spec(true)), "spec ops play again");
        Eq(true, AarModel.Detail(AarAction.Retry, Spec(false)).Contains("may differ"), "spec ops retry says it may differ");

        // Objective progress parsing.
        Eq("2 / 3", AarModel.Progress("Destroy ammo crates (2/3)"), "progress");
        Eq("", AarModel.Progress("Clear Blue Gate"), "no progress");
        Eq("Destroy ammo crates", AarModel.StripProgress("Destroy ammo crates (2/3)"), "strip progress");
        Eq("Clear (Blue) Gate", AarModel.StripProgress("Clear (Blue) Gate"), "brackets that aren't progress stay");

        // One transition per match.
        var l = new TransitionLock();
        Eq(true, l.TryFire(), "first action fires");
        Eq(false, l.TryFire(), "second action ignored");
        l.Reset();
        Eq(true, l.TryFire(), "next match fires again");

        Console.WriteLine("Aar: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
