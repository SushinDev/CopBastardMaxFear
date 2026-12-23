using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Opsive.UltimateCharacterController.FirstPersonController.Camera.ViewTypes;
using targim.CopBastard;
using UnityEngine;

namespace MaxFear
{
    // The Max Payne style dive: a longer leap, a rolling camera and a landing on the floor.
    internal static class DiveFeature
    {
        internal static ConfigEntry<bool> Enabled, SlowMoEnabled;
        internal static ConfigEntry<float> SideForce, UpForce, AirRoll, AirDrop, ProneRoll, ProneDrop, MinProne, MaxProne, SlowMo;

        // The dive in progress and the camera pose it is blending towards.
        internal static Dive Current;
        internal static float Direction, LandedAt = -1f, Roll, Drop;

        internal static void Init(ConfigFile config, Harmony harmony)
        {
            Enabled = config.Bind("Dive", "Enabled", true, "Turn the dodge on Q and E into a full dive.");
            SideForce = config.Bind("Dive", "SideForceMultiplier", 2.0f, "How far the dive goes, relative to the game's own dodge.");
            UpForce = config.Bind("Dive", "UpForceMultiplier", 1.8f, "How high the dive goes, relative to the game's own dodge.");
            AirRoll = config.Bind("Dive", "AirRoll", 35f, "Camera roll in the air, degrees.");
            AirDrop = config.Bind("Dive", "AirDrop", 0.35f, "How far the view sinks in the air, metres.");
            ProneRoll = config.Bind("Dive", "ProneRoll", 22f, "Camera roll while on the floor, degrees.");
            ProneDrop = config.Bind("Dive", "ProneDrop", 1.15f, "How far the view sinks on the floor, metres.");
            MinProne = config.Bind("Dive", "MinSecondsOnFloor", 0.6f, "Time on the floor after landing.");
            MaxProne = config.Bind("Dive", "MaxSecondsOnFloor", 3f, "Longest time you can stay down by holding the dive key.");
            SlowMoEnabled = config.Bind("DiveSlowMotion", "Enabled", true, "Use the speed below during a dive. Off: the game's own dive slow motion.");
            SlowMo = config.Bind("DiveSlowMotion", "TimeScale", 0.1f, "Game speed during a dive (1 is normal).");

            if (Enabled.Value)
                foreach (var patch in new[] { typeof(DiveStart), typeof(DiveLand), typeof(DiveStayDown), typeof(CameraRoll), typeof(CameraDrop) })
                    harmony.CreateClassProcessor(patch).Patch();
            if (SlowMoEnabled.Value) harmony.CreateClassProcessor(typeof(DiveSlowMotion)).Patch();
        }

        internal static void Update()
        {
            float roll = 0f, drop = 0f;
            if (Current != null && Current.IsActive)
            {
                bool landed = LandedAt >= 0f;
                // Same sign as the game's own lean.
                roll = -Direction * (landed ? ProneRoll.Value : AirRoll.Value);
                drop = landed ? ProneDrop.Value : AirDrop.Value;
            }
            // Scaled time, so the movement slows down with bullet time.
            Roll = Mathf.MoveTowards(Roll, roll, 140f * Time.deltaTime);
            Drop = Mathf.MoveTowards(Drop, drop, (drop > Drop ? 4f : 2.5f) * Time.deltaTime);
        }
    }

    [HarmonyPatch(typeof(Dive), "AbilityStarted")]
    internal static class DiveStart
    {
        // The values set on the character in the scene, before we scale them.
        private static readonly Dictionary<Dive, float[]> Originals = new Dictionary<Dive, float[]>();

        private static void Prefix(Dive __instance, ref float ___m_SideForce, ref float ___m_UpForce,
            ref float ___m_MaxAirborneDuration, ref float ___m_GetUpDuration)
        {
            float[] original;
            if (!Originals.TryGetValue(__instance, out original))
            {
                original = new[] { ___m_SideForce, ___m_UpForce, ___m_MaxAirborneDuration };
                Originals[__instance] = original;
                MaxFearPlugin.Log.LogInfo(string.Format("Game dive values: side={0} up={1} maxAir={2} getUp={3}",
                    ___m_SideForce, ___m_UpForce, ___m_MaxAirborneDuration, ___m_GetUpDuration));
            }
            ___m_SideForce = original[0] * DiveFeature.SideForce.Value;
            ___m_UpForce = original[1] * DiveFeature.UpForce.Value;
            ___m_MaxAirborneDuration = Mathf.Max(original[2], 2.5f);
            ___m_GetUpDuration = DiveFeature.MinProne.Value;
        }

        private static void Postfix(Dive __instance, float ___m_Direction)
        {
            DiveFeature.Current = __instance;
            DiveFeature.Direction = ___m_Direction;
            DiveFeature.LandedAt = -1f;
        }
    }

    [HarmonyPatch(typeof(Dive), "Land")]
    internal static class DiveLand
    {
        private static void Postfix()
        {
            DiveFeature.LandedAt = Time.time;
            // Bullet time covers the flight only, so lying down does not drain the meter.
            SloMotion.SetDiveSlomo(false);
        }
    }

    [HarmonyPatch(typeof(Dive), "Update")]
    internal static class DiveStayDown
    {
        private static void Prefix(ref float ___m_LandTime, float ___m_GetUpDuration, float ___m_Direction)
        {
            if (___m_LandTime == -1f || DiveFeature.LandedAt < 0f) return;
            // Whatever the dive keys are bound to in the controls menu.
            string key = ___m_Direction < 0f ? "DiveLeft" : "DiveRight";
            if (InputBindings.Instance != null && InputBindings.Instance.GetKey(key) && Time.time - DiveFeature.LandedAt < DiveFeature.MaxProne.Value)
                ___m_LandTime = Time.time - ___m_GetUpDuration + 0.05f;
        }
    }

    // The dive and the manual bullet time share one settings asset, so swap the values only while diving.
    [HarmonyPatch(typeof(SloMotion), "Update")]
    internal static class DiveSlowMotion
    {
        private static BulletTimeConfig config;
        private static float timeScale, drain;

        private static void Prefix(BulletTimeConfig ____bulletTime, bool ____diveSlomo)
        {
            if (____bulletTime == null) return;
            if (config != ____bulletTime)
            {
                config = ____bulletTime;
                timeScale = config.timeScale;
                drain = config.drainPerSecond;
            }
            float dive = Mathf.Clamp(DiveFeature.SlowMo.Value, 0.02f, 1f);
            config.timeScale = ____diveSlomo ? dive : timeScale;
            // The meter drains in real time and a slower dive lasts longer, so drain less to match.
            config.drainPerSecond = ____diveSlomo ? drain * dive / timeScale : drain;
        }
    }

    [HarmonyPatch(typeof(FirstPerson), "Rotate")]
    internal static class CameraRoll
    {
        private static void Postfix(ref Quaternion __result)
        {
            if (DiveFeature.Roll != 0f) __result *= Quaternion.Euler(0f, 0f, DiveFeature.Roll);
        }
    }

    [HarmonyPatch(typeof(FirstPerson), "Move")]
    internal static class CameraDrop
    {
        private static void Postfix(ref Vector3 __result)
        {
            if (DiveFeature.Drop != 0f) __result += Vector3.down * DiveFeature.Drop;
        }
    }
}
