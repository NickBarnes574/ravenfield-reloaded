// FS-01a Fire Support native capability probe: pure rules (no Unity types), tested by tests/FsProbeTests.cs.
// Classifies the game's loaded projectile prefabs into the tiers fire support would need, picks a vanilla
// candidate per support type (Nick 14 Dec: verified vanilla prefabs only, never an automatic Workshop
// substitute; a missing type is disabled with a truthful reason), and judges designation/clear-sky samples.
// All thresholds are PROVISIONAL probe values, not balancing decisions.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RavenfieldController
{
    internal enum FsKind { Exploding, Grenade, Other }
    internal enum FsTier { None, Light, Heavy, VeryHeavy, Smoke }
    internal enum FsSupport { Artillery, PrecisionStrike, Smoke }

    internal sealed class FsProjectile
    {
        public string Prefab = "";       // projectile prefab name
        public string Source = "";       // weapon or vehicle it came from
        public string Mod = "";          // "" = vanilla
        public bool Vanilla;
        public FsKind Kind;
        public float Damage, Range, Balance, Force;
        public float Speed, Lifetime, Gravity;
        public bool Audio, ImpactFx, Trail;
        public bool SmokeWeapon;         // from a LoadoutType.SmokeScreen weapon entry
        public int Occluders;            // colliders on layer 23 (AI vision occluder) anywhere in the prefab
        public int Particles;
    }

    internal struct FsPick
    {
        public FsProjectile Choice;      // null = unavailable
        public string Reason;            // why unavailable, or how it was chosen
        public FsTier Tier;
    }

    internal enum FsSky { Clear, Blocked, NoGround }

    internal static class FsProbeModel
    {
        public const float MinDamage = 50f;          // below this an "explosion" is a pop (flashbangs, sparks)
        public const float LightMax = 6f, HeavyMax = 12f;   // damageRange tier edges (m), provisional
        public const float MinFlight = 150f;          // speed x lifetime a sky-fired round should cover (m)
        public const float SkyHeight = 300f;          // clear-sky check starts this far above the point
        public const float SkySlack = 3f;             // first hit within this of the point = clear
        public const float MinRange = 40f, MaxRange = 900f;   // designation range (doc 3.4), provisional
        public const float DangerClose = 40f;

        public static FsTier Classify(FsProjectile p)
        {
            if (p == null) return FsTier.None;
            if (p.SmokeWeapon) return FsTier.Smoke;
            if (p.Kind == FsKind.Other) return FsTier.None;
            if (p.Damage < MinDamage || p.Range <= 0f) return FsTier.None;
            if (p.Kind == FsKind.Grenade) return FsTier.None;   // bouncing fused rounds are not shells
            if (p.Range < LightMax) return FsTier.Light;
            if (p.Range < HeavyMax) return FsTier.Heavy;
            return FsTier.VeryHeavy;
        }

        // Covers enough distance to be fired from above the target (no lifetime override needed).
        public static bool LongEnough(FsProjectile p) { return p != null && p.Speed * p.Lifetime >= MinFlight; }

        // Best vanilla prefab in a tier: smoke must have a verified occluder; then audio + impact effect, then
        // enough flight, then damage, then name for a stable order.
        public static FsProjectile Best(IEnumerable<FsProjectile> all, FsTier tier)
        {
            return all.Where(p => p != null && p.Vanilla && Classify(p) == tier && (tier != FsTier.Smoke || p.Occluders > 0))
                .OrderByDescending(p => (p.Audio ? 2 : 0) + (p.ImpactFx || p.Particles > 0 ? 1 : 0))
                .ThenByDescending(p => LongEnough(p))
                .ThenByDescending(p => p.Damage)
                .ThenBy(p => p.Prefab, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        static readonly FsTier[][] Wanted =
        {
            new[] { FsTier.Heavy, FsTier.Light },          // Artillery: shells, lighter rounds as a vanilla fallback
            new[] { FsTier.VeryHeavy, FsTier.Heavy },      // Precision strike: a bomb, else a tight group of shells
            new[] { FsTier.Smoke },                        // Smoke: a smoke-screen round that blocks AI sight
        };

        public static FsPick Pick(IList<FsProjectile> all, FsSupport s)
        {
            foreach (var t in Wanted[(int)s])
            {
                var b = Best(all, t);
                if (b != null) return new FsPick { Choice = b, Tier = t, Reason = "vanilla " + t + (t == Wanted[(int)s][0] ? "" : " (fallback tier)") };
            }
            return new FsPick { Choice = null, Tier = FsTier.None, Reason = Missing(all, s) };
        }

        // Truthful reason when no vanilla prefab qualifies (what exists instead, never substituted).
        public static string Missing(IList<FsProjectile> all, FsSupport s)
        {
            var tiers = Wanted[(int)s];
            int workshop = all.Count(p => p != null && !p.Vanilla && tiers.Contains(Classify(p)));
            if (s == FsSupport.Smoke)
            {
                int unverified = all.Count(p => p != null && p.Vanilla && p.SmokeWeapon && p.Occluders == 0);
                if (unverified > 0) return "vanilla smoke round has no AI vision occluder (layer 23) in its prefab";
                return workshop > 0 ? "no vanilla smoke round (" + workshop + " Workshop smoke rounds not used)" : "no smoke round loaded";
            }
            return workshop > 0 ? "no vanilla " + string.Join("/", tiers.Select(t => t.ToString()).ToArray()) + " round (" + workshop + " Workshop rounds not used)"
                                : "no " + string.Join("/", tiers.Select(t => t.ToString()).ToArray()) + " round loaded";
        }

        // Clear-sky check: a ray from SkyHeight above the point straight down. downHit = distance to the first hit
        // (NaN = nothing hit). upBlocked = an upward ray from the point hit something within SkyHeight.
        public static FsSky Sky(float downHit, bool upBlocked)
        {
            if (float.IsNaN(downHit)) return FsSky.NoGround;
            if (downHit < SkyHeight - SkySlack) return FsSky.Blocked;
            if (downHit > SkyHeight + SkySlack) return FsSky.NoGround;   // the point itself was not reached
            return upBlocked ? FsSky.Blocked : FsSky.Clear;
        }

        // Height of the blocker above the point (for the log).
        public static float BlockerHeight(float downHit) { return float.IsNaN(downHit) ? 0f : Math.Max(0f, SkyHeight - downHit); }

        // Designation verdict for one binocular sample (doc 3.4 order: hit, range, sky, danger close).
        public static string Designation(bool hit, float distance, FsSky sky, int friendliesNear)
        {
            if (!hit) return "refuse: nothing under the aim";
            if (distance < MinRange) return "refuse: too close (" + Math.Round(distance) + " m)";
            if (distance > MaxRange) return "refuse: out of range (" + Math.Round(distance) + " m)";
            if (sky == FsSky.Blocked) return "refuse: no clear sky";
            if (sky == FsSky.NoGround) return "refuse: no ground under the point";
            return friendliesNear > 0 ? "ok, danger close (" + friendliesNear + " friendly)" : "ok";
        }
    }
}
