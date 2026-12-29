using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace VanillaCombatOverhaul
{
    /// <summary>Scales the speed in every projectile def, which the game and other mods read for flight time and shield checks.</summary>
    [StaticConstructorOnStartup]
    public static class ProjectileSpeedUtility
    {
        private static readonly Dictionary<ThingDef, float> OriginalSpeeds = new Dictionary<ThingDef, float>();

        private static float applied = 1f;

        static ProjectileSpeedUtility()
        {
            foreach (var def in DefDatabase<ThingDef>.AllDefs)
            {
                if (def.projectile != null)
                {
                    OriginalSpeeds[def] = def.projectile.speed;
                }
            }
            Apply(VCOMod.Settings?.projectileSpeedScale ?? 1f);
        }

        public static void Apply(float scale)
        {
            if (Mathf.Approximately(scale, applied))
            {
                return;
            }
            applied = scale;
            foreach (var pair in OriginalSpeeds)
            {
                pair.Key.projectile.speed = pair.Value * scale;
            }
        }
    }
}
