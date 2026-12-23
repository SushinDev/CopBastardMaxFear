using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using Opsive.UltimateCharacterController.Traits;
using targim.CopBastard;
using UnityEngine;

namespace MaxFear
{
    internal class MeleeFeature
    {
        private readonly MonoBehaviour host;
        private bool strikeEnabled, kickEnabled;
        private ConfigEntry<float> duration, damage, range, force;

        private ConfigEntry<float> kickDamage, kickRange, kickForce;
        private ConfigEntry<float> volume, jolt, launch;
        private ConfigEntry<string> sound;
        private readonly Leg leg = new Leg();
        private bool kicking, slideKick;

        // The swing in progress.
        private Transform arms;
        private Vector3 basePosition;
        private Quaternion baseRotation;
        private bool swinging, struck;
        private float elapsed;

        // Keyframes: time (0-1), offset from the camera (right, up, forward) and turn (pitch, yaw, roll).
        // The gun winds back to the right, whips across to the left, then returns.
        private static readonly float[] Times = { 0f, 0.3f, 0.5f, 0.65f, 1f };
        private static readonly Vector3[] Offsets =
        {
            Vector3.zero, new Vector3(0.08f, 0.04f, -0.06f), new Vector3(-0.12f, -0.02f, 0.22f),
            new Vector3(-0.15f, -0.05f, 0.18f), Vector3.zero
        };
        private static readonly Vector3[] Turns =
        {
            Vector3.zero, new Vector3(-10f, 22f, -25f), new Vector3(6f, -30f, 40f),
            new Vector3(10f, -36f, 45f), Vector3.zero
        };

        internal MeleeFeature(MonoBehaviour host, ConfigFile config)
        {
            this.host = host;
            strikeEnabled = config.Bind("Melee", "Enabled", true, "Strike with the gun.").Value;
            kickEnabled = config.Bind("Kick", "Enabled", true, "Kick when striking during a jump or slide.").Value;
            Keys.StrikeDefault = config.Bind("Keys", "Melee", KeyCode.V, "Default key; change it in the game's controls menu.").Value;
            Keys.StrikeEnabled = strikeEnabled || kickEnabled;
            duration = config.Bind("Melee", "SwingSeconds", 0.55f, "How long the whole swing takes.");
            damage = config.Bind("Melee", "Damage", 60f, "Damage per hit.");
            range = config.Bind("Melee", "Reach", 3f, "Reach in metres.");
            force = config.Bind("Melee", "Force", 8f, "How hard the hit shoves.");
            kickDamage = config.Bind("Kick", "Damage", 100f, "Damage of a jump or slide kick.");
            kickRange = config.Bind("Kick", "Reach", 3.5f, "Reach in metres.");
            kickForce = config.Bind("Kick", "Force", 25f, "How hard a kick shoves.");
            sound = config.Bind("Impact", "SoundPrefix", "bullet_impact_body_flesh", "Start of the name of the game sounds to use.");
            volume = config.Bind("Impact", "Volume", 1f, "Impact sound volume.");
            jolt = config.Bind("Impact", "CameraKick", 3f, "Camera jolt on a hit; kicks get half as much again.");
            launch = config.Bind("Impact", "DeathLaunch", 7f, "Speed a body is thrown at when a melee hit kills, metres per second.");
        }

        internal void Update()
        {
            if (!swinging && Time.timeScale > 0f && Keys.Pressed(Keys.Strike)) Begin();
        }

        private void Begin()
        {
            kicking = kickEnabled && (Moves.Jumping || Moves.Sliding);
            slideKick = Moves.Sliding;
            if (kicking)
            {
                elapsed = 0f;
                struck = false;
                swinging = true;
                struck = Strike();
                return;
            }

            if (!strikeEnabled) return;

            var animator = Object.FindObjectsOfType<Animator>().FirstOrDefault(a => a.runtimeAnimatorController != null
                && a.runtimeAnimatorController.name.StartsWith("FirstPersonArmsDemo"));
            if (animator == null) { MaxFearPlugin.Log.LogWarning("No first-person arms"); return; }

            arms = animator.transform;
            basePosition = arms.localPosition;
            baseRotation = arms.localRotation;
            elapsed = 0f;
            struck = false;
            swinging = true;
            struck = Strike();
        }

        // After the animators, so the swing is laid over whatever the arms are doing.
        internal void LateUpdate()
        {
            if (!swinging) return;
            var camera = Camera.main;
            if (camera == null || (!kicking && arms == null)) { End(); return; }

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(duration.Value, 0.1f));
            if (!struck && t <= 0.5f) struck = Strike();

            if (kicking)
            {
                leg.Show(camera, t, slideKick);
                if (t >= 1f) End();
                return;
            }

            int i = 1;
            while (i < Times.Length - 1 && t > Times[i]) i++;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Times[i - 1], Times[i], t));
            Vector3 offset = Vector3.Lerp(Offsets[i - 1], Offsets[i], blend);
            Vector3 turn = Vector3.Lerp(Turns[i - 1], Turns[i], blend);

            // Start from the resting pose every frame so nothing builds up.
            arms.localPosition = basePosition;
            arms.localRotation = baseRotation;
            Transform view = camera.transform;
            Quaternion swing = view.rotation * Quaternion.Euler(turn) * Quaternion.Inverse(view.rotation);
            arms.position = view.position + swing * (arms.position - view.position) + view.TransformDirection(offset);
            arms.rotation = swing * arms.rotation;

            if (t >= 1f) End();
        }

        private void End()
        {
            swinging = false;
            if (kicking) { leg.Hide(); return; }
            if (arms == null) return;
            arms.localPosition = basePosition;
            arms.localRotation = baseRotation;
        }

        // Hits the nearest enemy in a wide cone ahead. Height is ignored in the angle,
        // so a low slide or a jump still connects.
        private bool Strike()
        {
            var camera = Camera.main;
            var input = Object.FindObjectOfType<RebindablePlayerInput>();
            if (camera == null || input == null) return false;

            GameObject player = input.gameObject;
            Vector3 origin = camera.transform.position, forward = camera.transform.forward;
            Vector3 ahead = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            float reach = kicking ? kickRange.Value : range.Value;
            var colliders = Physics.OverlapSphere(origin, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            foreach (var collider in colliders.OrderBy(c => (c.bounds.center - origin).sqrMagnitude))
            {
                var health = collider.GetComponentInParent<Health>();
                if (health == null || health.gameObject == player || !health.IsAlive()) continue;

                Vector3 point = collider.bounds.center;
                Vector3 flat = Vector3.ProjectOnPlane(point - origin, Vector3.up);
                // Anything very close counts over a wider angle.
                if (Vector3.Angle(ahead, flat) > (flat.magnitude < 1.5f ? 100f : 60f)) continue;

                RaycastHit wall;
                // Nothing solid may be in the way, apart from the target and ourselves.
                if (Physics.Linecast(origin, point, out wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !wall.transform.IsChildOf(health.transform) && !wall.transform.IsChildOf(player.transform)) continue;

                float before = health.HealthValue;
                float amount = kicking ? kickDamage.Value : damage.Value;
                float shove = kicking ? kickForce.Value : force.Value;
                health.Damage(amount, point, forward, shove, 1, 0f, player, collider);

                // The game scales damage down slightly; make up the difference so the number is the real one.
                float dealt = before - health.HealthValue;
                if (health.IsAlive() && dealt > 0f && dealt < amount)
                    health.Damage((amount - dealt) * amount / dealt + 0.1f, point, forward, shove, 1, 0f, player, collider);
                Impact.Sound(point, sound.Value, volume.Value, kicking);
                Impact.Jolt(camera, jolt.Value * (kicking ? 1.5f : 1f));
                if (!health.IsAlive())
                    host.StartCoroutine(Impact.Launch(health, (ahead + Vector3.up * 0.35f).normalized * launch.Value * (kicking ? 1.3f : 1f)));
                MaxFearPlugin.Log.LogInfo(string.Format((kicking ? "Kick" : "Hit") + " {0}: health {1} -> {2}", health.name, before, health.HealthValue));
                return true;
            }
            return false;
        }
    }
}
