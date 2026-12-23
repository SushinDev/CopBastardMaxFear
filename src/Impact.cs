using System.Collections;
using System.Linq;
using Opsive.UltimateCharacterController.FirstPersonController.Camera.ViewTypes;
using Opsive.UltimateCharacterController.Traits;
using targim.CopBastard;
using UnityEngine;
using UnityEngine.Audio;
using CameraController = Opsive.UltimateCharacterController.Camera.CameraController;

namespace MaxFear
{
    // What a landed hit sounds and feels like.
    internal static class Impact
    {
        private static AudioClip[] clips;
        private static AudioMixerGroup output;

        internal static void Sound(Vector3 point, string prefix, float volume, bool heavy)
        {
            if (volume <= 0f) return;
            if (clips == null || clips.Length == 0 || clips[0] == null)
            {
                clips = Resources.FindObjectsOfTypeAll<AudioClip>().Where(c => c.name.StartsWith(prefix)).ToArray();
                // Route through the game's effects mixer so the volume settings apply.
                var config = Resources.FindObjectsOfTypeAll<BulletTimeConfig>().FirstOrDefault();
                if (config != null && config.mixer != null)
                    output = config.mixer.FindMatchingGroups(string.Empty)
                        .FirstOrDefault(g => g.name.ToUpperInvariant().Contains("SFX"));
                MaxFearPlugin.Log.LogInfo("Impact sounds: " + clips.Length + ", mixer group: " + (output != null ? output.name : "none"));
            }
            if (clips.Length == 0) return;

            var holder = new GameObject("MeleeImpactSound");
            holder.transform.position = point;
            var source = holder.AddComponent<AudioSource>();
            source.clip = clips[Random.Range(0, clips.Length)];
            source.outputAudioMixerGroup = output;
            source.volume = volume;
            // Pitched down for weight; kicks lower than gun strikes.
            source.pitch = Random.Range(0.9f, 1.05f) * (heavy ? 0.75f : 0.9f) * Mathf.Lerp(0.6f, 1f, Time.timeScale);
            source.spatialBlend = 0.3f;
            source.Play();
            Object.Destroy(holder, source.clip.length / Mathf.Max(source.pitch, 0.1f) * Mathf.Max(Time.timeScale, 0.1f) + 0.5f);
        }

        // The same spring the guns push for their recoil.
        internal static void Jolt(Camera camera, float strength)
        {
            var controller = camera.GetComponentInParent<CameraController>() ?? Object.FindObjectOfType<CameraController>();
            var view = controller == null ? null : controller.ActiveViewType as FirstPerson;
            if (view == null) return;
            view.AddRotationalForce(new Vector3(-1f, Random.Range(-0.4f, 0.4f), Random.Range(-0.6f, 0.6f)) * strength);
            view.AddPositionalForce(Vector3.back * strength * 0.02f);
        }

        // Throws the ragdoll once it has taken over from the animation.
        internal static IEnumerator Launch(Health victim, Vector3 velocity)
        {
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            if (victim == null) yield break;
            var bodies = victim.GetComponentsInChildren<Rigidbody>().Where(b => !b.isKinematic).ToArray();
            foreach (var body in bodies) body.AddForce(velocity, ForceMode.VelocityChange);
            MaxFearPlugin.Log.LogInfo("Launched " + bodies.Length + " ragdoll bodies");
        }
    }
}
