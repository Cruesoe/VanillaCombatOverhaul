using Verse;

namespace VanillaCombatOverhaul
{
    /// <summary>Set for the length of one Vehicle Framework component armor check.</summary>
    public static class VehicleArmorCheck
    {
        public static readonly bool FrameworkActive = ModsConfig.IsActive("SmashPhil.VehicleFramework");

        public static bool Running { get; private set; }

        public static float Penetration { get; private set; }

        public static void Begin(float penetration)
        {
            Running = true;
            Penetration = penetration;
        }

        public static void End()
        {
            Running = false;
            Penetration = 0f;
        }
    }
}
