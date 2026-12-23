using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace MaxFear
{
    [BepInPlugin("copbastard.maxfear", "MaxFear", "1.0.0")]
    public class MaxFearPlugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        private FireRateFeature fireRate;
        private MeleeFeature melee;

        private void Awake()
        {
            Log = Logger;
            var harmony = new Harmony("copbastard.maxfear");
            // First, so that scores stay blocked even if a later part fails to load.
            NoRanked.Init(harmony);
            DiveFeature.Init(Config, harmony);
            Moves.Init(Config, harmony);
            fireRate = new FireRateFeature(Config);
            melee = new MeleeFeature(this, Config);
            harmony.CreateClassProcessor(typeof(Keys).GetNestedType("AddActions", System.Reflection.BindingFlags.NonPublic)).Patch();
            Log.LogInfo("MaxFear loaded");
        }

        private void Update()
        {
            DiveFeature.Update();
            Moves.Update();
            melee.Update();
        }

        private void LateUpdate()
        {
            melee.LateUpdate();
            fireRate.LateUpdate();
        }
    }
}
