using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace VanillaCombatOverhaul
{
    // Rules of Engagement's dual wield; runs only when that mod is loaded
    public static class DualWieldAssertions
    {
        private const int AttackTicks = 1500;
        private const int EnemyDistance = 8;

        private static readonly Type CompArsenalType = AccessTools.TypeByName("AsuRim.Armoury.CompArsenal");

        public static bool Available => CompArsenalType != null;

        public static List<AssertionResult> MapTests(Map map)
        {
            var results = new List<AssertionResult>();
            if (!Available)
            {
                return results;
            }
            var settings = VCOMod.Settings;
            var pistol = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_Autopistol");
            var enemyFaction = Find.FactionManager.RandomEnemyFaction(allowNonHumanlike: false);
            if (map == null || settings == null || pistol == null || enemyFaction == null)
            {
                results.Add(Check("dual wield arena set up", false, "needs a map, the autopistol and an enemy faction"));
                return results;
            }

            var variants = new List<(string Label, Action<VCOSettings, bool> Set)>
            {
                ("all features on", null),
                ("fire modes off", (s, v) => s.enableFireModes = v),
                ("run and gun off", (s, v) => s.enableRunAndGun = v),
                ("suppression off", (s, v) => s.enableSuppression = v),
                ("bullet worker off", (s, v) => s.enableBulletWorker = v),
                ("advanced accuracy off", (s, v) => s.enableAdvancedAccuracy = v),
                ("firing arc off", (s, v) => s.enableFiringArc = v),
                ("point blank off", (s, v) => s.enablePointBlank = v),
                ("auto equip off", (s, v) => { s.enableAutoEquip = v; s.enableAutoPrimary = v; }),
            };
            foreach (var variant in variants)
            {
                variant.Set?.Invoke(settings, false);
                try
                {
                    var shots = Run(map, pistol, enemyFaction, out var detail);
                    results.Add(Check($"off-hand pistol fires as often as the main hand ({variant.Label})",
                        detail == null && shots.OffHand > 0 && shots.OffHand * 2 >= shots.MainHand,
                        detail ?? $"main hand {shots.MainHand} shots, off hand {shots.OffHand} shots in {AttackTicks} ticks"));
                    if (variant.Set == null)
                    {
                        // Shots on the same tick fly together, so the two bullets can look like one
                        results.Add(Check("both hands fire on the same tick", detail == null && shots.OffHand > 0 && shots.SameTick == shots.OffHand,
                            detail ?? $"{shots.SameTick} of {shots.OffHand} off-hand shots on a main-hand tick"));
                    }
                }
                catch (Exception e)
                {
                    results.Add(Check($"dual wield arena ran ({variant.Label})", false, e.ToString()));
                }
                finally
                {
                    variant.Set?.Invoke(settings, true);
                }
            }
            return results;
        }

        private struct Shots
        {
            public int MainHand;
            public int OffHand;
            public int SameTick;
        }

        private static Shots Run(Map map, ThingDef pistol, Faction enemyFaction, out string detail)
        {
            detail = null;
            var shots = new Shots();
            var spawned = new List<Pawn>();
            try
            {
                var origin = map.Center + IntVec3.South * 20 + IntVec3.West * 10;
                var shooter = RangedCombatArena.SpawnShooter(map, origin, 10, pistol);
                var enemy = SpawnHostile(map, origin + IntVec3.East * EnemyDistance, enemyFaction);
                spawned.Add(shooter);
                spawned.Add(enemy);
                if (shooter?.drafter == null || enemy == null)
                {
                    detail = "could not spawn the pawns";
                    return shots;
                }

                var arsenal = AccessTools.Method(CompArsenalType, "For").Invoke(null, new object[] { shooter });
                var offHand = (ThingWithComps)ThingMaker.MakeThing(pistol);
                if (arsenal == null || !(bool)AccessTools.Method(CompArsenalType, "SetOffHand").Invoke(arsenal, new object[] { offHand }))
                {
                    detail = "Rules of Engagement did not take the off-hand pistol";
                    return shots;
                }
                var mainVerb = shooter.equipment.PrimaryEq.PrimaryVerb;
                var offVerb = offHand.GetComp<CompEquippable>().PrimaryVerb;

                enemy.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 99999), JobCondition.InterruptForced);
                shooter.drafter.Drafted = true;
                shooter.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackStatic, enemy));

                int lastMain = mainVerb.LastShotTick;
                int lastOff = offVerb.LastShotTick;
                for (var tick = 0; tick < AttackTicks; tick++)
                {
                    // Kept alive and standing so the attack never ends early
                    enemy.health.RemoveAllHediffs();
                    Find.TickManager.DoSingleTick();
                    if (mainVerb.LastShotTick != lastMain)
                    {
                        lastMain = mainVerb.LastShotTick;
                        shots.MainHand++;
                    }
                    if (offVerb.LastShotTick != lastOff)
                    {
                        lastOff = offVerb.LastShotTick;
                        shots.OffHand++;
                        if (lastOff == lastMain)
                        {
                            shots.SameTick++;
                        }
                    }
                    if (shooter.CurJobDef != JobDefOf.AttackStatic && !enemy.Dead)
                    {
                        shooter.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackStatic, enemy));
                    }
                }
                return shots;
            }
            finally
            {
                foreach (var pawn in spawned)
                {
                    if (pawn != null && !pawn.Destroyed)
                    {
                        pawn.Destroy(DestroyMode.Vanish);
                    }
                }
            }
        }

        private static Pawn SpawnHostile(Map map, IntVec3 cell, Faction faction)
        {
            var kind = faction.def.basicMemberKind ?? PawnKindDefOf.Villager;
            var pawn = PawnGenerator.GeneratePawn(kind, faction);
            pawn.health.RemoveAllHediffs();
            pawn.equipment?.DestroyAllEquipment();
            pawn.apparel?.DestroyAll();
            GenSpawn.Spawn(pawn, cell, map);
            return pawn;
        }

        private static AssertionResult Check(string name, bool passed, string detail) =>
            new AssertionResult { Name = name, Passed = passed, Detail = detail };
    }
}
