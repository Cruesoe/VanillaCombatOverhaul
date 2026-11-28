using System.Collections.Generic;

namespace VanillaCombatOverhaul
{
    public class MeleeArenaResult
    {
        public MeleeArenaSpec Spec;
        public Dictionary<string, long> Counters = new Dictionary<string, long>();
        public Dictionary<string, VCODiagnostics.Reading> Readings = new Dictionary<string, VCODiagnostics.Reading>();
        public List<AssertionResult> Assertions = new List<AssertionResult>();
        public int PawnsSpawned;
        public int AttackersSpawned;
        public int DefendersSpawned;
        public int PawnsDied;

        public long Counter(string key)
        {
            Counters.TryGetValue(key, out var v);
            return v;
        }

        public double ReadingAverage(string key) =>
            Readings.TryGetValue(key, out var r) ? r.Average : 0d;

        public bool AllAssertionsPassed => !Assertions.Exists(a => !a.Passed);
    }
}
