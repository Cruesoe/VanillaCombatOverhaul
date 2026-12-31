using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VanillaCombatOverhaul
{
    public static class WeaponScoreUtility
    {
        // Every weapon on the map is scored for every colonist; weapon stats only change with condition or quality.
        private const int StatCacheTicks = 250;

        private static readonly Dictionary<ThingDef, VerbProperties> RangedVerbs = new Dictionary<ThingDef, VerbProperties>();
        private static StatDef meleePenetrationStat;
        private static bool meleePenetrationResolved;

        private static StatDef MeleePenetrationStat
        {
            get
            {
                if (!meleePenetrationResolved)
                {
                    meleePenetrationStat = DefDatabase<StatDef>.GetNamedSilentFail("MeleeWeapon_AverageArmorPenetration");
                    meleePenetrationResolved = true;
                }
                return meleePenetrationStat;
            }
        }

        /// <summary>Null for melee weapons; cached per def.</summary>
        public static VerbProperties RangedVerbFor(ThingDef def)
        {
            if (!RangedVerbs.TryGetValue(def, out var verb))
            {
                verb = def.Verbs?.Find(v => v.isPrimary && v.LaunchesProjectile) ?? def.Verbs?.Find(v => v.LaunchesProjectile);
                RangedVerbs[def] = verb;
            }
            return verb;
        }

        public static float Score(Thing weapon, Pawn pawn)
        {
            if (weapon?.def == null || pawn == null)
            {
                return 0f;
            }

            var rangedVerb = RangedVerbFor(weapon.def);
            var ranged = rangedVerb != null;
            var raw = ranged ? RangedScore(weapon, rangedVerb) : MeleeScore(weapon);
            if (raw <= 0f)
            {
                return 0f;
            }

            var skill = pawn.skills?.GetSkill(ranged ? SkillDefOf.Shooting : SkillDefOf.Melee)?.Level ?? 0;
            var otherSkill = pawn.skills?.GetSkill(ranged ? SkillDefOf.Melee : SkillDefOf.Shooting)?.Level ?? 0;
            var skillMultiplier = SkillMultiplier(skill, otherSkill);
            var condition = weapon.def.useHitPoints
                ? 0.75f + 0.25f * Mathf.Clamp01(weapon.HitPoints / (float)Math.Max(weapon.MaxHitPoints, 1))
                : 1f;

            if (ranged && pawn.workSettings?.WorkIsActive(WorkTypeDefOf.Hunting) == true)
            {
                skillMultiplier *= 1.15f;
            }
            return raw * skillMultiplier * condition;
        }

        public static float RangedScore(Thing weapon, VerbProperties verb)
        {
            var projectile = verb?.defaultProjectile?.projectile;
            if (projectile == null)
            {
                return 0f;
            }
            var burst = Math.Max(verb.burstShotCount, 1);
            var damage = projectile.GetDamageAmount(weapon);
            var penetration = Mathf.Max(0f, projectile.GetArmorPenetration(weapon));
            var cycle = Mathf.Max(0.1f,
                verb.warmupTime + (burst - 1) * verb.ticksBetweenBurstShots / 60f
                + weapon.GetStatValue(StatDefOf.RangedWeapon_Cooldown, true, StatCacheTicks));
            var accuracy = 0.2f * verb.accuracyShort
                         + 0.45f * verb.accuracyMedium
                         + 0.35f * verb.accuracyLong;
            return RangedScore(damage, burst, cycle, accuracy, penetration);
        }

        public static float MeleeScore(Thing weapon)
        {
            var penetrationDef = MeleePenetrationStat;
            // The game includes the holder's own melee modifiers in an equipped weapon's stats, but a weapon on the ground has none.
            var holder = (weapon.ParentHolder as Pawn_EquipmentTracker)?.pawn;
            if (holder != null)
            {
                var heldDps = weapon.GetStatValue(StatDefOf.MeleeWeapon_AverageDPS);
                var heldPenetration = penetrationDef == null ? 0f : weapon.GetStatValue(penetrationDef);
                return MeleeScore(
                    WithoutHolder(heldDps, AverageDps(weapon, holder), AverageDps(weapon, null)),
                    WithoutHolder(heldPenetration, AveragePenetration(weapon, holder), AveragePenetration(weapon, null)));
            }
            var dps = weapon.GetStatValue(StatDefOf.MeleeWeapon_AverageDPS, true, StatCacheTicks);
            var penetration = penetrationDef == null ? 0f : weapon.GetStatValue(penetrationDef, true, StatCacheTicks);
            return MeleeScore(dps, penetration);
        }

        private static float MeleeScore(float dps, float penetration) => dps * (1f + Mathf.Max(0f, penetration));

        /// <summary>Rescales a held weapon's stat to what it would be on the ground, keeping any other mod's changes to the stat.</summary>
        public static float WithoutHolder(float stat, float heldAverage, float unheldAverage) =>
            heldAverage > 0f ? stat * unheldAverage / heldAverage : unheldAverage;

        private static float AverageDps(Thing weapon, Pawn holder)
        {
            var cooldown = MeleeAverage(weapon, holder, v => v.verbProps.AdjustedCooldown(v.tool, holder, weapon));
            return cooldown <= 0f
                ? 0f
                : MeleeAverage(weapon, holder, v => v.verbProps.AdjustedMeleeDamageAmount(v.tool, holder, weapon, null)) / cooldown;
        }

        private static float AveragePenetration(Thing weapon, Pawn holder) =>
            MeleeAverage(weapon, holder, v => v.verbProps.AdjustedArmorPenetration(v.tool, holder, weapon, null));

        private static float MeleeAverage(Thing weapon, Pawn holder, Func<VerbUtility.VerbPropertiesWithSource, float> value)
        {
            var total = 0f;
            var totalWeight = 0f;
            foreach (var verb in VerbUtility.GetAllVerbProperties(weapon.def.Verbs, weapon.def.tools))
            {
                if (!verb.verbProps.IsMeleeAttack)
                {
                    continue;
                }
                var weight = verb.verbProps.AdjustedMeleeSelectionWeight(verb.tool, holder, weapon, null, false);
                total += weight * value(verb);
                totalWeight += weight;
            }
            return totalWeight > 0f ? total / totalWeight : 0f;
        }

        public static float RangedScore(float damage, int burst, float cycleSeconds,
            float accuracy, float penetration)
        {
            return Mathf.Max(0f, damage) * Mathf.Max(1, burst) / Mathf.Max(0.1f, cycleSeconds)
                   * Mathf.Max(accuracy, 0.05f) * (1f + Mathf.Max(0f, penetration));
        }

        public static float SkillMultiplier(int relevantSkill, int otherSkill)
        {
            var aptitude = 0.75f + Mathf.Clamp(relevantSkill, 0, 20) / 40f;
            var preference = Mathf.Clamp(1f + (relevantSkill - otherSkill) * 0.02f, 0.8f, 1.2f);
            return aptitude * preference;
        }

        public static bool IsUpgrade(float currentScore, float candidateScore,
            float requiredRatio, bool currentAllowed)
        {
            var requiredScore = currentScore * Mathf.Max(requiredRatio, 1f);
            var comparisonTolerance = Mathf.Max(1f, Mathf.Abs(requiredScore)) * 0.000001f;
            return candidateScore > 0f
                   && (!currentAllowed || currentScore <= 0f
                       || candidateScore >= requiredScore - comparisonTolerance);
        }
    }
}
