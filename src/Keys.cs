using System;
using System.Linq;
using HarmonyLib;
using targim.CopBastard;
using UnityEngine;

namespace MaxFear
{
    // The mod's keys live in the game's own binding list, so they show up in the controls menu,
    // can be rebound there and are saved with the rest.
    internal static class Keys
    {
        internal const string Jump = "ModJump", Slide = "ModSlide", Strike = "ModMelee";
        internal static KeyCode JumpDefault = KeyCode.Space, SlideDefault = KeyCode.LeftControl, StrikeDefault = KeyCode.V;

        internal static bool JumpEnabled, SlideEnabled, StrikeEnabled;

        internal static bool Held(string action)
        {
            return InputBindings.Instance != null && InputBindings.Instance.GetKey(action);
        }

        internal static bool Pressed(string action)
        {
            return InputBindings.Instance != null && InputBindings.Instance.GetKeyDown(action);
        }

        // Space used to be bullet time. Move it to Left Shift, once, so a later choice is respected.
        internal static void MoveBulletTime()
        {
            const string done = "mod_bulletTimeMoved";
            var bindings = InputBindings.Instance;
            if (!JumpEnabled || bindings == null || PlayerPrefs.HasKey(done)) return;
            if (bindings.GetKeyboard("BulletTime") == KeyCode.Space) bindings.SetKeyboard("BulletTime", KeyCode.LeftShift);
            PlayerPrefs.SetInt(done, 1);
            PlayerPrefs.Save();
        }

        [HarmonyPatch(typeof(InputBindings), "Build")]
        private static class AddActions
        {
            private static void Prefix(InputBindingsConfig ___config)
            {
                if (___config == null) return;
                if (JumpEnabled) Add(___config, Jump, "Jump", JumpDefault);
                if (SlideEnabled) Add(___config, Slide, "Slide", SlideDefault);
                if (StrikeEnabled) Add(___config, Strike, "Melee / Kick", StrikeDefault);
                // So that "reset to defaults" does not put bullet time back on the jump key.
                var slow = ___config.actions.FirstOrDefault(a => a.actionId == "BulletTime");
                if (JumpEnabled && slow != null && slow.defaultKeyboardKey == KeyCode.Space) slow.defaultKeyboardKey = KeyCode.LeftShift;
            }

            private static void Add(InputBindingsConfig config, string id, string label, KeyCode key)
            {
                if (config.actions.Any(a => a.actionId == id)) return;
                config.actions.Add(new InputBindingsConfig.ActionBinding
                {
                    actionId = id,
                    displayName = label,
                    localizationKey = string.Empty,
                    opsiveInputNames = new string[0],
                    axisName = string.Empty,
                    defaultKeyboardKey = key,
                    rebindableGamepad = false
                });
            }
        }
    }
}
