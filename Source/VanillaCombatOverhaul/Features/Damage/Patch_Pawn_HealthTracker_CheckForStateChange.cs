using System;
using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    /// <summary>The override is the first value the death-on-downed chance reads, so zero skips the roll; forceDeathOnDowned kinds still die.</summary>
    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.CheckForStateChange))]
    public static class Patch_Pawn_HealthTracker_CheckForStateChange
    {
        public static void Prefix(Pawn_HealthTracker __instance, out float __state)
        {
            __state = float.NaN;
            if (VCOMod.Settings?.downedEnemiesCanDie ?? true)
            {
                return;
            }
            __state = __instance.overrideDeathOnDownedChance;
            __instance.overrideDeathOnDownedChance = 0f;
        }

        public static Exception Finalizer(Exception __exception, Pawn_HealthTracker __instance, float __state)
        {
            if (!float.IsNaN(__state))
            {
                __instance.overrideDeathOnDownedChance = __state;
            }
            return __exception;
        }
    }
}
