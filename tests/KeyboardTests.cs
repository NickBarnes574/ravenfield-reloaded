// Tests for the on-screen keyboard's text model (KeyboardModel.cs). Run: ./tests/run.sh
using System;
using System.Linq;
using RavenfieldController;

static class KeyboardTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!Equals(want, got)) { failed++; Console.WriteLine("FAIL " + what + ": want " + want + ", got " + got); }
    }

    public static int Run()
    {
        var m = new KeyboardModel("", 10);
        m.TypeKey('a'); m.Shift = true; m.TypeKey('b'); m.TypeKey('1'); m.Shift = false; m.TypeKey('c');
        Eq("aB1c", m.Text, "shift is caps lock until pressed again; digits unaffected");
        Eq('Q', new KeyboardModel { Shift = true }.Shown('q'), "shown key follows shift");
        m.Space(); m.Space();
        Eq("aB1c ", m.Text, "no double spaces from the space key");
        Eq(false, new KeyboardModel("", 10).Space(), "no leading space");
        m.Backspace(); m.Backspace();
        Eq("aB1", m.Text, "backspace");
        var e = new KeyboardModel("", 5);
        Eq(false, e.Backspace(), "backspace on empty does nothing");
        foreach (char c in "abcdefg") e.TypeKey(c);
        Eq("abcde", e.Text, "length limit");
        Eq("abc", new KeyboardModel("abcdef", 3).Text, "start text trimmed to the limit");
        var t = new KeyboardModel("Map", 40);
        Eq(true, t.ApplyTyped(" list\b\bLX\n\t"), "physical typing changes text");
        Eq("Map liLX", t.Text, "physical typing: chars and backspace; enter and tab ignored");
        Eq(false, t.ApplyTyped(""), "no typing, no change");
        Eq("x", new KeyboardModel("  x  ", 40).Result, "result is trimmed");
        t.Clear();
        Eq("", t.Text, "clear");
        Eq(10, KeyboardModel.Rows.Sum(r => r.Length) / 4, "four rows of ten keys");
        Eq(40, KeyboardModel.Rows.SelectMany(r => r).Distinct().Count(), "no duplicate keys");

        Console.WriteLine("Keyboard: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
