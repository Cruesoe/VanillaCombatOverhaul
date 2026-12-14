using System;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace VanillaCombatOverhaul
{
    /// <summary>A new move order given while aiming on the move keeps the aim.</summary>
    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.TryTakeOrderedJob))]
    public static class Patch_Pawn_JobTracker_TryTakeOrderedJob
    {
        public static void Prefix(Pawn ___pawn, Job job, out Pawn __state)
        {
            __state = RunAndGunUtility.BeginOrder(___pawn, job);
        }

        public static Exception Finalizer(Exception __exception, Pawn __state)
        {
            RunAndGunUtility.EndOrder(__state);
            return __exception;
        }
    }
}
