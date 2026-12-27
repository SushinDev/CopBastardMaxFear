using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Opsive.Shared.Audio;
using Opsive.UltimateCharacterController.Items.Actions;
using targim.CopBastard;
using UnityEngine;

namespace MaxFear
{
    // Makes enemy gunfire carry: each enemy shot is layered with a second copy that fades less with distance.
    internal static class EnemyGunshots
    {
        private static ConfigEntry<float> volume, reach;
        // Set while a gun that is not the player's is being used.
        private static int enemyShooting;
        private static readonly HashSet<string> logged = new HashSet<string>();

        internal static void Init(ConfigFile config, Harmony harmony)
        {
            bool enabled = config.Bind("EnemyGunshots", "Enabled", true, "Louder enemy gunshots.").Value;
            volume = config.Bind("EnemyGunshots", "Volume", 1f, "Loudness of the added gunshot, 0 to 1.");
            reach = config.Bind("EnemyGunshots", "FullVolumeDistance", 8f, "Metres within which the added gunshot does not fade. Higher is louder from afar.");
            if (!enabled) return;
            foreach (var patch in new[] { typeof(Use), typeof(StartUse), typeof(Sound) })
                harmony.CreateClassProcessor(patch).Patch();
        }

        private static bool IsEnemyGun(UsableItem item)
        {
            return item is ShootableWeapon && item.GetComponentInParent<RebindablePlayerInput>() == null;
        }

        [HarmonyPatch(typeof(UsableItem), "UseItem")]
        private static class Use
        {
            private static void Prefix(UsableItem __instance, out bool __state)
            {
                __state = IsEnemyGun(__instance);
                if (__state) enemyShooting++;
            }

            private static void Finalizer(bool __state)
            {
                if (__state) enemyShooting--;
            }
        }

        // Some guns play their shot as the use starts.
        [HarmonyPatch(typeof(UsableItem), "StartItemUse")]
        private static class StartUse
        {
            private static void Prefix(UsableItem __instance, out bool __state)
            {
                __state = IsEnemyGun(__instance);
                if (__state) enemyShooting++;
            }

            private static void Finalizer(bool __state)
            {
                if (__state) enemyShooting--;
            }
        }

        [HarmonyPatch(typeof(AudioClipSet), "PlayAudioClip", typeof(GameObject), typeof(AudioModifier), typeof(int))]
        private static class Sound
        {
            private static void Postfix(PlayResult __result)
            {
                if (enemyShooting <= 0) return;
                var source = __result.AudioSource;
                if (source == null || source.clip == null) return;

                if (logged.Add(source.clip.name))
                    MaxFearPlugin.Log.LogInfo(string.Format("Enemy shot sound {0}: volume={1} spatial={2} min={3} max={4} rolloff={5}",
                        source.clip.name, source.volume, source.spatialBlend, source.minDistance, source.maxDistance, source.rolloffMode));

                var copy = new GameObject("MaxFear enemy gunshot").AddComponent<AudioSource>();
                copy.transform.position = source.transform.position;
                copy.clip = source.clip;
                copy.outputAudioMixerGroup = source.outputAudioMixerGroup;
                copy.pitch = source.pitch;
                copy.volume = Mathf.Clamp01(volume.Value);
                copy.spatialBlend = 1f;
                copy.rolloffMode = AudioRolloffMode.Logarithmic;
                copy.minDistance = Mathf.Max(reach.Value, 0.1f);
                copy.maxDistance = 120f;
                copy.priority = 64;
                copy.Play();
                // Long enough to finish even in the slowest slow motion.
                Object.Destroy(copy.gameObject, 5f);
            }
        }
    }
}
