// Benchmark launches only (docs/SPLASH_FREEZE.md): remembers which part of Unity's frame is running, so that a launch
// that stops for good can say where. Puts a tiny marker in front of every step of Unity's player loop.
using System.Collections.Generic;
using UnityEngine.LowLevel;

namespace RavenfieldController
{
    internal static class FramePhase
    {
        static readonly List<string> names = new List<string>();
        static volatile int current = -1;
        static volatile int frames;

        // Safe from any thread.
        public static string Where { get { int i = current; return (i < 0 ? "before the first frame" : names[i]) + ", frame " + frames; } }

        public static void Install()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            if (loop.subSystemList == null) return;
            for (int i = 0; i < loop.subSystemList.Length; i++) loop.subSystemList[i] = Marked(loop.subSystemList[i]);
            PlayerLoop.SetPlayerLoop(loop);
        }

        static PlayerLoopSystem Marked(PlayerLoopSystem part)
        {
            string name = part.type != null ? part.type.Name : "?";
            var steps = new List<PlayerLoopSystem>();
            foreach (var s in part.subSystemList ?? new PlayerLoopSystem[0])
            {
                steps.Add(Marker(name + "." + (s.type != null ? s.type.Name : "?")));
                steps.Add(s);
            }
            part.subSystemList = steps.ToArray();
            return part;
        }

        static PlayerLoopSystem Marker(string name)
        {
            int id = names.Count;
            names.Add(name);
            return new PlayerLoopSystem { type = typeof(FramePhase), updateDelegate = () => { if (id == 0) frames++; current = id; } };
        }
    }
}
