using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using Opsive.UltimateCharacterController.Items.Actions;
using targim.CopBastard;
using UnityEngine;

namespace MaxFear
{
    // Guns fire faster while bullet time or the dive slow motion is on.
    internal class FireRateFeature
    {
        private ConfigEntry<float> multiplier;

        // A gun's own timings: cooldown, shot delay, end-of-shot delay.
        private readonly Dictionary<ShootableWeapon, float[]> originals = new Dictionary<ShootableWeapon, float[]>();
        private readonly HashSet<Animator> hurried = new HashSet<Animator>();
        private SloMotion slowMotion;
        private RebindablePlayerInput player;
        private bool boosted;
        private float nextSearch;

        private readonly bool enabled;

        internal FireRateFeature(ConfigFile config)
        {
            enabled = config.Bind("SlowMotionFireRate", "Enabled", true, "Guns fire faster in slow motion.").Value;
            multiplier = config.Bind("SlowMotionFireRate", "Multiplier", 2f, "Gun fire rate during slow motion.");
        }

        internal void LateUpdate()
        {
            if (!enabled) return;
            if ((slowMotion == null || player == null) && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                slowMotion = Object.FindObjectOfType<SloMotion>();
                player = Object.FindObjectOfType<RebindablePlayerInput>();
            }

            bool slow = slowMotion != null && player != null
                && (Flag("_bulletTimeActive") || Flag("_diveSlomo"));
            if (slow != boosted)
            {
                boosted = slow;
                MaxFearPlugin.Log.LogInfo("Fire rate boost " + (slow ? "on" : "off"));
                if (!slow) Restore();
            }
            if (!slow) return;

            float m = Mathf.Max(multiplier.Value, 0.1f);
            bool firing = false;
            foreach (var gun in player.GetComponentsInChildren<ShootableWeapon>(true))
            {
                float[] o;
                if (!originals.TryGetValue(gun, out o))
                    originals[gun] = o = new[] { gun.UseRate, gun.UseEvent.Duration, gun.UseCompleteEvent.Duration };
                gun.UseRate = o[0] / m;
                gun.UseEvent.Duration = o[1] / m;
                gun.UseCompleteEvent.Duration = o[2] / m;
                firing |= gun.gameObject.activeInHierarchy && gun.IsItemInUse();
            }

            // Shots also wait on animation events, so the arms and gun animations have to keep up.
            if (firing)
            {
                foreach (var animator in Object.FindObjectsOfType<Animator>().Where(IsPlayers))
                {
                    animator.speed = m;
                    hurried.Add(animator);
                }
            }
            else ResetAnimators();
        }

        private bool Flag(string name)
        {
            return Traverse.Create(slowMotion).Field(name).GetValue<bool>();
        }

        private static bool IsPlayers(Animator animator)
        {
            for (Transform t = animator.transform; t != null; t = t.parent)
                if (t.name == "First Person Objects") return true;
            return false;
        }

        private void ResetAnimators()
        {
            foreach (var animator in hurried)
                if (animator != null) animator.speed = 1f;
            hurried.Clear();
        }

        private void Restore()
        {
            foreach (var pair in originals)
            {
                if (pair.Key == null) continue;
                pair.Key.UseRate = pair.Value[0];
                pair.Key.UseEvent.Duration = pair.Value[1];
                pair.Key.UseCompleteEvent.Duration = pair.Value[2];
            }
            originals.Clear();
            ResetAnimators();
        }
    }
}
