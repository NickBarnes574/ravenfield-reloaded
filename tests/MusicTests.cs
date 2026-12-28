using System;
using RavenfieldController;

// 0.85.20.86: menu music from the intro video until 7 s after deploying, and no map sound before that (MusicModel.cs).
static class MusicTests
{
    static int run, failed;
    static void Eq(object want, object got, string what) { run++; if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL Music " + what + ": want " + want + " got " + got); } }

    static void For(MusicModel m, MusicFacts f, float seconds, bool video = false)
    {
        for (float t = 0f; t < seconds - 0.001f; t += 0.05f) { m.Step(f, video); f.LevelStarting = false; }
    }

    public static int Run()
    {
        var m = new MusicModel();
        var f = new MusicFacts { Scene = MusicScene.Start, Dt = 0.05f };
        For(m, f, 1f, true);
        Eq(MusicModel.VideoGain, m.Gain, "quieter under the video"); Eq(true, m.Wanted, "plays under the video");
        f.Scene = MusicScene.Menu;
        For(m, f, 0.75f); Eq(true, m.Gain > 0.7f && m.Gain < 0.9f, "rises after the video");
        For(m, f, 1f); Eq(1f, m.Gain, "full in the menu"); Eq(MusicPhase.Menu, m.Phase, "menu"); Eq(1f, m.World, "menu sounds free");

        // A match with a deploy screen.
        f.LevelStarting = true; f.CurtainUp = true;
        For(m, f, 0.2f); Eq(MusicPhase.Loading, m.Phase, "start asked for, menu still up"); Eq(0f, m.World, "silent at once");
        f.Scene = MusicScene.Loading; For(m, f, 20f); Eq(1f, m.Gain, "music through loading");
        f.Scene = MusicScene.Level; f.Alive = true; For(m, f, 2f); Eq(MusicPhase.Loading, m.Phase, "under the loading screen");
        f.Alive = false; f.DeployOpen = true; f.CurtainUp = false; For(m, f, 120f);
        Eq(MusicPhase.Deploy, m.Phase, "deploy screen"); Eq(0f, m.World, "map silent however long it takes"); Eq(1f, m.Gain, "music on the deploy screen");
        f.DeployOpen = false; f.Accepted = true; For(m, f, 30f); Eq(MusicPhase.Deploy, m.Phase, "waiting for the spawn wave");
        f.InsertionCamera = true; For(m, f, 0.05f); Eq(MusicPhase.Tail, m.Phase, "helicopter or plane"); Eq(true, m.World > 0f, "map comes in");
        For(m, f, 1.2f); Eq(1f, m.World, "map at full"); For(m, f, 5.4f); Eq(1f, m.Gain, "music goes on 7 s");
        For(m, f, 2f); Eq(true, m.Gain < 0.8f && m.Gain > 0.1f, "fading"); For(m, f, 2f); Eq(MusicPhase.Away, m.Phase, "over"); Eq(0f, m.Gain, "no music in play");

        // Dying and the deploy screen again: the map stays.
        f.InsertionCamera = false; f.DeployOpen = true; For(m, f, 5f); Eq(MusicPhase.Away, m.Phase, "respawn"); Eq(1f, m.World, "map heard on a respawn");

        // Restart: through the old level, the menu scene and loading.
        f.DeployOpen = false; f.Alive = true; f.LevelStarting = true; f.CurtainUp = true;
        For(m, f, 0.1f); Eq(MusicPhase.Loading, m.Phase, "restart"); Eq(0f, m.World, "old match silent");
        f.Scene = MusicScene.Menu; For(m, f, 4f); Eq(MusicPhase.Loading, m.Phase, "passing through the menu");
        f.Scene = MusicScene.Loading; f.Alive = f.Accepted = false; For(m, f, 1f); Eq(1f, m.Gain, "music is back");

        // The same without Reloaded's loading screen: the old level's last frame isn't a deploy.
        var n = new MusicModel(); var g = new MusicFacts { Scene = MusicScene.Level, Alive = true, Accepted = true, LevelStarting = true, Dt = 0.05f };
        For(n, g, 0.1f); Eq(MusicPhase.Loading, n.Phase, "restart without the loading screen");

        // Back to the menu from a match, and a start that never happened.
        f.Scene = MusicScene.Menu; f.CurtainUp = false; For(m, f, 4f); Eq(MusicPhase.Menu, m.Phase, "start given up"); Eq(1f, m.World, "sound back");

        // Maps without a deploy screen, spectating, nothing at all, the pause menu, the map editor.
        n = new MusicModel(); g = new MusicFacts { Scene = MusicScene.Level, Alive = true, Dt = 0.05f };
        For(n, g, 0.5f); Eq(MusicPhase.Deploy, n.Phase, "alive for a moment"); For(n, g, 0.5f); Eq(MusicPhase.Tail, n.Phase, "put in by the map");
        n = new MusicModel(); g = new MusicFacts { Scene = MusicScene.Level, NoPlayer = true, Dt = 0.05f }; For(n, g, 0.1f); Eq(MusicPhase.Tail, n.Phase, "spectating");
        n = new MusicModel(); g = new MusicFacts { Scene = MusicScene.Level, PauseMenu = true, Dt = 0.05f }; For(n, g, 60f); Eq(MusicPhase.Deploy, n.Phase, "paused before deploying");
        g.PauseMenu = false; For(n, g, MusicModel.NoScreen + 0.1f); Eq(MusicPhase.Tail, n.Phase, "never silent for good");
        n = new MusicModel(); g = new MusicFacts { Scene = MusicScene.Other, Dt = 0.05f }; For(n, g, 1f); Eq(false, n.Wanted, "map editor"); Eq(1f, n.World, "map editor sounds");
        g.Scene = MusicScene.Level; For(n, g, 1f); Eq(1f, n.World, "map editor play test");

        Eq(0f, MusicModel.Slider(0f), "slider off"); Eq(1f, MusicModel.Slider(1f), "slider full");
        Eq(true, MusicModel.Slider(0.5f) > 0.39f && MusicModel.Slider(0.5f) < 0.41f, "slider half = the game's -7.9 dB");

        Console.WriteLine("MusicTests: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
