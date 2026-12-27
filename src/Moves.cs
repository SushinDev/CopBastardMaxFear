using BepInEx.Configuration;
using HarmonyLib;
using Opsive.UltimateCharacterController.Character;
using Opsive.UltimateCharacterController.Character.Abilities;
using Opsive.UltimateCharacterController.FirstPersonController.Camera.ViewTypes;
using targim.CopBastard;
using UnityEngine;

namespace MaxFear
{
    // Jump and slide, in the manner of F.E.A.R. Both drive the character's own movement step,
    // so walls, ceilings and floors still collide as usual.
    internal static class Moves
    {
        private static bool jumpEnabled, slideEnabled, hideBody;
        internal static ConfigEntry<float> AirControl, JumpHeight, Gravity, SlideSpeed, SlideSeconds, SlideDrop;

        internal static bool Jumping, Sliding;
        private static UltimateCharacterLocomotion player;
        private static RebindablePlayerInput input;
        // The fastest the player has been seen moving normally.
        private static float topSpeed = 4f;
        private static float time, height, launch, nextSearch, drop;
        private static Vector3 airVelocity, momentum, slideDirection, velocity;
        private static readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
        private static bool stickToGround = true, restoreStick;

        internal static void Init(ConfigFile config, Harmony harmony)
        {
            jumpEnabled = config.Bind("Jump", "Enabled", true, "Jumping. Moves the game's slow motion from Space to Left Shift.").Value;
            slideEnabled = config.Bind("Slide", "Enabled", true, "Sliding.").Value;
            hideBody = config.Bind("General", "HideBodyWhenLow", true, "Hide your own body while sliding or diving, so the camera cannot clip into it.").Value;
            Keys.JumpEnabled = jumpEnabled;
            Keys.SlideEnabled = slideEnabled;
            Keys.JumpDefault = config.Bind("Keys", "Jump", KeyCode.Space, "Default key; change it in the game's controls menu.").Value;
            JumpHeight = config.Bind("Jump", "Height", 1f, "Jump height in metres.");
            Gravity = config.Bind("Jump", "Gravity", 13f, "Higher is a snappier jump of the same height.");
            AirControl = config.Bind("Jump", "AirControl", 0.5f, "Steering in the air, as a fraction of normal movement.");
            Keys.SlideDefault = config.Bind("Keys", "Slide", KeyCode.LeftControl, "Default key; change it in the game's controls menu.").Value;
            SlideSpeed = config.Bind("Slide", "Speed", 9f, "Starting speed, metres per second.");
            SlideSeconds = config.Bind("Slide", "Seconds", 0.9f, "How long a slide lasts.");
            SlideDrop = config.Bind("Slide", "CameraDrop", 0.8f, "How far the view sinks, metres.");

            if (jumpEnabled || slideEnabled || DiveFeature.Enabled.Value)
                foreach (var patch in new[] { typeof(MovementStep), typeof(SlideCamera), typeof(BlockOldBindings) })
                    harmony.CreateClassProcessor(patch).Patch();
        }

        internal static void Update()
        {
            if (player == null && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + 1f;
                input = Object.FindObjectOfType<RebindablePlayerInput>();
                if (input != null) player = input.GetComponent<UltimateCharacterLocomotion>();
                Jumping = Sliding = false;
                DiveFeature.Stop();
            }
            Keys.MoveBulletTime();
            if (player == null || Time.timeScale <= 0f) return;

            if (!player.Alive) DiveFeature.Stop();
            else if (DiveFeature.TryStart(player.transform, input.GetAxisRaw("Vertical"))) Jumping = Sliding = false;

            if (DiveFeature.Active) { }
            else if (Keys.Pressed(Keys.Jump) && !Jumping && player.Grounded)
            {
                Sliding = false;
                Jumping = true;
                time = height = 0f;
                launch = Mathf.Sqrt(2f * Gravity.Value * JumpHeight.Value);
                momentum = airVelocity = velocity;
            }
            else if (Keys.Pressed(Keys.Slide) && !Jumping && !Sliding && player.Grounded && velocity.magnitude > 1f)
            {
                Sliding = true;
                time = 0f;
                slideDirection = velocity.normalized;
            }

            HideBody(hideBody && (Sliding || DiveFeature.Active));

            float target = Sliding ? SlideDrop.Value : 0f;
            drop = Mathf.MoveTowards(drop, target, 4f * Time.deltaTime);
        }

        // Hides the player's own body so the low camera cannot look inside it. The first-person
        // arms and gun hang off the camera, not the player, so they stay visible.
        private static void HideBody(bool hide)
        {
            if (hide == hidden.Count > 0) return;
            if (hide)
            {
                foreach (var renderer in player.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.forceRenderingOff) continue;
                    renderer.forceRenderingOff = true;
                    hidden.Add(renderer);
                }
                return;
            }
            foreach (var renderer in hidden)
                if (renderer != null) renderer.forceRenderingOff = false;
            hidden.Clear();
        }

        // Called in the middle of the movement step, after it is composed and before collisions.
        private static void Step(CharacterLocomotion who, ref Vector3 move, ref float gravity, ref bool stick)
        {
            if (who != player) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (restoreStick) { stick = stickToGround; restoreStick = false; }

            Vector3 up = player.Up;
            Vector3 flat = Vector3.ProjectOnPlane(move, up);
            float vertical = Vector3.Dot(move, up);

            if (DiveFeature.Active)
            {
                if (DiveFeature.Airborne)
                {
                    // As for a jump: our arc replaces gravity and the pull towards the floor.
                    gravity = 0f;
                    stickToGround = stick;
                    stick = false;
                    restoreStick = true;
                }
                DiveFeature.Step(player, dt, ref move);
                flat = Vector3.ProjectOnPlane(move, up);
            }
            else if (Jumping)
            {
                time += dt;
                float next = launch * time - 0.5f * Gravity.Value * time * time;
                vertical = next - height;
                height = next;
                // Steer towards where the movement keys point, keeping the take-off momentum.
                Vector3 wish = Vector3.ClampMagnitude(
                    player.transform.right * input.GetAxisRaw("Horizontal") + player.transform.forward * input.GetAxisRaw("Vertical"), 1f);
                if (wish.sqrMagnitude > 0.01f)
                {
                    Vector3 aim = Vector3.ClampMagnitude(momentum + wish * topSpeed * AirControl.Value,
                        Mathf.Max(momentum.magnitude, topSpeed * AirControl.Value));
                    airVelocity = Vector3.MoveTowards(airVelocity, aim, topSpeed * AirControl.Value * 6f * dt);
                }
                flat = airVelocity * dt;
                gravity = 0f;
                // Stop the floor pulling us back down on the way up.
                stickToGround = stick;
                stick = false;
                restoreStick = true;

                bool falling = time > launch / Gravity.Value;
                if ((falling && player.Grounded) || time > 3f) Jumping = false;
                // Ceiling: give up the rest of the rise.
                if (!falling && time > 0.1f && Mathf.Abs(player.Velocity.y) < 0.05f) time = launch / Gravity.Value;
                move = flat + up * vertical;
            }
            else if (Sliding)
            {
                time += dt;
                float t = time / Mathf.Max(SlideSeconds.Value, 0.1f);
                if (t >= 1f || !player.Grounded) Sliding = false;
                flat = slideDirection * Mathf.Lerp(SlideSpeed.Value, 3f, t * t) * dt;
                move = flat + up * vertical;
            }

            velocity = flat / dt;
            if (!Jumping && !Sliding && !DiveFeature.Active && player.Grounded)
                topSpeed = Mathf.Max(topSpeed, Mathf.Min(velocity.magnitude, 8f));
        }

        [HarmonyPatch(typeof(CharacterLocomotion), "DeflectHorizontalCollisions")]
        private static class MovementStep
        {
            private static void Prefix(CharacterLocomotion __instance, ref Vector3 ___m_MoveDirection,
                ref float ___m_GravityAmount, ref bool ___m_StickToGround)
            {
                Step(__instance, ref ___m_MoveDirection, ref ___m_GravityAmount, ref ___m_StickToGround);
            }
        }

        [HarmonyPatch(typeof(FirstPerson), "Move")]
        private static class SlideCamera
        {
            private static void Postfix(ref Vector3 __result)
            {
                if (drop > 0f) __result += Vector3.down * drop;
            }
        }

        // The bullet time key does not change speed, and the slide key on the move slides instead of crouching.
        [HarmonyPatch(typeof(Ability), "CanStartAbility")]
        private static class BlockOldBindings
        {
            private static void Postfix(Ability __instance, ref bool __result)
            {
                if (!__result) return;
                if (__instance is SpeedChange && jumpEnabled && Keys.Held("BulletTime")) __result = false;
                if (__instance is HeightChange && (Sliding || DiveFeature.Active || (Keys.Held(Keys.Slide) && velocity.magnitude > 1f)))
                    __result = false;
            }
        }
    }
}
