using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace VanillaCombatOverhaul
{
    public class CompProperties_Suppression : CompProperties
    {
        public CompProperties_Suppression() => compClass = typeof(CompSuppression);
    }
}
