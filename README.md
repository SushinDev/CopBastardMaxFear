# COP BASTARD Max Fear mod

Dives, jumps, slides, kicks and melee for COP BASTARD, inspired by Max Payne and F.E.A.R.

A BepInEx plugin. No game files are changed.

**Online leaderboard uploads are turned off while the mod is installed.**

## Install (Steam, Windows)

1. Download [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (the `BepInEx_win_x64` zip,
   version 5.4.23 or a later 5.x, not 6).
2. In Steam, right-click the game and choose **Manage > Browse local files**.
3. Extract the BepInEx zip into that folder, start the game once, then quit.
4. Download `MaxFear.zip` from the
   [latest release](https://github.com/SushinDev/CopBastardMaxFear/releases/latest)
   and extract it into the same folder.

### Uninstalling

Delete `BepInEx\plugins\MaxFear`. To remove BepInEx too, delete the `BepInEx` folder,
`winhttp.dll`, `doorstop_config.ini`, `.doorstop_version` and `changelog.txt`.

- The mod moves slow motion from Space to Left Shift. Set it back in the game's controls menu.
- Your total score, pistol kills and deaths are saved on your PC, including what you earned with
  the mod. Without the mod, the game may upload those totals to the leaderboards.

## What it does

| Feature | Default control | Effect |
|---|---|---|
| Dive | Q / E | A long leap with a rolling camera. Hold forward or back to dive that way. You land on the floor; hold the key to stay down. |
| Dive slow motion | | Same speed as regular slow motion, while in the air. Press the slow motion key to cancel it mid-dive. |
| Jump | Space | 1 metre, with some air control. You can dive out of it. |
| Slide | Left Ctrl while moving | A short slide with a low view. Ctrl while still crouches as usual. |
| Melee | V | A gun strike with impact sound, camera kick and bodies thrown back on a kill. |
| Kick | V during a jump or slide | 100 damage, longer reach, harder shove. |
| Slow motion fire rate | | Guns fire twice as fast in slow motion, on top of the game's own speed-up. |
| Louder enemy gunshots | | Enemy shots are easier to hear, especially from a distance. |

The game's slow motion moves to **Left Shift**. Jump, Slide and Melee / Kick appear in the game's
controls menu, where you can rebind them. Keyboard only for now.

## Changing the settings

The settings are a plain text file, so you can edit them with Notepad.

1. Start the game once with the mod installed, then close it.
2. Open `BepInEx\config\copbastard.maxfear.cfg` in the game folder.
3. Change a value, save, and start the game.

To turn a feature off, set `Enabled = false` in its section:

| Section | Turns off |
|---|---|
| `[Dive]` | The mod's dive (you get the game's own dive) |
| `[DiveSlowMotion]` | Dives at regular slow motion speed (you get the game's own dive speed) |
| `[SlowMotionFireRate]` | Faster firing in slow motion |
| `[EnemyGunshots]` | Louder enemy gunshots |
| `[Jump]` | Jumping, and the move of slow motion to Left Shift |
| `[Slide]` | Sliding |
| `[Melee]` | The gun strike |
| `[Kick]` | Jump and slide kicks |

In `[Impact]`, set `Volume`, `CameraKick` or `DeathLaunch` to `0` to turn that effect off.

The `[Keys]` section only sets the default keys. Once you have rebound a key in the game, use
the controls menu.

Blocking leaderboard uploads has no setting.

## Known limitations

- Your hitbox stays upright while prone or sliding.
- You have no first-person legs, so the kick borrows an enemy's leg.
- Clipping can occur during dives and slides

## Building from source

With the .NET SDK and BepInEx installed, clone this repository into the game folder and run:

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

This builds `MaxFear.zip` and installs the plugin. From another location, add
`-GameDir "path to the COP BASTARD folder"`.

## Changelog

- **v1.0.1:**
  - Works with the current game update. v1.0.0 fails to load on it.
  - The dive is rebuilt: Q / E, plus forward and back.
  - Dives use regular slow motion speed instead of 0.1x.
  - The slow motion key cancels slow motion mid-dive.
  - Enemy gunshots are louder.
- **v1.0.0:** first release.

## AI disclosure

The code and documentation for this mod were generated with Claude, Anthropic's AI,
based on my ideas and direction.

## License

[MIT](LICENSE). This covers the mod files only, not the game.
