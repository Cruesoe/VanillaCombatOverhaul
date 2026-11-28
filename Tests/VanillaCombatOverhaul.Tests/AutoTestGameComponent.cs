using Verse;

namespace VanillaCombatOverhaul
{
    public class AutoTestGameComponent : GameComponent
    {
        public AutoTestGameComponent(Game game)
        {
        }

        public override void FinalizeInit()
        {
            if (!AutoTest.Requested)
            {
                return;
            }

            Log.Message("[VCO] Map ready; queueing autotest run.");

            LongEventHandler.ExecuteWhenFinished(delegate
            {
                var map = Find.CurrentMap;
                if (map == null)
                {
                    Log.Error("[VCO] Autotest reached FinalizeInit but no current map exists.");
                    Root.Shutdown();
                    return;
                }
                AutoTest.RunAndExit(map);
            });
        }
    }
}
