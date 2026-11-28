using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace VanillaCombatOverhaul
{
    public class CompProperties_Loadout : CompProperties
    {
        public CompProperties_Loadout() => compClass = typeof(CompLoadout);
    }
}
