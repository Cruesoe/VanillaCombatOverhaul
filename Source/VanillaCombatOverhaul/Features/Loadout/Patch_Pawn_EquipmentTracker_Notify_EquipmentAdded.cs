using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.Notify_EquipmentAdded))]
    public static class Patch_Pawn_EquipmentTracker_Notify_EquipmentAdded
    {
        public static void Postfix(Pawn_EquipmentTracker __instance, ThingWithComps eq)
        {
            // Skips sidearm swaps (the stowed primary still decides the ammunition) and pawns generated before the game starts, whose loadout would be created before the starting loadouts.
            if (!LoadoutStockUtility.AmmunitionEnabled || !LoadoutUtility.Enabled || LoadoutUtility.Swapping
                || Current.ProgramState != ProgramState.Playing)
            {
                return;
            }
            var pawn = __instance.pawn;
            if (pawn == null || !pawn.IsColonist || pawn.equipment?.Primary != eq)
            {
                return;
            }
            var comp = LoadoutUtility.CompFor(pawn);
            if (comp?.SwappedPrimary == null)
            {
                LoadoutStockUtility.ApplyWeaponMatch(pawn, comp?.Loadout);
            }
        }
    }
}
