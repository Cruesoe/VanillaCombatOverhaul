using System.Collections.Generic;
using RimWorld;
using Verse;

namespace VanillaCombatOverhaul
{
    public class CompHeightTarget : ThingComp
    {
        private BodyPartHeight targetingMode = BodyPartHeight.Undefined;
        // The choice made while last drafted; it doesn't apply until the pawn is drafted again.
        private BodyPartHeight keptMode = BodyPartHeight.Undefined;

        public Pawn Pawn => parent as Pawn;

        public BodyPartHeight TargetingMode => targetingMode;

        public void SetTargetingMode(BodyPartHeight height) => targetingMode = height;

        public void Reset()
        {
            targetingMode = BodyPartHeight.Undefined;
            keptMode = BodyPartHeight.Undefined;
        }

        public void OnUndrafted(bool keep)
        {
            if (!keep)
            {
                Reset();
            }
            else if (targetingMode != BodyPartHeight.Undefined)
            {
                keptMode = targetingMode;
                targetingMode = BodyPartHeight.Undefined;
            }
        }

        public void OnDrafted(bool keep)
        {
            if (keep && keptMode != BodyPartHeight.Undefined)
            {
                targetingMode = keptMode;
            }
            keptMode = BodyPartHeight.Undefined;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            var settings = VCOMod.Settings;
            if (settings == null || !settings.enableHeightTargeting)
            {
                yield break;
            }
            if (parent.Faction != Faction.OfPlayer)
            {
                yield break;
            }
            if (Pawn != null && !Pawn.Drafted)
            {
                yield break;
            }
            if (!HeightTargetingUtility.CanAimAny(Pawn))
            {
                yield break;
            }

            yield return HeightTargetingUtility.CommandFor(this);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref targetingMode, "vcoHeightTarget", BodyPartHeight.Undefined);
            Scribe_Values.Look(ref keptMode, "vcoKeptHeightTarget", BodyPartHeight.Undefined);
        }
    }
}
