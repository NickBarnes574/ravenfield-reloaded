// Menu sounds (UiSoundModel.cs) and the panels that go quiet (QuietPanel, SquadNews in HudModel.cs).
using System;
using System.IO;
using System.Linq;
using RavenfieldController;

static class UiSoundTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL UiSound " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    public static int Run()
    {
        foreach (UiSound s in Enum.GetValues(typeof(UiSound)))
        {
            if (s == UiSound.None) continue;
            var d = UiSoundModel.Samples(s);
            float peak = d.Max(x => Math.Abs(x)), sec = d.Length / (float)UiSoundModel.Rate;
            Eq(true, peak > 0.1f && peak < 0.95f, s + " loudness " + peak);
            Eq(true, sec < (s == UiSound.Primary ? 0.8f : 0.4f), s + " short " + sec);
            Eq(true, Math.Abs(d[0]) < 0.01f && Math.Abs(d[d.Length - 1]) < 0.01f, s + " starts and ends silent");
        }
        Eq(true, UiSoundModel.Samples(UiSound.Move).Max() < UiSoundModel.Samples(UiSound.Select).Max(), "moving is quieter than selecting");
        Eq(0f, UiSoundModel.Gain(0), "off"); Eq(1f, UiSoundModel.Gain(140), "clamped");
        // Listening copy: RF_SOUND_WAV=<folder> tests/run.sh
        var dir = Environment.GetEnvironmentVariable("RF_SOUND_WAV");
        if (!string.IsNullOrEmpty(dir)) foreach (UiSound s in Enum.GetValues(typeof(UiSound))) if (s != UiSound.None) Wav(Path.Combine(dir, s + ".wav"), UiSoundModel.Samples(s));

        var q = new QuietPanel();
        q.Step(1f, true, false); Eq(1f, q.Alpha, "there at first");
        for (int i = 0; i < 100; i++) q.Step(0.1f, true, false);
        Eq(0f, q.Alpha, "gone when quiet");
        q.Wake(); q.Step(0.2f, true, false); Eq(1f, q.Alpha, "back at once with news");
        for (int i = 0; i < 200; i++) q.Step(0.1f, true, true);
        Eq(1f, q.Alpha, "stays while needed");
        for (int i = 0; i < 200; i++) q.Step(0.1f, false, false);
        Eq(1f, q.Alpha, "stays when switched off");

        bool crit; var n = new SquadNews();
        var f = new HudFacts { SquadCount = 2 }; f.SquadHealth[0] = 100f; f.SquadHealth[1] = 60f;
        Eq(true, n.Changed(f, out crit), "a new squad"); Eq(false, n.Changed(f, out crit), "nothing new"); Eq(false, crit, "nobody critical");
        f.SquadHealth[1] = 80f; Eq(false, n.Changed(f, out crit), "healing is no news");
        f.SquadHealth[1] = 20f; Eq(true, n.Changed(f, out crit), "hit"); Eq(true, crit, "badly hurt");
        f.SquadDead[1] = true; Eq(true, n.Changed(f, out crit), "down"); Eq(false, crit, "not kept up for the dead");
        f.SquadOrder = 2; Eq(true, n.Changed(f, out crit), "another order");

        Console.WriteLine("UiSoundTests: " + (run - failed) + "/" + run);
        return failed;
    }

    static void Wav(string path, float[] d)
    {
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write("RIFF".ToCharArray()); w.Write(36 + d.Length * 2); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(UiSoundModel.Rate); w.Write(UiSoundModel.Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data".ToCharArray()); w.Write(d.Length * 2);
            foreach (var x in d) w.Write((short)(Math.Max(-1f, Math.Min(1f, x)) * 32767));
        }
    }
}
