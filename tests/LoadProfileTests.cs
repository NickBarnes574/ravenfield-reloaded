using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RavenfieldController;

static class LoadProfileTests
{
    static int run, failed;
    static void Eq<T>(T want, T got, string what)
    {
        run++;
        if (!EqualityComparer<T>.Default.Equals(want, got)) { failed++; Console.WriteLine("FAIL LoadProfile " + what + ": want [" + want + "] got [" + got + "]"); }
    }

    static void BE(List<byte> b, uint v) { b.Add((byte)(v >> 24)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 8)); b.Add((byte)v); }
    static void Str(List<byte> b, string s) { b.AddRange(Encoding.ASCII.GetBytes(s)); b.Add(0); }

    // Literals only: a valid LZ4 block that any decoder must unpack.
    static byte[] Lz4Store(byte[] raw)
    {
        var b = new List<byte>();
        if (raw.Length < 15) b.Add((byte)(raw.Length << 4));
        else { b.Add(0xf0); int n = raw.Length - 15; while (n >= 255) { b.Add(255); n -= 255; } b.Add((byte)n); }
        b.AddRange(raw);
        return b.ToArray();
    }

    static byte[] Bundle(uint version, uint indexKind, bool atEnd, params ushort[] blockFlags) { return Bundle(null, version, indexKind, atEnd, blockFlags); }
    static byte[] Bundle(string[] inner, uint version, uint indexKind, bool atEnd, params ushort[] blockFlags)
    {
        var ix = new List<byte>(new byte[16]);
        BE(ix, (uint)blockFlags.Length);
        foreach (var f in blockFlags) { BE(ix, 1000); BE(ix, 400); ix.Add((byte)(f >> 8)); ix.Add((byte)f); }
        if (inner != null) { BE(ix, (uint)inner.Length); foreach (var n in inner) { for (int k = 0; k < 5; k++) BE(ix, 7); Str(ix, n); } }
        byte[] raw = ix.ToArray(), packed = indexKind == 0 ? raw : Lz4Store(raw);
        var b = new List<byte>();
        Str(b, "UnityFS"); BE(b, version); Str(b, "5.x.x"); Str(b, "2020.3.49f1");
        BE(b, 0); BE(b, 5000); BE(b, (uint)packed.Length); BE(b, (uint)raw.Length); BE(b, indexKind | (atEnd ? 0x80u : 0u));
        if (version >= 7) while (b.Count % 16 != 0) b.Add(0);
        if (!atEnd) b.AddRange(packed);
        b.AddRange(new byte[400 * blockFlags.Length]);
        if (atEnd) b.AddRange(packed);
        return b.ToArray();
    }

    static BundleInfo Read(byte[] b) { return BundleHeader.Read(new MemoryStream(b)); }

    static void Headers()
    {
        var i = Read(Bundle(7, 3, false, 0x41, 0x41));
        Eq("LZMA", i.Format, "LZMA data behind an LZ4HC index");
        Eq(2000L, i.RawBytes, "unpacked size"); Eq(2, i.Blocks, "blocks"); Eq("2020.3.49f1", i.Engine, "engine");
        Eq("LZ4HC", Read(Bundle(6, 0, false, 0x43)).Format, "v6 plain index");
        Eq("LZMA", Read(Bundle(8, 2, true, 0x41)).Format, "index at the end");
        Eq("LZMA+none", Read(Bundle(8, 2, false, 0x41, 0x40)).Format, "mixed");
        Eq("unknown (LZMA index)", Read(Bundle(8, 1, false, 0x41)).Format, "LZMA index is not decoded");
        string cab = "CAB-0123456789abcdef0123456789abcdef";
        Eq(cab + "," + cab + ".resS", string.Join(",", Read(Bundle(new[] { cab, cab + ".resS" }, 7, 3, false, 0x41)).Files.ToArray()), "names inside");
        Eq(true, Read(Bundle(7, 3, false, 0x41)).Files == null, "no names");
        Eq("not UnityFS", Read(Encoding.ASCII.GetBytes("{\"version\":3}\0")).Format, "JSON map");
        Eq("unreadable (EndOfStreamException)", Read(new byte[0]).Format, "empty file");
        Eq("unreadable (EndOfStreamException)", Read(Bundle(7, 3, false, 0x41).Take(50).ToArray()).Format, "cut short");
        // "abcabcabcabcX": 3 literals, a 9-byte overlapping match at distance 3, then a last literal.
        Eq("abcabcabcabcX", Encoding.ASCII.GetString(BundleHeader.Lz4(new byte[] { 0x35, 97, 98, 99, 3, 0, 0x10, 88 }, 13)), "overlapping match");
        bool threw = false;
        try { BundleHeader.Lz4(new byte[] { 0x10, 97, 9, 0, 0 }, 20); } catch (InvalidDataException) { threw = true; }
        Eq(true, threw, "match before the start");
    }

    static void Rows()
    {
        const int Idle = 0, WaitDisk = 1, Read = 2, WaitLoad = 3, Load = 4, Fail = 5, Ok = 6;
        var m = new LoadProfileModel();
        m.Begin(1000);
        var a = m.Step(0, Idle, WaitDisk, 1000, 1001);
        a.File = "a, b.rfc"; a.Bytes = 2000000; a.Bundle = new BundleInfo { Format = "LZMA", RawBytes = 8000000, Blocks = 1 };
        var b = m.Step(1, Idle, WaitDisk, 1001, 1002);
        b.Bundle = new BundleInfo { Format = "none", RawBytes = 10 };
        Eq(true, m.Step(0, WaitDisk, Read, 1010, 1011) == null, "only a new file returns a row");
        m.Step(0, Read, WaitLoad, 1200, 1201);
        m.Step(1, WaitDisk, Read, 1230, 1231);
        m.Step(0, WaitLoad, Load, 1240, 1241);
        m.Step(1, Read, WaitLoad, 1300, 1301);
        m.Step(0, Load, Ok, 1400, 1450);
        m.Step(1, WaitLoad, Load, 1480, 1481);
        m.Step(1, Load, Ok, 1500, 1510);
        var c = m.Step(0, Ok, WaitDisk, 1500, 1501);
        m.Step(0, WaitDisk, Read, 1510, 1511);
        m.Step(0, Read, Fail, 1520, 1521);
        var d = m.Step(1, Ok, Fail, 1530, 1531);
        m.End(2000);
        Eq(4, m.Rows.Count, "a row per file"); Eq(2, m.CompleteRows, "complete rows");
        Eq(10.0, a.WaitOpen, "wait to open"); Eq(190.0, a.Open, "open"); Eq(40.0, a.WaitLoad, "wait to load");
        Eq(160.0, a.Load, "load"); Eq(50.0, a.Register, "register"); Eq(450.0, a.Total, "total"); Eq(54.0, a.MainMs, "main thread");
        Eq("could not open", c.Result, "bad file"); Eq(10.0, c.Open, "bad file still has its open time"); Eq(-1.0, c.Load, "never loaded");
        Eq("skipped", d.Result, "version filter");
        var o = m.OpenSlot();
        Eq(270.0, o.BusyMs, "open busy (190 + 70 + 10)"); Eq(10.0 + 229 + 10, o.WaitMs, "open queue");
        Eq(10.0 + 30 + 10, o.GapMs, "open slot free while queued");
        var l = m.LoadSlot();
        Eq(210.0 + 30, l.BusyMs, "load busy includes registering"); Eq(40.0 + 180, l.WaitMs, "load queue"); Eq(40.0 + 30, l.GapMs, "load slot free while queued");
        Eq(27, m.Percent(o.BusyMs), "percent");
        Eq("0,0,\"a, b.rfc\",,,2000000,LZMA,8000000,1,,1000.0,10.0,190.0,40.0,160.0,50.0,450.0,54.0,ok,-", LoadProfileModel.FileLine(a), "csv row");
        Eq(LoadProfileModel.FileHeader.Split(',').Length, LoadProfileModel.FileLine(b).Split(',').Length, "columns match the header");
        Eq("formats  LZMA 1, none 1", m.SummaryLines().Last(), "formats");
        m.Begin(5000);
        Eq(0, m.Rows.Count, "a reload starts over");
        Eq(true, m.Step(0, Read, WaitLoad, 5000, 5001) == null && m.Rows.Count == 0, "a step from the old load is ignored");
        Eq("\"say \"\"hi\"\"\",1,,0.5", Csv.Line("say \"hi\"", true, null, 0.5), "csv quoting");
    }

    static void Plans()
    {
        string why;
        string ok = "created=1000\r\nsession=20261225-1200\nrun=03-25-warm\nset=25\ntemp=warm\nnumber=3\nof=20\n";
        var p = BenchPlan.Parse(ok, 1100, out why);
        Eq("", why, "good plan"); Eq("25", p.Set, "set"); Eq(3, p.Number, "number"); Eq(false, p.OpenTest, "load mode is the default"); Eq(-1, p.Ahead, "loading as set"); Eq(true, p.Probes, "probes are the default"); Eq(false, BenchPlan.Parse(ok + "probes=0\n", 1100, out why).Probes, "no probes");
        Eq(0, BenchPlan.Parse(ok + "ahead=0\n", 1100, out why).Ahead, "the game's own loading");
        Eq("20261225-1200-03-25-warm", p.Tag, "tag");
        Eq(true, BenchPlan.Parse(ok, 1601, out why) == null, "too old"); Eq("written 601 s ago", why, "says how old");
        Eq(true, BenchPlan.Parse(ok, 900, out why) == null, "from the future");
        Eq(true, BenchPlan.Parse("", 0, out why) == null && why == "incomplete", "empty file");
        Eq(true, BenchPlan.Parse(ok + "set=lots\n", 1100, out why) == null, "bad set");
        Eq(true, BenchPlan.Parse(ok + "mode=delete\n", 1100, out why) == null, "bad mode");
        Eq(true, BenchPlan.Parse(ok + "mode=open\nset=0\n", 1100, out why).OpenTest, "open test");
    }

    static void Sets()
    {
        var mods = new List<ModChoice>();
        for (int i = 0; i < 53; i++) mods.Add(new ModChoice { Key = "on" + i, Bytes = 1000 - i, Active = true });
        for (int i = 0; i < 47; i++) mods.Add(new ModChoice { Key = "off" + i, Bytes = 500 - i });
        Eq(0, ModSets.Pick(mods, "0").Count, "none");
        var s = ModSets.Pick(mods, "25");
        Eq(25, s.Distinct().Count(), "25 different mods"); Eq(true, s.All(k => k.StartsWith("on")), "from the player's own");
        Eq("on1", s[0], "starts near the largest"); Eq("on51", s[24], "ends near the smallest");
        s = ModSets.Pick(mods, "75");
        Eq(75, s.Distinct().Count(), "75 different"); Eq(53, s.Count(k => k.StartsWith("on")), "all of the player's own first");
        Eq(53, ModSets.Pick(mods, "current").Count, "current"); Eq(100, ModSets.Pick(mods, "all").Distinct().Count(), "all");
        Eq(100, ModSets.Pick(mods, "136").Count, "more than installed");
        var again = new List<ModChoice>(mods); again.Reverse();
        Eq(string.Join(",", ModSets.Pick(mods, "25").ToArray()), string.Join(",", ModSets.Pick(again, "25").ToArray()), "same set in any order");
    }

    public static int Run()
    {
        Headers(); Rows(); Plans(); Sets();
        Console.WriteLine("LoadProfile: " + (run - failed) + "/" + run + " passed");
        return failed;
    }
}
