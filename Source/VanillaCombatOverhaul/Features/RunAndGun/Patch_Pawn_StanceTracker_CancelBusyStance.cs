using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    [HarmonyPatch]
    public static class Patch_Pawn_StanceTracker_CancelBusyStance
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Pawn_StanceTracker), nameof(Pawn_StanceTracker.CancelBusyStanceSoft));
            yield return AccessTools.Method(typeof(Pawn_StanceTracker), nameof(Pawn_StanceTracker.CancelBusyStanceHard));
        }

        public static bool Prefix(Pawn_StanceTracker __instance) => !RunAndGunUtility.KeepsAim(__instance.pawn);
    }
}
