using RimWorld;
using Verse;

namespace VanillaCombatOverhaul
{
    public class StatPart_SuppressionAimTime : StatPart
    {
        public override void TransformValue(StatRequest req, ref float val)
        {
            var level = SuppressionUtility.LevelOf(req.Thing as Pawn);
            if (level >= SuppressionUtility.SuppressedLevel)
            {
                val *= SuppressionUtility.AimTimeFor(level);
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            var level = SuppressionUtility.LevelOf(req.Thing as Pawn);
            if (level < SuppressionUtility.SuppressedLevel)
            {
                return null;
            }
            return "VCO_StatPart_Suppressed".Translate() + ": x" + SuppressionUtility.AimTimeFor(level).ToStringPercent();
        }
    }
}
