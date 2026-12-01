using System.Reflection;
using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    /// <summary>Vehicle Framework only: its component armor check gets the same stretched leftover as pawn armor.</summary>
    [HarmonyPatch]
    public static class Patch_VehicleComponent_ReduceDamageFromArmor
    {
        public static bool Prepare() => VehicleArmorCheck.FrameworkActive && TargetMethod() != null;

        public static MethodBase TargetMethod() => AccessTools.Method("Vehicles.VehicleComponent:ReduceDamageFromArmor");

        public static void Prefix(ref DamageInfo dinfo) => VehicleArmorCheck.Begin(dinfo.ArmorPenetrationInt);

        public static void Finalizer() => VehicleArmorCheck.End();
    }
}
