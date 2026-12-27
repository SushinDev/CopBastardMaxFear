using BepInEx.Configuration;
using HarmonyLib;
using Opsive.UltimateCharacterController.Character;
using Opsive.UltimateCharacterController.FirstPersonController.Camera.ViewTypes;
using targim.CopBastard;
using UnityEngine;

namespace MaxFear
{
    // The Max Payne style dive: a leap, a rolling camera and a landing on the floor. It replaces the
    // game's own dive ability and is moved by the same movement step as jumping and sliding.
    internal static class DiveFeature
    {
        internal static ConfigEntry<bool> Enabled, SlowMoEnabled;
        internal static ConfigEntry<float> Distance, Height, AirRoll, AirDrop, ProneRoll, ProneDrop, MinProne, MaxProne;

        internal static bool Active;
        internal static float Roll, Drop;

        private const float Gravity = 9.8f;
        private static Vector3 direction;
        // -1 left, 1 right, 0 forwards or backwards.
        private static float side, time, height, launch, speed, landedAt;
        private static string key;

        internal static void Init(ConfigFile config, Harmony harmony)
        {
            Enabled = config.Bind("Dive", "Enabled", true, "Turn the dodge on Q and E into a full dive. Hold forward or back to dive that way.");
            Distance = config.Bind("Dive", "Distance", 4.5f, "How far the dive goes, metres.");
            Height = config.Bind("Dive", "Height", 0.7f, "How high the dive goes, metres.");
            AirRoll = config.Bind("Dive", "AirRoll", 35f, "Camera roll in the air, degrees.");
            AirDrop = config.Bind("Dive", "AirDrop", 0.35f, "How far the view sinks in the air, metres.");
            ProneRoll = config.Bind("Dive", "ProneRoll", 22f, "Camera roll while on the floor, degrees.");
            ProneDrop = config.Bind("Dive", "ProneDrop", 1.15f, "How far the view sinks on the floor, metres.");
            MinProne = config.Bind("Dive", "MinSecondsOnFloor", 0.6f, "Time on the floor after landing.");
            MaxProne = config.Bind("Dive", "MaxSecondsOnFloor", 3f, "Longest time you can stay down by holding the dive key.");
            SlowMoEnabled = config.Bind("DiveSlowMotion", "Enabled", true, "Dive at the same speed as regular slow motion. Off: the game's own dive slow motion.");

            if (Enabled.Value)
                foreach (var patch in new[] { typeof(NoGameDive), typeof(CameraRoll), typeof(CameraDrop) })
                    harmony.CreateClassProcessor(patch).Patch();
            harmony.CreateClassProcessor(typeof(CancelDiveSlowMotion)).Patch();
            if (SlowMoEnabled.Value) harmony.CreateClassProcessor(typeof(DiveSlowMotion)).Patch();
        }

        // Starts a dive if a dive key was just pressed.
        internal static bool TryStart(Transform player, float forward)
        {
            var bindings = InputBindings.Instance;
            if (!Enabled.Value || Active || bindings == null) return false;
            bool left = bindings.GetKeyDown("DiveLeft");
            if (!left && !bindings.GetKeyDown("DiveRight")) return false;

            key = left ? "DiveLeft" : "DiveRight";
            bool straight = Mathf.Abs(forward) > 0.5f;
            side = straight ? 0f : (left ? -1f : 1f);
            direction = straight ? player.forward * Mathf.Sign(forward) : player.right * side;
            launch = Mathf.Sqrt(2f * Gravity * Mathf.Max(Height.Value, 0.05f));
            speed = Distance.Value * Gravity / (2f * launch);
            time = height = 0f;
            landedAt = -1f;
            Active = true;
            // With an empty meter you still dive, at normal speed.
            if (SloMotion.CanStartDiveSlomo()) SloMotion.SetDiveSlomo(true, false);
            return true;
        }

        internal static bool Airborne { get { return Active && landedAt < 0f; } }

        // One movement step of the dive. move is this step's displacement.
        internal static void Step(UltimateCharacterLocomotion player, float dt, ref Vector3 move)
        {
            Vector3 up = player.Up;
            float vertical = Vector3.Dot(move, up);
            time += dt;
            if (landedAt < 0f)
            {
                float next = launch * time - 0.5f * Gravity * time * time;
                vertical = next - height;
                height = next;
                if (time > launch / Gravity && player.Grounded) Land();
                else if (time > 2.5f) Stop(); // a long fall: hand back to the game's gravity
            }
            else speed = Mathf.MoveTowards(speed, 0f, 14f * dt);
            move = direction * speed * dt + up * vertical;
        }

        private static void Land()
        {
            landedAt = Time.time;
            // Bullet time covers the flight only, so lying down does not drain the meter.
            SloMotion.SetDiveSlomo(false, true);
        }

        internal static void Stop()
        {
            if (!Active) return;
            Active = false;
            SloMotion.SetDiveSlomo(false, true);
        }

        internal static void Update()
        {
            if (Active && landedAt >= 0f)
            {
                float lain = Time.time - landedAt;
                bool held = InputBindings.Instance != null && InputBindings.Instance.GetKey(key);
                if (lain >= MinProne.Value && (!held || lain >= MaxProne.Value)) Stop();
            }

            float roll = 0f, drop = 0f;
            if (Active)
            {
                bool landed = landedAt >= 0f;
                roll = -side * (landed ? ProneRoll.Value : AirRoll.Value);
                drop = landed ? ProneDrop.Value : AirDrop.Value;
            }
            // Scaled time, so the movement slows down with bullet time.
            Roll = Mathf.MoveTowards(Roll, roll, 140f * Time.deltaTime);
            Drop = Mathf.MoveTowards(Drop, drop, (drop > Drop ? 4f : 2.5f) * Time.deltaTime);
        }
    }

    [HarmonyPatch(typeof(Dive), "CanStartAbility")]
    internal static class NoGameDive
    {
        private static bool Prefix(ref bool __result)
        {
            __result = false;
            return false;
        }
    }

    // The dive and the manual bullet time share one settings asset, so swap the values only while diving.
    [HarmonyPatch(typeof(SloMotion), "Update")]
    internal static class DiveSlowMotion
    {
        // The game slows a dive more than regular slow motion by default.
        private static void Prefix(BulletTimeConfig ____bulletTime)
        {
            if (____bulletTime != null) ____bulletTime.diveTimeScale = ____bulletTime.timeScale;
        }
    }

    // The game keeps a dive slowed even if you toggle slow motion off; let the key cancel it.
    [HarmonyPatch(typeof(SloMotion), "TickBulletTime")]
    internal static class CancelDiveSlowMotion
    {
        private static bool Prefix(ref bool ____diveSlomo, ref bool ____bulletTimeActive, ref bool ____bulletTimeStartedByDive)
        {
            if (!____diveSlomo || InputBindings.Instance == null || !InputBindings.Instance.GetKeyDown("BulletTime")) return true;
            ____diveSlomo = ____bulletTimeActive = ____bulletTimeStartedByDive = false;
            return false;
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
