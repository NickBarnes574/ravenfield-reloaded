// BepInEx preloader patcher: marks Ravenfield's tiny SteelInput accessors as NoInlining
// before the game loads, so the Mono JIT can't inline them into callers and our Harmony
// hooks on them always run.
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

namespace RavenfieldController.Patcher
{
    public static class NoInlinePatcher
    {
        public static IEnumerable<string> TargetDLLs { get; } = new[] { "Assembly-CSharp.dll" };

        static readonly HashSet<string> Methods = new HashSet<string>
        {
            "GetAxis", "GetButton", "GetButtonDown", "GetButtonUp", "GetInput"
        };

        public static void Patch(AssemblyDefinition assembly)
        {
            var type = assembly.MainModule.GetType("SteelInput");
            if (type == null) return;
            foreach (var m in type.Methods.Where(m => m.IsStatic && Methods.Contains(m.Name)))
                m.NoInlining = true;
        }
    }
}
