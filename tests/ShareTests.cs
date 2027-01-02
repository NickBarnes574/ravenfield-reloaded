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

    // Two pictures of one second apart and a second of sound, checked against the format's layout.
    static void Avi()
    {
        var m = new System.IO.MemoryStream();
        var a = new AviWriter(m, 1280, 720, 30, 48000);
        a.Video(new byte[] { 1, 2, 3 }); a.Video(null); a.Audio(new byte[400], 400); a.Finish();
        var b = m.ToArray();
        Eq(b.Length - 8, BitConverter.ToInt32(b, 4), "avi size");
        Eq("movi00dc", System.Text.Encoding.ASCII.GetString(b, 2044, 8), "first chunk");
        int movi = BitConverter.ToInt32(b, 2040);
        Eq("idx1", System.Text.Encoding.ASCII.GetString(b, 2044 + movi, 4), "index follows the chunks");
        Eq(48, BitConverter.ToInt32(b, 2048 + movi), "three in the index");
        Eq(4, BitConverter.ToInt32(b, 2048 + movi + 4 + 8), "first offset");
        Eq(2, BitConverter.ToInt32(b, 48), "frames in the header"); Eq(100L, a.Samples, "samples");
        Eq(0L, AviWriter.Gap(30, 30, 48000, 40000), "a little behind is fine"); Eq(48000L, AviWriter.Gap(60, 30, 48000, 48000), "a second of silence");
    }

    public static int Run()
    {
        Eq("event21:167", Found(Mouse + "\n" + Pad + "\n" + OldPad + "\n" + Keyboard + "\n"), "the pad with a Share button");
        Eq("event9:88", Found(OldPad + "\n" + Neo), "xpadneo's small keyboard");
        Eq("", Found(""), "nothing"); Eq("", Found(null), "no text");
        var press = Event(1, 167, 1);
        bool down = false;
        Eq(true, ShareModel.Follow(Event(4, 4, 1).Concat(press).Concat(Event(0, 0, 0)).ToArray(), 72, 167, ref down), "press among others"); Eq(true, down, "stays down");
        Eq(true, ShareModel.Follow(press, 0, 167, ref down), "nothing new: still down");
        Eq(true, ShareModel.Follow(Event(1, 167, 2), 24, 167, ref down), "repeat");
        Eq(true, ShareModel.Follow(Event(1, 167, 0), 24, 167, ref down), "down until this frame"); Eq(false, down, "released");
        Eq(false, ShareModel.Follow(press, 24, 88, ref down), "other key");
        Eq(false, ShareModel.Follow(press, 20, 167, ref down), "cut short");
        Eq(true, ShareModel.Follow(press.Concat(Event(1, 167, 0)).ToArray(), 48, 167, ref down), "press within one frame"); Eq(false, down, "and up again");
        Avi();
        Eq("0.85.20.565", string.Join(" ", ShareModel.OldBuilds(new[] { "0.85.20.565", "0.85.20.568", "keep", "1" }, "0.85.20.568").ToArray()), "only other versions go");
        Eq("0102-113005-003-mountain_base-AH_64D_Apache.png", ShareModel.FileName(new DateTime(2027, 1, 2, 11, 30, 5), 3, ".png", "mountain_base", "AH-64D Apache ", ""), "file name");
        Console.WriteLine("ShareTests: " + (run - failed) + "/" + run);
        return failed;
    }
}
