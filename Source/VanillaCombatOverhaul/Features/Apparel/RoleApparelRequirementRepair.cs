using System.Linq;
using RimWorld;
using Verse;

namespace VanillaCombatOverhaul
{
    /// <summary>Saved roles keep their own copy of each apparel requirement, so on a save made before the apparel coverage changes a mask the role requires no longer matches its body part groups; those groups are added on load.</summary>
    public class RoleApparelRequirementRepair : GameComponent
    {
        public RoleApparelRequirementRepair(Game game)
        {
        }

        public override void LoadedGame()
        {
            if (!ModsConfig.IdeologyActive || Find.IdeoManager == null)
            {
                return;
            }
            foreach (var ideo in Find.IdeoManager.IdeosListForReading)
            {
                foreach (var role in ideo.RolesListForReading)
                {
                    if (role.apparelRequirements == null)
                    {
                        continue;
                    }
                    foreach (var preceptRequirement in role.apparelRequirements)
                    {
                        Repair(preceptRequirement?.requirement);
                    }
                }
            }
        }

        private static void Repair(ApparelRequirement requirement)
        {
            if (requirement?.requiredDefs == null || requirement.bodyPartGroupsMatchAny == null)
            {
                return;
            }
            foreach (var def in requirement.requiredDefs)
            {
                var groups = def?.apparel?.bodyPartGroups;
                if (groups == null || groups.Count == 0 || groups.Any(requirement.bodyPartGroupsMatchAny.Contains))
                {
                    continue;
                }
                foreach (var group in groups)
                {
                    requirement.bodyPartGroupsMatchAny.Add(group);
                }
            }
        }
    }
}
