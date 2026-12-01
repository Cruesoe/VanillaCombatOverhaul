namespace VanillaCombatOverhaul
{
    public class AssertionResult
    {
        public string Name;
        public bool Passed;
        public string Detail;

        public override string ToString() => (Passed ? "PASS  " : "FAIL  ") + Name + "  " + Detail;
    }
}
