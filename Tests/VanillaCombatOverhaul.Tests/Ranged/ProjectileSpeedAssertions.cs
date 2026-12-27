using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    public static class ProjectileSpeedAssertions
    {
        private const int Distance = 14;

        private static readonly FieldInfo TicksToImpact = AccessTools.Field(typeof(Projectile), "ticksToImpact");

        public static IEnumerable<AssertionResult> MapTests(Map map)
        {
            var scale = VCOMod.Settings.projectileSpeedScale;
            var bullet = DefDatabase<ThingDef>.GetNamed("Bullet_AssaultRifle");
            var defs = DefDatabase<ThingDef>.AllDefs.Where(d => d.projectile != null).ToList();
            try
            {
                ProjectileSpeedUtility.Apply(1f);
                var speeds = defs.Select(d => d.projectile.speed).ToList();
                var normal = FlightTicks(map, bullet);

                ProjectileSpeedUtility.Apply(2f);
                var doubled = defs.Zip(speeds, (d, speed) => d.projectile.speed == speed * 2f).All(same => same);
                var fast = FlightTicks(map, bullet);

                ProjectileSpeedUtility.Apply(0.5f);
                var slow = FlightTicks(map, bullet);

                ProjectileSpeedUtility.Apply(1f);
                var restored = defs.Zip(speeds, (d, speed) => d.projectile.speed == speed).All(same => same);

                yield return Check("the speed setting scales every projectile", doubled, $"{defs.Count} projectiles");
                yield return Check("normal speed restores every projectile exactly", restored, $"{defs.Count} projectiles");
                yield return Check("flight time follows the speed setting",
                    normal > 0 && System.Math.Abs(fast * 2 - normal) <= 1 && System.Math.Abs(slow - normal * 2) <= 1,
                    $"{Distance} cells in {fast}, {normal} and {slow} ticks at x2, x1 and x0.5");
            }
            finally
            {
                ProjectileSpeedUtility.Apply(scale);
            }
        }

        private static int FlightTicks(Map map, ThingDef def)
        {
            var origin = map.Center + IntVec3.West * (Distance / 2);
            var target = origin + IntVec3.East * Distance;
            var projectile = (Projectile)GenSpawn.Spawn(def, origin, map);
            // Launch shifts the destination at random; the same shift keeps the flights comparable.
            Rand.PushState(1);
            projectile.Launch(null, origin.ToVector3Shifted(), target, target, ProjectileHitFlags.None);
            Rand.PopState();
            var ticks = (int)TicksToImpact.GetValue(projectile);
            projectile.Destroy();
            return ticks;
        }

        private static AssertionResult Check(string name, bool passed, string detail) =>
            new AssertionResult { Name = name, Passed = passed, Detail = detail };
    }
}
