// The notification box: wording, icons, times and stacking (NoticeModel.cs).
using System;
using System.Linq;
using RavenfieldController;

static class NoticeTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (Equals(want, got)) return;
        failed++; Console.WriteLine("FAIL notice " + what + ": wanted '" + want + "', got '" + got + "'");
    }
    static void Is(string text, string title, string detail, string icon, NoticeTone tone)
    {
        var n = NoticeModel.Parse(text);
        Eq(title, n.Title, "title of " + text); Eq(detail, n.Detail, "detail of " + text);
        Eq(icon, n.Icon, "icon of " + text); Eq(tone, n.Tone, "tone of " + text);
    }
    static string Up(NoticeQueue q) => string.Join(" ", q.Items.Select(i => i.Notice.Title).ToArray());

    public static int Run()
    {
        Is("Squad: fire at will", "Squad", "Fire at will", IconId.Users, NoticeTone.Neutral);
        Is("You are RED-2, medic", "You are RED-2, medic", "", IconId.Users, NoticeTone.Neutral);
        Is("No grenades", "No grenades", "", IconId.Bomb, NoticeTone.Warning);
        Is("Preset saved", "Preset saved", "", IconId.CheckCircle, NoticeTone.Good);
        Is("No presets yet  ·  Save one with View", "No presets yet", "Save one with View", IconId.AlertTriangle, NoticeTone.Warning);
        Is("Couldn't save Camera: nothing changed, your changes are still here", "Couldn't save Camera", "Nothing changed, your changes are still here", IconId.AlertTriangle, NoticeTone.Bad);
        Is("Removed from favorites", "Removed from favorites", "", IconId.Star, NoticeTone.Neutral);
        Is("Beacon online: PDA and fire support reach 500 m from it", "Beacon online", "PDA and fire support reach 500 m from it", IconId.MapPin, NoticeTone.Good);
        Is("", "", "", IconId.Info, NoticeTone.Neutral);

        // The game's own texts.
        Eq("Eagle captured Mill Town", NoticeModel.FromGame("EAGLE CAPTURED Mill Town").Title, "flag captured");
        Eq("Raven lost a battalion", NoticeModel.FromGame("<color=#ff0000>RAVEN</color> LOST A BATTALION").Title, "colors dropped");
        Eq("Incoming Eagle reinforcements", NoticeModel.FromGame("INCOMING EAGLE REINFORCEMENTS").Title, "reinforcements");
        Eq("Wave 3 completed", NoticeModel.FromGame("WAVE 3 COMPLETED").Title, "wave");
        Eq("Reach the extraction point", NoticeModel.FromGame("Reach the extraction point").Title, "a script's own case stays");
        Eq(IconId.Flag, NoticeModel.FromGame("EAGLE IS DOMINATING").Icon, "flag icon");
        Eq(NoticeTone.Neutral, NoticeModel.FromGame("RAVEN LOST A BATTALION").Tone, "whose side is unknown");

        Eq("Xbox Series X Controller, its own settings", NoticeModel.Controller(true, "Xbox_Series_X_Controller", true).Detail, "connected");
        Eq(NoticeTone.Warning, NoticeModel.Controller(false, "x", null).Tone, "disconnected");

        // Stacking.
        var q = new NoticeQueue();
        q.Step(10f, false);
        q.Add(NoticeModel.Parse("Squad: Follow me"), 0f, 10f, false);
        q.Add(NoticeModel.Parse("Route is full"), 0f, 10.5f, false);
        q.Add(NoticeModel.Parse("Squad: Hold fire"), 0f, 11f, false);
        Eq("Squad Route is full", Up(q), "a new order replaces the last one in place");
        Eq("Hold fire", q.Items[0].Notice.Detail, "with the new text");
        q.Add(NoticeModel.Parse("Marked"), 0f, 11f, false); q.Add(NoticeModel.Parse("Not right now"), 0f, 11f, false);
        q.Step(11.3f, false);
        Eq("Route is full Marked Not right now", Up(q), "three at most, the oldest goes");
        q.Step(20f, false);
        Eq("", Up(q), "all gone in time");
        q.Add(NoticeModel.Parse("Waypoint 1"), 0f, 20f, false); q.Add(NoticeModel.Parse("Waypoint 2"), 0f, 20.1f, false);
        Eq("Waypoint 2", Up(q), "counters replace");

        // Covered by a loading screen: waits, then has its full time.
        q = new NoticeQueue();
        q.Step(1f, true);
        q.Add(NoticeModel.Controller(true, "Pad", null), 3f, 1f, true);
        for (float t = 1f; t < 30f; t += 0.5f) q.Step(t, true);
        Eq(1, q.Items.Count, "still waiting");
        q.Step(30f, false); q.Step(32f, false);
        Eq(1, q.Items.Count, "shown after"); q.Step(34f, false); Eq(0, q.Items.Count, "then gone");

        var one = new NoticeQueue(); one.Add(NoticeModel.Parse("Marked"), 2f, 0f, false);
        Eq(0f, NoticeQueue.Presence(one.Items[0], 0f), "starts invisible"); Eq(1f, NoticeQueue.Presence(one.Items[0], 1f), "fully there");
        Eq(5f, NoticeModel.Seconds(NoticeModel.Parse("Marked"), 5f), "never shorter than asked");

        Console.WriteLine("NoticeTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
