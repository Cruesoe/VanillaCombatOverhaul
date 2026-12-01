using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VanillaCombatOverhaul
{
    public class RangedArenaSpec
    {
        public string label = "default";
        public int shooterSkill = 10;
        public string weaponDef = "Gun_BoltActionRifle";
        public int distance = 25;
        public bool targetMoving = false;
        public int seed = 0;
    }
}
