// The Share button's Linux event files and the reference picture folder (ShareModel.cs).
using System;
using System.Linq;
using RavenfieldController;

static class ShareTests
{
    static int run, failed;
    static void Eq(object want, object got, string what)
    {
        run++;
        if (Equals(want, got)) return;
        failed++; Console.WriteLine("FAIL share " + what + ": wanted '" + want + "', got '" + got + "'");
    }
    static string Found(string text) => string.Join(" ", ShareModel.Devices(text).Select(d => d.Key + ":" + d.Value).ToArray());
    static byte[] Event(int type, int code, int value) =>
        new byte[16].Concat(BitConverter.GetBytes((ushort)type)).Concat(BitConverter.GetBytes((ushort)code)).Concat(BitConverter.GetBytes(value)).ToArray();

    // KEY_RECORD = bit 39 of word 2; the pad buttons are in word 4.
    const string Pad = "I: Bus=0003 Vendor=045e Product=0b12 Version=0511\nN: Name=\"Xbox Series X Controller\"\nH: Handlers=event21 js0 \nB: EV=20000b\nB: KEY=7cdb000000000000 0 8000000000 0 0\n";
    const string OldPad = "N: Name=\"Microsoft X-Box 360 pad\"\nH: Handlers=event5 js1 \nB: KEY=7cdb000000000000 0 0 0 0\n";
    const string Keyboard = "N: Name=\"AT Keyboard\"\nH: Handlers=sysrq kbd event3 leds \nB: KEY=8000000000 ffffffffffffffff ffffffffffffffff\n";
    const string Neo = "N: Name=\"Xbox Wireless Controller Keyboard\"\nH: Handlers=kbd event9 \nB: KEY=1000000 0\n";
    const string Mouse = "N: Name=\"Mouse\"\nH: Handlers=mouse0 event2 \nB: REL=103\n";

    public static int Run()
    {
        Eq("event21:167", Found(Mouse + "\n" + Pad + "\n" + OldPad + "\n" + Keyboard + "\n"), "the pad with a Share button");
        Eq("event9:88", Found(OldPad + "\n" + Neo), "xpadneo's small keyboard");
        Eq("", Found(""), "nothing"); Eq("", Found(null), "no text");
        var press = Event(1, 167, 1);
        Eq(true, ShareModel.Pressed(Event(4, 4, 1).Concat(press).Concat(Event(0, 0, 0)).ToArray(), 72, 167), "press among others");
        Eq(false, ShareModel.Pressed(press, 24, 88), "other key");
        Eq(false, ShareModel.Pressed(Event(1, 167, 0), 24, 167), "release");
        Eq(false, ShareModel.Pressed(Event(1, 167, 2), 24, 167), "repeat");
        Eq(false, ShareModel.Pressed(press, 20, 167), "cut short");
        Eq("0.85.20.565", string.Join(" ", ShareModel.OldBuilds(new[] { "0.85.20.565", "0.85.20.568", "keep", "1" }, "0.85.20.568").ToArray()), "only other versions go");
        Eq("0102-113005-003-mountain_base-AH_64D_Apache.png", ShareModel.FileName(new DateTime(2027, 1, 2, 11, 30, 5), 3, "mountain_base", "AH-64D Apache ", ""), "file name");
        Console.WriteLine("ShareTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
