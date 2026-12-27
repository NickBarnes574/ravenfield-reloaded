// Loading curtain and death card rules (LoadingModel.cs).
using System;
using RavenfieldController;

static class LoadingTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static CurtainFacts InLevel(float since) => new CurtainFacts { SinceShown = 20f, SinceLeftLoading = since };

    static string Art(float w, float h, bool crop)
    {
        float ow, oh;
        LoadingModel.ArtSize(w, h, 1208, 774, crop, out ow, out oh);
        return Math.Round(ow) + "x" + Math.Round(oh);
    }

    public static int Run()
    {
        // Curtain: stays through loading, black frames and the pre-deploy world; fades on something real.
        Eq(CurtainStep.Keep, LoadingModel.Next(new CurtainFacts { LoadingScene = true, SinceShown = 200f }), "loading scene keeps, however long");
        Eq(CurtainStep.Keep, LoadingModel.Next(new CurtainFacts { SinceShown = 0.1f, SinceLeftLoading = -1f }), "before the loading scene keeps");
        Eq(CurtainStep.Fade, LoadingModel.Next(new CurtainFacts { SinceShown = 11f, SinceLeftLoading = -1f }), "never reached loading: give up");
        Eq(CurtainStep.Keep, LoadingModel.Next(InLevel(0.5f)), "black frames keep");
        Eq(CurtainStep.Keep, LoadingModel.Next(InLevel(5f)), "pre-deploy world keeps");
        var f = InLevel(3f); f.DeployShown = true;
        Eq(CurtainStep.Fade, LoadingModel.Next(f), "deploy shown fades");
        f = InLevel(3f); f.AliveFor = 0.2f;
        Eq(CurtainStep.Keep, LoadingModel.Next(f), "alive for a frame keeps");
        f.AliveFor = 1f;
        Eq(CurtainStep.Fade, LoadingModel.Next(f), "alive and settled fades");
        f = InLevel(3f); f.MenuOpen = true;
        Eq(CurtainStep.Fade, LoadingModel.Next(f), "pause fades");
        Eq(CurtainStep.Fade, LoadingModel.Next(InLevel(15f)), "timeout fades");
        Eq(CurtainStep.Drop, LoadingModel.Next(new CurtainFacts { MainMenu = true, SawLoading = true, SinceShown = 1f, SinceLeftLoading = 4f }), "back to menu drops");
        Eq(CurtainStep.Keep, LoadingModel.Next(new CurtainFacts { MainMenu = true, SinceShown = 0.02f, SinceLeftLoading = -1f }), "TR-1: START frame in the menu keeps");
        Eq(CurtainStep.Keep, LoadingModel.Next(new CurtainFacts { MainMenu = true, SinceShown = 2.5f, SinceLeftLoading = -1f }), "TR-1: menu before the loading scene keeps within grace");
        Eq(CurtainStep.Drop, LoadingModel.Next(new CurtainFacts { MainMenu = true, SinceShown = 3.5f, SinceLeftLoading = -1f }), "TR-1: start that never loads drops after grace");
        Eq(CurtainStep.Keep, LoadingModel.Next(new CurtainFacts { MainMenu = true, Restarting = true, SawLoading = true, SinceShown = 1f, SinceLeftLoading = -1f }), "TR-1: restart keeps in the menu");
        Eq(CurtainStep.Keep, LoadingModel.Next(new CurtainFacts { MainMenu = true, Restarting = true, SinceShown = 1f, SinceLeftLoading = -1f }), "restart passes through menu");
        Eq(CurtainStep.Drop, LoadingModel.Next(new CurtainFacts { MainMenu = true, Restarting = true, SinceShown = 12f, SinceLeftLoading = -1f }), "restart stuck in menu drops");

        Eq(0, LoadingModel.Percent(-1f), "percent clamps low");
        Eq(62, LoadingModel.Percent(0.62f), "percent");
        Eq(100, LoadingModel.Percent(1.4f), "percent clamps high");
        Eq("Loading", LoadingModel.Status(null, false), "no status yet");
        Eq("Spawning props", LoadingModel.Status(" Spawning props ", false), "game status as given");
        Eq("Starting match", LoadingModel.Status("Starting Map", true), "level loaded");
        Eq("Battle  ·  Night", LoadingModel.ModeLine("Battle", true), "mode line");
        Eq("Day", LoadingModel.ModeLine("", false), "mode line without mode");
        Eq("", LoadingModel.ArmyLine("Eagle", ""), "team without army file");
        Eq("", LoadingModel.ArmyLine("Raven", " raven "), "army file with the team's name");
        Eq("Desert Guard", LoadingModel.ArmyLine("Raven", "Desert Guard"), "team with army file");
        Eq("Map,Battlefield,Deploy", LoadingModel.StepName(0, false) + "," + LoadingModel.StepName(1, false) + "," + LoadingModel.StepName(2, false), "loading steps");
        var rows = LoadingModel.Facts(false, 1, 30, 24, 5f, "Official");
        Eq("Normal|30 against 24|5 s|Official", string.Join("|", rows.ConvertAll(r => r.Value).ToArray()), "match facts");
        rows = LoadingModel.Facts(true, 9, 30, 30, 5f, "");
        Eq(0, rows.Count, "Spec Ops: no bot counts, unknown length and source left out");
        Eq("30 each side", LoadingModel.Facts(false, -1, 30, 30, -1f, "")[0].Value, "even sides");
        Eq("Restart", LoadingModel.StepName(0, true), "first step of a restart");
        Eq(1, LoadingModel.Step(true), "level loaded = second step");
        Eq("Map list: Weekend  ·  map 3 of 8", LoadingModel.ListLine("Weekend", 2, 8), "list line");
        Eq("", LoadingModel.ListLine("Weekend", 0, 0), "no list");
        Eq(5, LoadingModel.Tips(false).Count, "tips");
        Eq(6, LoadingModel.Tips(true).Count, "spec ops tip");
        foreach (var t in LoadingModel.Tips(true))
            Eq(null, PromptModel.Parts(t.Key, PromptDevice.Keyboard), "tip is pad only: " + t.Key);
        Eq(2, LoadingModel.PickTip(5, -3), "pick wraps negatives");
        Eq(-1, LoadingModel.PickTip(0, 3), "no tips");

        // Death card.
        var d = new DeathFacts { HasKiller = true, Killer = "Sgt. Okonkwo", Weapon = "Coaxial MG", Distance = 83.6f, Vehicle = "T-92 Bear" };
        Eq("Killed by", DeathModel.Caption(d), "caption");
        Eq("Coaxial MG  ·  84 m  ·  in T-92 Bear", DeathModel.Detail(d), "detail");
        d.Weapon = ""; d.Vehicle = ""; d.Distance = -1f;
        Eq("", DeathModel.Detail(d), "nothing known, nothing made up");
        var n = new DeathFacts();
        Eq("You died", DeathModel.Caption(n), "no killer caption");
        Eq("No killer reported", DeathModel.Detail(n), "no killer detail");
        string cap, val;
        DeathModel.Countdown(new DeathFacts { TakeoverBy = "TALON-2" }, out cap, out val);
        Eq("Taking command|TALON-2", cap + "|" + val, "Spec Ops squad takeover");
        DeathModel.Countdown(n, out cap, out val);
        Eq("No spawn chosen|Open the deploy screen", cap + "|" + val, "no spawn");
        var s = new DeathFacts { SpawnOnMap = true, Spawn = "B" };
        DeathModel.Countdown(s, out cap, out val);
        Eq("Redeploy at B|When you are ready", cap + "|" + val, "spawn, not accepted");
        s.Accepted = true; s.ShowTime = true; s.Seconds = 7;
        DeathModel.Countdown(s, out cap, out val);
        Eq("in 7 s", val, "countdown");
        s.ShowTime = false;
        DeathModel.Countdown(s, out cap, out val);
        Eq("Waiting for respawn", val, "mode without a timer");
        Eq(1, DeathModel.Prompts(s, "Mouse0", "L").Count, "accepted: no redeploy prompt");
        s.Accepted = false;
        Eq("RT|Mouse0", DeathModel.Prompts(s, "Mouse0", "L")[0].Key, "redeploy prompt");
        Eq("Deploy screen", DeathModel.Prompts(n, "Mouse0", "L")[0].Value, "no spawn points to deploy");
        Eq("View|L", DeathModel.Prompts(s, "Mouse0", "L")[1].Key, "UX-05b: View opens deployment on the death card (keyboard keeps its key)");
        Eq("Change loadout", DeathModel.Prompts(s, "Mouse0", "L")[1].Value, "loadout prompt label");

        // Shared band stage caption (v0.62.7).
        Eq("LOADING MAP", LoadingModel.Stage(false, false), "stage while the game loads");
        Eq("RESTARTING", LoadingModel.Stage(false, true), "stage on restart");
        Eq("PREPARING BATTLEFIELD", LoadingModel.Stage(true, false), "stage after the level loaded");

        // Map picture in its panel (0.85.20.68).
        Eq("774x774", Art(1024, 1024, false), "square art shown whole");
        Eq("512x512", Art(256, 256, false), "small art at most twice its size");
        Eq("1208x680", Art(1920, 1080, false), "Workshop wide art whole");
        Eq("1376x774", Art(1920, 1080, true), "official wide art fills the panel");
        Eq("774x774", Art(1024, 1024, true), "official square art isn't cut");
        Eq("1024x576", Art(512, 288, true), "too small to fill");
        Eq("0x0", Art(0, 0, true), "no art");
        Eq(1376f, LoadingModel.PanelWidth(1800f, 774f), "ultrawide panel stays 16:9");
        Eq(1016f, LoadingModel.PanelWidth(1016f, 774f), "16:10 uses the room there is");

        Console.WriteLine("Loading: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
