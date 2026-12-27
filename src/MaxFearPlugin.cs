using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace MaxFear
{
    [BepInPlugin("copbastard.maxfear", "MaxFear", "1.0.1")]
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
            // A game update can break one feature; the others should still load.
            Try("Dive", () => DiveFeature.Init(Config, harmony));
            Try("Jump and slide", () => Moves.Init(Config, harmony));
            Try("Enemy gunshots", () => EnemyGunshots.Init(Config, harmony));
            fireRate = new FireRateFeature(Config);
            melee = new MeleeFeature(this, Config);
            harmony.CreateClassProcessor(typeof(Keys).GetNestedType("AddActions", System.Reflection.BindingFlags.NonPublic)).Patch();
            Log.LogInfo("MaxFear loaded");
        }

        private static void Try(string feature, System.Action init)
        {
            try { init(); }
            catch (System.Exception e) { Log.LogError(feature + " failed to load: " + e); }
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
