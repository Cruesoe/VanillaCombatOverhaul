using HarmonyLib;
using RimWorld;
using Verse;

namespace VanillaCombatOverhaul
{
    [HarmonyPatch(typeof(Pawn_DraftController), nameof(Pawn_DraftController.Drafted), MethodType.Setter)]
    public static class Patch_Pawn_DraftController_Drafted
    {
        public static void Postfix(Pawn_DraftController __instance, bool value)
        {
            var comp = __instance.pawn?.TryGetComp<CompHeightTarget>();
            if (comp == null)
            {
                return;
            }
            var keep = VCOMod.Settings?.keepAimBetweenDrafts ?? false;
            if (value)
            {
                comp.OnDrafted(keep);
            }
            else
            {
                comp.OnUndrafted(keep);
            }
        }
    }
}
