// PERF-01b (docs/PERF-01_FEASIBILITY.md section 4): which content files to open before the game asks for them.
// Pure (no Unity), tests in tests/LoadAheadTests.cs. The adapter is LoadAhead.cs.
// Rules:
//   - Files stay in the game's own order (largest first), and the game takes them one by one in that order.
//   - At most Lanes files are being unpacked at once, and at most MaxAhead files or MaxAheadBytes wait opened.
//   - Unity refuses to open two bundles that contain the same inner file. A file that shares one with another active
//     file (the same content uploaded twice) is never opened ahead, and its turn waits until the other one is closed.
//   - A turn also waits while an opened file is waiting for its asset load: with only one in that queue, the order in
//     which content is registered cannot change.
using System;
using System.Collections.Generic;

namespace RavenfieldController
{
    internal enum AheadState { Waiting, Opening, Ready, Taken, Done }   // Taken = handed to the game's loader

    internal sealed class AheadFile
    {
        public string Path = "";
        public long Bytes;
        public List<string> Inner;      // names inside the bundle, null = header not readable
        public bool Shared;             // an inner name is also in another file
        public AheadState State;
        public bool OpenedAhead;
        public bool Unpacking;          // its open request is still running, whoever started it
    }

    internal sealed class LoadAheadModel
    {
        public const double GateLimitMs = 60000;   // a turn never waits longer than this without anything happening

        public readonly List<AheadFile> Files = new List<AheadFile>();
        public int Lanes = 4, MaxAhead = 8;
        public long MaxAheadBytes = 256L * 1000000;
        public bool NamesKnown { get; private set; }
        public int TakenCount { get; private set; }
        public int OutOfOrder { get; private set; }
        public int GateTimeouts { get; private set; }
        public long PeakAheadBytes { get; private set; }

        readonly Dictionary<string, AheadFile> byPath = new Dictionary<string, AheadFile>(StringComparer.Ordinal);
        AheadFile waitingForLoad;
        double lastEventMs;
        bool gateGaveUp;

        // Worth doing at all? One file, or one processor thread, gains nothing.
        public static bool Worth(int files, int threads) { return files > 1 && threads > 1; }
        public static int LanesFor(int threads) { return Math.Max(1, Math.Min(4, threads / 2)); }
        // Workshop size of the files that may wait opened. They take about 3 times that in memory while they wait.
        public static long BudgetFor(int systemMemoryMb) { return Math.Max(64, Math.Min(400, systemMemoryMb / 64)) * 1000000L; }

        public void Add(string path, long bytes)
        {
            var f = new AheadFile { Path = path, Bytes = bytes };
            Files.Add(f);
            byPath[path] = f;
        }

        // inner[i] belongs to Files[i]; null = that header could not be read.
        public void SetNames(List<List<string>> inner)
        {
            var owner = new Dictionary<string, AheadFile>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Files.Count; i++)
            {
                var f = Files[i];
                f.Inner = i < inner.Count ? inner[i] : null;
                if (f.Inner == null) continue;
                foreach (var n in f.Inner)
                {
                    AheadFile other;
                    if (owner.TryGetValue(n, out other)) { if (other != f) other.Shared = f.Shared = true; }
                    else owner[n] = f;
                }
            }
            NamesKnown = true;
        }

        // The next file to start opening now, or null.
        public AheadFile Next()
        {
            if (!NamesKnown) return null;
            int unpacking = 0, ahead = 0; long bytes = 0;
            AheadFile next = null;
            foreach (var f in Files)
            {
                if (f.Unpacking) unpacking++;
                if (f.State == AheadState.Opening || f.State == AheadState.Ready) { ahead++; bytes += f.Bytes; }
                else if (next == null && f.State == AheadState.Waiting && !f.Shared && f.Inner != null) next = f;
            }
            if (next == null || unpacking >= Lanes || ahead >= MaxAhead) return null;
            return ahead == 0 || bytes + next.Bytes <= MaxAheadBytes ? next : null;
        }

        public void Opening(AheadFile f)
        {
            f.State = AheadState.Opening; f.OpenedAhead = f.Unpacking = true;
            long bytes = 0;
            foreach (var x in Files) if (x.State == AheadState.Opening || x.State == AheadState.Ready) bytes += x.Bytes;
            PeakAheadBytes = Math.Max(PeakAheadBytes, bytes);
        }

        public void Opened(AheadFile f)
        {
            f.Unpacking = false;
            if (f.State == AheadState.Opening) f.State = AheadState.Ready;
        }

        // The game wants this file now. Null: not one of ours, or already taken.
        public AheadFile Take(string path, double now)
        {
            AheadFile f;
            if (!byPath.TryGetValue(path, out f) || f.State == AheadState.Taken || f.State == AheadState.Done) return null;
            if (f != Turn()) OutOfOrder++;
            f.State = AheadState.Taken;
            TakenCount++;
            waitingForLoad = f;
            Event(now);
            return f;
        }

        public void AssetLoadStarted(double now) { waitingForLoad = null; Event(now); }

        public void Finished(string path, double now)
        {
            AheadFile f;
            if (!byPath.TryGetValue(path, out f)) return;
            f.State = AheadState.Done;
            if (waitingForLoad == f) waitingForLoad = null;
            Event(now);
        }

        AheadFile Turn()
        {
            foreach (var f in Files) if (f.State < AheadState.Taken) return f;
            return null;
        }

        void Event(double now) { lastEventMs = now; gateGaveUp = false; }

        // May the game's loader start on its next file?
        public bool MayTakeTurn(double now)
        {
            if (gateGaveUp) return true;
            bool wait = waitingForLoad != null;
            var turn = Turn();
            if (!wait && turn != null && turn.Shared)
                foreach (var f in Files)
                    if (f.State == AheadState.Taken && f.Shared && Common(f, turn)) { wait = true; break; }
            if (!wait) return true;
            if (now - lastEventMs < GateLimitMs) return false;
            gateGaveUp = true;   // until the next event: then the game goes on as it would by itself
            GateTimeouts++;
            return true;
        }

        static bool Common(AheadFile a, AheadFile b)
        {
            foreach (var x in a.Inner) foreach (var y in b.Inner) if (string.Equals(x, y, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
