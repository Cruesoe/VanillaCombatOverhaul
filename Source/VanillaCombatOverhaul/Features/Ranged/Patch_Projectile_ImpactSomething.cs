using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    /// <summary>Vanilla lands a shot rolled as a hit on its target wherever the target has moved while the shot was in flight.</summary>
    [HarmonyPatch(typeof(Projectile), "ImpactSomething")]
    public static class Patch_Projectile_ImpactSomething
    {
        // Filled and read within one call.
        private static readonly List<IntVec3> LeanSources = new List<IntVec3>();

        public static bool Enabled => VCOMod.Settings?.enableMovedTargetMisses ?? false;

        public static void Prefix(Projectile __instance)
        {
            if (!Enabled || __instance.def.projectile.flyOverhead || !(__instance.usedTarget.Thing is Pawn pawn)
                || pawn != __instance.intendedTarget.Thing || !pawn.Spawned || pawn.Map != __instance.Map)
            {
                return;
            }
            var aimed = ProjectileAccess.Destination(__instance).ToIntVec3();
            if (pawn.Position == aimed)
            {
                return;
            }
            if (pawn.Position.AdjacentTo8WayOrInside(aimed)
                && InSight(ProjectileAccess.Origin(__instance).ToIntVec3(), pawn.Position, __instance.Map))
            {
                return;
            }
            // The rest of ImpactSomething then treats the shot as one aimed at the cell.
            __instance.usedTarget = new LocalTargetInfo(aimed);
            VCODiagnostics.CountFor(pawn, "ranged.movedTargetMiss");
        }

        /// <summary>Line of sight from the firing cell or a cell the shooter could lean out to, as vanilla shooting checks it.</summary>
        private static bool InSight(IntVec3 from, IntVec3 to, Map map)
        {
            if (GenSight.LineOfSight(from, to, map, skipFirstCell: true))
            {
                return true;
            }
            LeanSources.Clear();
            ShootLeanUtility.LeanShootingSourcesFromTo(from, to, map, LeanSources);
            var seen = false;
            for (var i = 0; i < LeanSources.Count && !seen; i++)
            {
                seen = GenSight.LineOfSight(LeanSources[i], to, map, skipFirstCell: true);
            }
            LeanSources.Clear();
            return seen;
        }
    }
}
