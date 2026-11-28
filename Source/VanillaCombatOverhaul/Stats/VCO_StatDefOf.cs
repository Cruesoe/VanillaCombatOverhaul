using RimWorld;
using Verse;

namespace VanillaCombatOverhaul
{
    [DefOf]
    public static class VCO_StatDefOf
    {
        public static StatDef VCO_ParryChance;

        public static StatDef VCO_AccuracyMitigation;

        public static StatDef VCO_Evasion;

        public static StatDef VCO_Suppressability;

        static VCO_StatDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(VCO_StatDefOf));
        }
    }
}
