// IM-03 regional awareness (ImAwarenessModel.cs): contacts, expiry, reports without repeats, who reacts and how.
using System;
using System.Linq;
using RavenfieldController;
using M = RavenfieldController.ImAwarenessModel;

static class ImAwarenessTests
{
    static int run, failed;
    static void Eq(string want, string got, string what) { run++; if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); } }
    static float[] P(float x, float z = 0f) { return new[] { x, 0f, z }; }

    public static int Run()
    {
        run = failed = 0;
        Func<float> d5 = () => 5f;

        // One moving contact, not a trail of them.
        var c = new ImContacts();
        for (int i = 0; i < 20; i++) c.Sense(P(i * 10f), i, "sight");
        Eq("1|190", c.All.Count + "|" + c.All[0].Pos[0], "someone in sight stays one contact and moves");
        c.Sense(P(400f), 20f, "sight");
        Eq("2", c.All.Count.ToString(), "a teammate far away is another contact");

        // Expiry.
        c.Step(20f + 119f, d5); Eq("2", c.All.Count.ToString(), "still known after 119 s");
        c.Step(20f + 121f, d5); Eq("0", c.All.Count.ToString(), "forgotten after 120 s");
        Eq("null", c.Primary(200f) == null ? "null" : "x", "nobody to go for");
        c.Sense(P(0f), 200f, "noise"); c.Step(246f, d5);
        Eq("0", c.All.Count.ToString(), "a sound is forgotten after 45 s");

        // Reports: one at first, none while he stays, one per 15 s while he moves, never after he is lost.
        c.Clear(); int sent = 0;
        for (float t = 0f; t < 60f; t += 0.5f) { c.Sense(P(0f), t, "sight"); c.Step(t, d5); sent += c.Pending.Count; c.Pending.Clear(); }
        Eq("1", sent.ToString(), "standing still: one report");
        c.Clear(); float last = -99f; bool close = false; sent = 0;
        for (float t = 0f; t < 60f; t += 0.5f)
        {
            c.Sense(P(t * 5f), t, "sight"); c.Step(t, d5);
            foreach (var r in c.Pending) { if (t - last < M.Gap) close = true; last = t; sent++; }
            c.Pending.Clear();
        }
        Eq("4|False", sent + "|" + close, "running: a report every 15 s, never sooner");
        c.Step(80f, d5); Eq("0", c.Pending.Count.ToString(), "lost: no new report");

        // Delay, and the report keeps the place where he was then.
        c.Clear(); c.Sense(P(0f), 0f, "sight"); c.Step(0f, d5); c.Sense(P(30f), 4f, "sight");
        Eq("0", c.Due(4.9f).Count.ToString(), "not there yet");
        var due = c.Due(5f);
        Eq("1|0|0", due.Count + "|" + due[0].Pos[0] + "|" + c.Pending.Count, "arrives once, with the old place");

        c.Clear(); c.Sense(P(0f), 0f, "drone"); c.Sense(P(300f), 0f, "helicopter"); c.Sense(P(600f), 0f, "sight"); c.Step(0f, d5);
        Eq("True,True,False", string.Join(",", c.Pending.Select(r => r.Air.ToString()).ToArray()), "reports from the air");
        Eq("True", (M.AirReach > M.Reach).ToString(), "they reach a patrol farther away");

        // Sounds.
        c.Clear(); c.Sense(P(0f), 0f, "noise"); c.Step(0f, d5);
        Eq("False|False", c.All[0].Confirmed + "|" + c.Pending[0].Confirmed, "a sound is not confirmed");
        Eq("null", c.Primary(0f) == null ? "null" : "x", "response forces don't chase sounds");
        c.Sense(P(10f), 3f, "sight"); c.Step(3f, d5);
        Eq("True|2", c.All[0].Confirmed + "|" + c.Pending.Count, "seen now: reported again at once");
        Eq("1|True", c.Due(20f).Count + "|" + (c.Pending.Count == 0), "only the sighting arrives, not the old sound");
        c.Sense(P(25f), 4f, "noise");
        Eq("10|3", c.All[0].Pos[0] + "|" + c.All[0].SeenAt, "a sound doesn't move or refresh a sighting");

        Eq("True", (2f * M.NoiseBlur <= M.Same).ToString(), "one shooter is one contact");

        // The main contact doesn't jump between teammates.
        c.Clear(); c.Sense(P(0f), 0f, "sight"); c.Sense(P(300f), 0f, "sight");
        int first = c.Primary(0f).Id; bool jumped = false;
        for (float t = 0.5f; t < 10f; t += 0.5f) { c.Sense(P(300f), t, "sight"); c.Sense(P(0f), t, "sight"); if (c.Primary(t).Id != first) jumped = true; }
        Eq("False", jumped.ToString(), "both in sight: no switching");
        c.Sense(P(300f), 13f, "sight");
        Eq("300", c.Primary(13f).Pos[0].ToString(), "the first one lost: the other one");
        Eq("True|True", (c.Near(P(500f), M.Reach, 13f, 120f) != null) + "|" + (c.Near(P(600f), M.Reach, 13f, 120f) == null), "contact near a flag");

        // Who reacts.
        Eq("|search|suspicious|||||suspicious", string.Join("|", new[] {
            M.Reaction(251f, false, false, true, true, false, true), M.Reaction(249f, false, false, true, true, false, true), M.Reaction(100f, false, false, true, false, true, true),
            M.Reaction(100f, true, false, true, false, true, true), M.Reaction(100f, false, true, true, true, false, true), M.Reaction(100f, false, false, false, true, false, true),
            M.Reaction(100f, false, false, true, true, false, false), M.Reaction(100f, false, false, false, false, true, true) }), "reactions: range, patrol, guards, alert, own sighting, sound, search off, guards on a sound");
        Eq("fight,search,search,calm,fight", string.Join(",", new[] { M.Guard(19f, false), M.Guard(20f, false), M.Guard(119f, false), M.Guard(120f, false), M.Guard(500f, true) }), "garrison after contact");

        // Places.
        Eq("40|10", M.LookFrom(P(0f), P(200f))[0] + "|" + M.LookFrom(P(0f), P(10f))[0], "the pair goes a short way");
        Eq("100|50", M.Leash(P(0f), P(400f))[0] + "|" + M.Leash(P(0f), P(50f))[0], "a garrison stays near its flag");

        Console.WriteLine("ImAwarenessTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
