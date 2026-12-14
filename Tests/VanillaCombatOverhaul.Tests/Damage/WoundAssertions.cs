using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VanillaCombatOverhaul
{
    public static class WoundAssertions
    {
        public static List<AssertionResult> SelfTests()
        {
            var results = new List<AssertionResult>();
            results.Add(Check(
                "stopping power below 1 fragments",
                ProjectileWoundUtility.KindFor(0.5f) == BulletWoundKind.Fragment,
                ProjectileWoundUtility.KindFor(0.5f).ToString()));
            results.Add(Check(
                "stopping power 1 makes a single wound",
                ProjectileWoundUtility.KindFor(1f) == BulletWoundKind.Single,
                ProjectileWoundUtility.KindFor(1f).ToString()));
            results.Add(Check(
                "stopping power 2 makes a single wound",
                ProjectileWoundUtility.KindFor(2f) == BulletWoundKind.Single,
                ProjectileWoundUtility.KindFor(2f).ToString()));

            results.Add(Check(
                "fragment curve is zero at 0",
                Mathf.Approximately(ProjectileWoundUtility.FragmentTargets.Evaluate(0f), 0f),
                ProjectileWoundUtility.FragmentTargets.Evaluate(0f).ToString("F2")));
            results.Add(Check(
                "fragment curve is 3 at 1",
                Mathf.Approximately(ProjectileWoundUtility.FragmentTargets.Evaluate(1f), 3f),
                ProjectileWoundUtility.FragmentTargets.Evaluate(1f).ToString("F2")));
            foreach (var others in new[] { 1, 3 })
            {
                var hit = ProjectileWoundUtility.HitPartShare(BulletWoundKind.Fragment, others);
                results.Add(Check($"a fragmenting hit with {others} fragments keeps between half and all of the damage",
                    hit >= 0.5f && hit < 1f, $"hit part {hit:F3}"));
            }
            results.Add(Check(
                "a hit with no fragments keeps all its damage",
                Mathf.Approximately(ProjectileWoundUtility.HitPartShare(BulletWoundKind.Fragment, 0), 1f),
                ProjectileWoundUtility.HitPartShare(BulletWoundKind.Fragment, 0).ToString("F3")));
            results.Add(Check(
                "a single wound keeps all its damage on the hit part",
                Mathf.Approximately(ProjectileWoundUtility.HitPartShare(BulletWoundKind.Single, 2), 1f),
                ProjectileWoundUtility.HitPartShare(BulletWoundKind.Single, 2).ToString("F3")));
            results.Add(Check(
                "arrow scratch split is Reloaded's 0.67",
                Mathf.Approximately(ProjectileWoundUtility.ArrowScratchSplit, 0.67f),
                ProjectileWoundUtility.ArrowScratchSplit.ToString("F2")));
            return results;
        }

        /// <summary>Deals each damage type to a spawned pawn's torso and reads the wound counters, so a damage worker that bypasses the wound patch is caught.</summary>
        public static List<AssertionResult> MapTests(Map map)
        {
            var results = new List<AssertionResult>();
            var cases = new[]
            {
                // defName and the wound family it should get: "bullet", "arrow" or none
                ("Bullet", "bullet"),
                ("BulletToxic", "bullet"),          // Biotech's needle gun
                ("Bullet_TraitTox", "bullet"),      // Odyssey unique weapon trait
                ("Bullet_TraitIncendiary", "bullet"),
                ("Arrow", "arrow"),
                ("RangedStab", "arrow"),            // thrown pila, handled by DamageWorker_Stab
                ("Cut", (string)null)
            };
            var cell = map.Center + IntVec3.West * 30;
            foreach (var (defName, family) in cases)
            {
                var def = DefDatabase<DamageDef>.GetNamedSilentFail(defName);
                if (def == null)
                {
                    // DLC damage types are absent without their expansion.
                    continue;
                }
                var bulletKind = ProjectileWoundUtility.IsBulletDef(def);
                var arrowKind = ProjectileWoundUtility.IsArrowDef(def);
                results.Add(Check($"{defName} counts as {family ?? "neither bullet nor arrow"}",
                    bulletKind == (family == "bullet") && arrowKind == (family == "arrow"),
                    $"bullet {bulletKind}, arrow {arrowKind}"));

                var dealt = DealWound(map, cell, def);
                results.Add(Check($"{defName} on a pawn makes {(family == null ? "no special" : family == "arrow" ? "an arrow" : "a bullet")} wound",
                    dealt.bullet == (family == "bullet" ? 1 : 0) && dealt.arrow == (family == "arrow" ? 1 : 0),
                    $"bullet wounds {dealt.bullet}, arrow wounds {dealt.arrow}"));
            }

            // Shotgun (stopping power 3) and sniper rifle (1.5) on a fresh leg: one wound carrying exactly the bullet's damage.
            foreach (var weaponName in new[] { "Gun_PumpShotgun", "Gun_SniperRifle" })
            {
                var weapon = DefDatabase<ThingDef>.GetNamedSilentFail(weaponName);
                if (weapon == null)
                {
                    continue;
                }
                var (wounds, severity, expected) = DealWound(map, cell, weapon, 10f, BodyPartDefOf.Leg);
                results.Add(Check($"{weaponName} bullet on a leg makes one wound of the bullet's damage",
                    wounds == 1 && Mathf.Approximately(severity, expected),
                    $"wounds {wounds}, total {severity:F2} of {expected:F2}"));
            }

            // Assault rifle (stopping power 0.5) into the torso: fragments into the organs never add to the bullet's damage.
            var rifle = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_AssaultRifle");
            if (rifle != null)
            {
                var worst = 0f;
                var detail = "";
                for (var i = 0; i < 8; i++)
                {
                    var (wounds, severity, expected) = DealWound(map, cell, rifle, 10f, null);
                    if (severity - expected > worst || i == 0)
                    {
                        worst = severity - expected;
                        detail = $"wounds {wounds}, total {severity:F2} of {expected:F2}";
                    }
                }
                results.Add(Check("a fragmenting bullet in the torso deals no more than its damage", worst <= 0.01f, detail));
            }
            return results;
        }

        // A null part hits the torso. Expected damage allows for the pawn's incoming damage factor (traits, genes).
        private static (int wounds, float severity, float expected) DealWound(Map map, IntVec3 cell, ThingDef weapon, float damage, BodyPartDef partDef)
        {
            var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist);
            pawn.apparel?.DestroyAll();
            GenSpawn.Spawn(pawn, cell, map);
            try
            {
                var part = partDef == null
                    ? pawn.RaceProps.body.corePart
                    : pawn.RaceProps.body.AllParts.Find(p => p.def == partDef);
                var expected = damage * pawn.GetStatValue(StatDefOf.IncomingDamageFactor);
                var before = Injuries(pawn);
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Bullet, damage, 0f, -1f, null, part, weapon));
                var after = Injuries(pawn);
                return (after.wounds - before.wounds, after.severity - before.severity, expected);
            }
            finally
            {
                if (!pawn.Destroyed)
                {
                    pawn.Destroy(DestroyMode.Vanish);
                }
            }
        }

        private static (long bullet, long arrow) DealWound(Map map, IntVec3 cell, DamageDef def)
        {
            var pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist);
            pawn.apparel?.DestroyAll();
            GenSpawn.Spawn(pawn, cell, map);
            try
            {
                var before = VCODiagnostics.SnapshotCounters();
                var torso = pawn.RaceProps.body.corePart;
                pawn.TakeDamage(new DamageInfo(def, 5f, 0f, -1f, null, torso));
                var after = VCODiagnostics.SnapshotCounters();
                return (Increase(before, after, "wound.bullet."), Increase(before, after, "wound.arrow."));
            }
            finally
            {
                if (!pawn.Destroyed)
                {
                    pawn.Destroy(DestroyMode.Vanish);
                }
            }
        }

        private static (int wounds, float severity) Injuries(Pawn pawn)
        {
            var wounds = 0;
            var severity = 0f;
            foreach (var hediff in pawn.health.hediffSet.hediffs)
            {
                if (hediff is Hediff_Injury injury)
                {
                    wounds++;
                    severity += injury.Severity;
                }
            }
            return (wounds, severity);
        }

        private static long Increase(Dictionary<string, long> before, Dictionary<string, long> after, string prefix)
        {
            long total = 0;
            foreach (var entry in after)
            {
                if (entry.Key.StartsWith(prefix))
                {
                    before.TryGetValue(entry.Key, out var earlier);
                    total += entry.Value - earlier;
                }
            }
            return total;
        }

        private static AssertionResult Check(string name, bool passed, string detail) =>
            new AssertionResult { Name = name, Passed = passed, Detail = detail };
    }
}
