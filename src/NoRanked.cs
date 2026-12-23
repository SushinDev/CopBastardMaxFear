using HarmonyLib;
using targim.CopBastard;

namespace MaxFear
{
    // Keeps modded play off every online leaderboard. Deliberately has no setting.
    internal static class NoRanked
    {
        internal static void Init(Harmony harmony)
        {
            harmony.CreateClassProcessor(typeof(AlwaysUnsafe)).Patch();
        }

        // The game's own switch for cheat-enabled sessions: runs are marked ineligible
        // and both upload paths refuse to send. Reading the leaderboards still works.
        [HarmonyPatch(typeof(CheatConfig), "RankingUnsafe", MethodType.Getter)]
        private static class AlwaysUnsafe
        {
            private static void Postfix(ref bool __result)
            {
                __result = true;
            }
        }
    }
}
