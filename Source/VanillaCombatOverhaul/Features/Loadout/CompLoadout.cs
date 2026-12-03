using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace VanillaCombatOverhaul
{
    public class CompLoadout : ThingComp
    {
        public const int CheckIntervalTicks = 30;
        public const int StockIntervalTicks = 250;
        public const int CalmChecksBeforeSwapBack = 4;
        // Any value other than -1 groups the switch button across pawns whatever its icon.
        private const int SwitchToMeleeGroup = 76_430_101;
        private const int SwitchToRangedGroup = 76_430_102;

        private LoadoutPolicy loadout;
        // The loadout whose stock was last written to the pawn's carry settings.
        private LoadoutPolicy stockApplied;
        private ThingWithComps swappedPrimary;
        private ThingWithComps lockedSidearm;
        private bool autoSwapped;
        private int calmChecks;

        public Pawn Pawn => parent as Pawn;

        public LoadoutPolicy Loadout
        {
            get => loadout ??= AutoEquipPolicyComponent.Current?.DefaultLoadout();
            set => loadout = value;
        }

        public bool HasAssignedLoadout(LoadoutPolicy policy) => loadout == policy;

        public void Notify_LoadoutDeleted(LoadoutPolicy policy)
        {
            if (loadout == policy)
            {
                loadout = null;
            }
            if (stockApplied == policy)
            {
                stockApplied = null;
            }
        }

        public ThingWithComps SwappedPrimary => swappedPrimary;

        /// <summary>The sidearm the player chose, kept over any better one.</summary>
        public ThingWithComps LockedSidearm
        {
            get
            {
                if (lockedSidearm != null && !LockStillHolds(lockedSidearm))
                {
                    lockedSidearm = null;
                }
                return lockedSidearm;
            }
            set => lockedSidearm = value;
        }

        /// <summary>False once the weapon is destroyed, wielded or carried by another pawn (outside a shared caravan), or held off-map by something other than a pawn.</summary>
        private bool LockStillHolds(ThingWithComps weapon)
        {
            if (weapon.Destroyed)
            {
                return false;
            }
            var holder = weapon.ParentHolder is Pawn_EquipmentTracker equipment ? equipment.pawn
                : weapon.ParentHolder is Pawn_InventoryTracker inventory ? inventory.pawn
                : null;
            if (holder != null)
            {
                return holder == Pawn || (holder.Faction == Faction.OfPlayer && holder.IsCaravanMember()
                                          && holder.GetCaravan() == Pawn?.GetCaravan());
            }
            return weapon.MapHeld != null;
        }

        public override void CompTickInterval(int delta)
        {
            var pawn = Pawn;
            if (pawn == null)
            {
                return;
            }
            // Stock is written once per loadout assigned (including the default for new colonists), not repeatedly.
            if (LoadoutUtility.Enabled && pawn.IsColonist && parent.IsHashIntervalTick(StockIntervalTicks, delta)
                && stockApplied != Loadout)
            {
                LoadoutStockUtility.Apply(pawn, Loadout);
                stockApplied = Loadout;
            }
            if (!parent.IsHashIntervalTick(CheckIntervalTicks, delta))
            {
                return;
            }
            // Sidearms switched off with a primary still stowed: put the primary back in hand.
            if (!LoadoutUtility.SidearmsEnabled)
            {
                if (swappedPrimary != null && pawn.inventory != null
                    && (!pawn.inventory.innerContainer.Contains(swappedPrimary) || LoadoutUtility.Swap(pawn, swappedPrimary)))
                {
                    ClearSwap();
                }
                return;
            }
            if (!pawn.Spawned || pawn.Downed || pawn.InMentalState || !pawn.IsColonistPlayerControlled
                || LoadoutUtility.SwitchingByOtherMod)
            {
                return;
            }
            if (swappedPrimary != null)
            {
                UpdateSwapBack(pawn);
            }
            else
            {
                UpdateSwapToSidearm(pawn);
            }
        }

        private void UpdateSwapToSidearm(Pawn pawn)
        {
            var policy = Loadout;
            var primary = pawn.equipment?.Primary;
            if (policy == null || !(policy.carrySidearm || LockedSidearm != null) || !LoadoutUtility.IsRanged(primary)
                || !InCombat(pawn))
            {
                return;
            }
            if (!OrderedMelee(pawn) && (!LoadoutUtility.AdjacentThreat(pawn) || LoadoutUtility.KeepsGunUpClose(pawn)))
            {
                return;
            }
            var sidearm = LoadoutUtility.CarriedSidearm(pawn);
            if (sidearm != null && LoadoutUtility.Swap(pawn, sidearm))
            {
                swappedPrimary = primary;
                autoSwapped = true;
                calmChecks = 0;
            }
        }

        private void UpdateSwapBack(Pawn pawn)
        {
            if (!pawn.inventory.innerContainer.Contains(swappedPrimary))
            {
                ClearSwap();
                return;
            }
            // A sidearm the player chose stays in hand until they switch back or undraft.
            if (pawn.Drafted && !autoSwapped)
            {
                return;
            }
            if (LoadoutUtility.AdjacentThreat(pawn) || OrderedMelee(pawn))
            {
                calmChecks = 0;
                return;
            }
            if (pawn.Drafted && ++calmChecks < CalmChecksBeforeSwapBack)
            {
                return;
            }
            if (LoadoutUtility.Swap(pawn, swappedPrimary))
            {
                ClearSwap();
            }
        }

        private void ClearSwap()
        {
            swappedPrimary = null;
            autoSwapped = false;
            calmChecks = 0;
        }

        /// <summary>A melee attack the player ordered, on any target: a door, a downed pawn or a building as well as a standing enemy.</summary>
        private static bool OrderedMelee(Pawn pawn) => pawn.CurJobDef == JobDefOf.AttackMelee && pawn.CurJob.playerForced;

        private static bool InCombat(Pawn pawn)
        {
            if (pawn.Drafted)
            {
                return true;
            }
            var job = pawn.CurJobDef;
            return job == JobDefOf.AttackMelee || job == JobDefOf.AttackStatic || job == JobDefOf.Wait_Combat;
        }

        public void ToggleSidearm()
        {
            var pawn = Pawn;
            if (pawn == null)
            {
                return;
            }
            if (swappedPrimary != null)
            {
                if (LoadoutUtility.Swap(pawn, swappedPrimary))
                {
                    ClearSwap();
                }
                return;
            }
            var primary = pawn.equipment?.Primary;
            var sidearm = LoadoutUtility.CarriedSidearm(pawn);
            if (sidearm != null && LoadoutUtility.Swap(pawn, sidearm))
            {
                swappedPrimary = primary;
                autoSwapped = false;
                calmChecks = 0;
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            var pawn = Pawn;
            if (!LoadoutUtility.SidearmsEnabled || pawn == null || !pawn.IsColonistPlayerControlled)
            {
                yield break;
            }
            var locked = LockedSidearm;
            if (locked != null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "VCO_Loadout_ReleaseSidearm".Translate(),
                    defaultDesc = "VCO_Loadout_ReleaseSidearm_Tip".Translate(locked.LabelShortCap),
                    icon = locked.def.uiIcon,
                    iconAngle = locked.def.uiIconAngle,
                    action = () => LockedSidearm = null
                };
            }
            if (!pawn.Drafted)
            {
                yield break;
            }
            var target = swappedPrimary ?? LoadoutUtility.CarriedSidearm(pawn);
            if (target == null || (swappedPrimary == null && pawn.equipment?.Primary != null
                                   && !LoadoutUtility.IsRanged(pawn.equipment.Primary)))
            {
                yield break;
            }
            var toMelee = LoadoutUtility.IsMelee(target);
            yield return new Command_Action
            {
                defaultLabel = toMelee ? "VCO_Loadout_SwitchMelee".Translate() : "VCO_Loadout_SwitchRanged".Translate(),
                defaultDesc = "VCO_Loadout_Switch_Tip".Translate(),
                icon = target.def.uiIcon,
                iconAngle = target.def.uiIconAngle,
                groupKeyIgnoreContent = toMelee ? SwitchToMeleeGroup : SwitchToRangedGroup,
                action = ToggleSidearm
            };
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref loadout, "vcoLoadout");
            Scribe_References.Look(ref stockApplied, "vcoStockApplied");
            Scribe_References.Look(ref swappedPrimary, "vcoSwappedPrimary");
            Scribe_References.Look(ref lockedSidearm, "vcoLockedSidearm");
            Scribe_Values.Look(ref autoSwapped, "vcoAutoSwapped", false);
            Scribe_Values.Look(ref calmChecks, "vcoCalmChecks", 0);
        }
    }
}
