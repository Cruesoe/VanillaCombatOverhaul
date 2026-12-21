using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    [HarmonyPatch(typeof(Pawn_StanceTracker), nameof(Pawn_StanceTracker.SetStance))]
    public static class Patch_Pawn_StanceTracker_SetStance
    {
        public static void Prefix(Pawn_StanceTracker __instance, out Stance __state)
        {
            __state = RunAndGunUtility.AnyActive ? __instance.curStance : null;
        }

        public static void Postfix(Pawn_StanceTracker __instance, Stance newStance, Stance __state)
        {
            if (RunAndGunUtility.AnyActive)
            {
                RunAndGunUtility.NotifyStanceChanged(__instance.pawn, newStance, __state);
            }
        }
    }
}
