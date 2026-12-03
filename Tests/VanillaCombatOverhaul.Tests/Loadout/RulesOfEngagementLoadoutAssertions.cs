using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace VanillaCombatOverhaul
{
    // With Rules of Engagement loaded, VCO's loadouts and sidearms stay off and leave everything to that mod
    public static class RulesOfEngagementLoadoutAssertions
    {
        public static List<AssertionResult> MapTests(Map map)
        {
            var results = new List<AssertionResult>();
            var settings = VCOMod.Settings;
            var rifle = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_AssaultRifle");
            var knife = DefDatabase<ThingDef>.GetNamedSilentFail("MeleeWeapon_Knife");
            var medicine = ThingDefOf.MedicineHerbal;
            var enemyFaction = Find.FactionManager.RandomEnemyFaction(allowNonHumanlike: false);
            if (map == null || settings == null || rifle == null || knife == null || enemyFaction == null)
            {
                results.Add(Check("loadout arena set up", false, "needs a map, weapons and an enemy faction"));
                return results;
            }

            var wasEnabled = settings.enableAutoEquip;
            settings.enableAutoEquip = true;
            var spawned = new List<Thing>();
            try
            {
                results.Add(Check("loadouts and sidearms stay off even when turned on",
                    !LoadoutUtility.Enabled && !LoadoutUtility.SidearmsEnabled && !settings.ActiveXmlFlags().Contains("Loadouts"),
                    $"loadouts {LoadoutUtility.Enabled}, sidearms {LoadoutUtility.SidearmsEnabled}"));

                var pawn = RangedCombatArena.SpawnShooter(map, map.Center + IntVec3.North * 10, 10, rifle);
                spawned.Add(pawn);
                if (pawn == null)
                {
                    results.Add(Check("loadout pawn spawned", false, "could not spawn a colonist"));
                    return results;
                }
                var comp = LoadoutUtility.CompFor(pawn);
                var inventory = pawn.inventory.innerContainer;
                inventory.ClearAndDestroyContents();
                var sidearm = (ThingWithComps)ThingMaker.MakeThing(knife, GenStuff.DefaultStuffFor(knife));
                inventory.TryAdd(sidearm);
                var herbs = ThingMaker.MakeThing(medicine);
                herbs.stackCount = 3;
                inventory.TryAdd(herbs);

                var first = pawn.inventory.FirstUnloadableThing;
                results.Add(Check("unloading is left to the game", first.Thing == sidearm && first.Count == 1,
                    first.Thing == null ? "nothing" : $"{first.Thing.def.defName} x{first.Count}"));

                pawn.drafter.Drafted = true;
                var enemy = PawnGenerator.GeneratePawn(enemyFaction.def.basicMemberKind ?? PawnKindDefOf.Villager, enemyFaction);
                enemy.equipment?.DestroyAllEquipment();
                GenSpawn.Spawn(enemy, pawn.Position + IntVec3.East, map);
                spawned.Add(enemy);
                comp?.CompTickInterval(CompLoadout.CheckIntervalTicks);
                results.Add(Check("VCO doesn't draw a sidearm when a shooter is reached",
                    pawn.equipment.Primary?.def == rifle && comp?.SwappedPrimary == null,
                    pawn.equipment.Primary?.def.defName ?? "empty hands"));
                var buttons = comp?.CompGetGizmosExtra().Count() ?? 0;
                results.Add(Check("VCO shows no sidearm buttons", buttons == 0, $"{buttons} buttons"));
                pawn.drafter.Drafted = false;

                var pile = ThingMaker.MakeThing(medicine);
                pile.stackCount = 5;
                GenPlace.TryPlaceThing(pile, pawn.Position + IntVec3.South * 2, map, ThingPlaceMode.Near);
                spawned.Add(pile);
                JobGiver_Loadout.ResetState();
                var job = new JobGiver_Loadout().TryIssueJobPackage(pawn, default(JobIssueParams)).Job;
                results.Add(Check("VCO gives no job to fetch loadout items", job?.def != JobDefOf.TakeCountToInventory,
                    job == null ? "no job" : $"{job.def.defName} {job.targetA.Thing?.def.defName}"));

                var carry = DefDatabase<PawnColumnDef>.GetNamedSilentFail("Carry");
                results.Add(Check("vanilla's carry column stays visible", carry != null && carry.Worker.VisibleCurrently,
                    carry == null ? "no Carry column" : carry.Worker.VisibleCurrently ? "visible" : "hidden"));
            }
            catch (Exception e)
            {
                results.Add(Check("loadout arena ran", false, e.ToString()));
            }
            finally
            {
                foreach (var thing in spawned)
                {
                    if (thing != null && !thing.Destroyed)
                    {
                        thing.Destroy(DestroyMode.Vanish);
                    }
                }
                settings.enableAutoEquip = wasEnabled;
            }
            return results;
        }

        private static AssertionResult Check(string name, bool passed, string detail) =>
            new AssertionResult { Name = name, Passed = passed, Detail = detail };
    }
}
