using System.Reflection;
using HarmonyLib;
using Verse;

namespace VanillaCombatOverhaul
{
    [StaticConstructorOnStartup]
    public static class TestHarmonyBootstrap
    {
        static TestHarmonyBootstrap()
        {
            new Harmony("cruesoe.vanillacombatoverhaul.tests").PatchAll(Assembly.GetExecutingAssembly());
        }
    }
}
