using System.Reflection;
using HarmonyLib;

namespace VanillaCombatOverhaul
{
    /// <summary>Vehicle Framework only: changes the rating only inside its armor check, so its health tab still shows the real armor.</summary>
    [HarmonyPatch]
    public static class Patch_VehicleComponent_ArmorRating
    {
        public static bool Prepare() => VehicleArmorCheck.FrameworkActive && TargetMethod() != null;

        public static MethodBase TargetMethod() => AccessTools.Method("Vehicles.VehicleComponent:ArmorRating");

        public static void Postfix(ref float __result)
        {
            if (VehicleArmorCheck.Running)
            {
                __result = AdvancedArmorUtility.StretchRatingAgainst(__result, VehicleArmorCheck.Penetration);
            }
        }
    }
}
