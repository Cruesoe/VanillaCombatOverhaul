using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace VanillaCombatOverhaul
{
    public class RangedArenaResult
    {
        public RangedArenaSpec Spec;
        public List<AssertionResult> Assertions = new List<AssertionResult>();
        public float EquipmentFactor;
        public float WeatherFactor;
        public float AimOnTarget;
        public float MitigatedEquipmentFactor;
        public float ExpectedMitigatedEquipment;
        public float EvasionMultiplier;

        public bool AllAssertionsPassed => Assertions.TrueForAll(a => a.Passed);
    }
}
