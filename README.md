# Star Platinum — Quasimorph Mod

**Status:** builds against the installed game (Quasimorph 1.0.4.590s, Unity 2022.3.62) without any warnings in `player.log`.

## Features

### 「Star Platinum: The World」 — time stop
- Press **P** to freeze characters. *Note that mines don't explode in frozen time, this is a little broken since the strat is to edge to 2 tiles away from the mine, then sprint, activate, and back off from the mine but I decided to be source accurate rather than well gameplay balanced and stuff*.
- The screen flashes and a sphere of stopped time expands from character + purple tint settles on screen + *"STAR PLATINUM: THE WORLD!"*
- A clock ticks each round. When time resumes, the sphere collapses.
- Reinforcements that arrive mid-freeze are frozen too.
- Recharges for **60 rounds** after time resumes. A small HUD line shows `THE WORLD [P] READY` or the rounds left.
- How the freeze works: each enemy gets the game's own **stun**, topped up every round to cover all of its action points.
  - The game skips a stunned monster's action, including monsters that resist stun attacks.
  - Frozen enemies show the game's grey stunned look and can still be hit.

### ORA ORA ORA — the barrage
- Every successful melee hit is followed by a flurry of extra hits on the same target:
  - **+5** bare-handed
  - **+2** with a melee weapon
  - **+2 more** while time is stopped
- Each extra hit deals **35%** of the triggering hit's raw damage. It goes through the game's
  normal damage path, so armor, wounds, amputation, death and the game's floating damage numbers
  all work as usual.
- *ORA* pop-ups burst around the target and a punch-flurry sound plays. The combat log gets a
  line like `Star Platinum: ORA ORA ORA ORA ORA ORA! +5 hits (31 dmg)`.
- Only the punch you aimed triggers it. Hits from sweep/cleave weapons on neighbouring enemies
  and thrown weapons don't.

### Stand reach — punch from 2 tiles away
- With bare hands or a melee weapon, left-click an enemy up to **2 tiles** away and you attack it on the spot instead of walking up first. *Note that 2 tiles is horizontal/vertical, not diagonal for obvious reasons.*
- The punch needs a clear line. Walls, objects, closed or blocked doors, fences, unexplored cells
  and other creatures in between block it. Hazards like fire, gas, water and mines don't.
- This is a modification of the curr melee implementation, so other stuff like the combat log should work

### Presentation
- All sounds are synthesised at startup and all visuals are drawn in code. The mod ships **no
  copyrighted art or audio**.
- You can preview the sounds in [`media/sfx-preview/`](media/sfx-preview).
- To replace any of them with your own clips, see [Custom sounds](#custom-sounds).
- **Disclosure: This part is AI generated**

## Build and install

Requirements: Quasimorph (Steam, GOG or Epic) and the [.NET SDK](https://dotnet.microsoft.com/download) 8 or newer.

```powershell
.\build.ps1
```

`build.ps1` does the following:
- Finds the game: Steam registry, every Steam library, common GOG/Epic folders, or `-GameDir`.
- Builds against your installed `Assembly-CSharp.dll`.
- Stages the mod in `dist\StarPlatinum\`.
- Copies it to the game's local mods folder, which the game loads alongside Workshop mods:
  `%USERPROFILE%\AppData\LocalLow\Magnum Scriptum Ltd\Quasimorph\LocalUserPresets\StarPlatinum\`

Restart Quasimorph completely after every rebuild, because mods only load at startup. The script
refuses to deploy while the game is running, since the game locks the loaded DLL. New mods are
enabled by default. You can toggle them in the game's Mods menu, and the setting is stored in
`modprefs.json`.

```powershell
.\build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\Quasimorph'
```

```powershell
.\build.ps1 -NoDeploy
```

## Configuration

The config file is created on first run at
`%USERPROFILE%\AppData\LocalLow\Magnum Scriptum Ltd\Quasimorph_ModConfigs\StarPlatinum\config.json`.
Restart the game after editing it.

| Setting | Default | Meaning |
|--|--|--|
| `TimeStopEnabled` | `true` | Turn The World on or off. |
| `TimeStopKey` | `"W"` | A [Unity KeyCode](https://docs.unity3d.com/ScriptReference/KeyCode.html) name. Unused in the game's default raid controls: **B, D, K, L, U, W**. (T opens Objectives and Z is slow walk.) A clash is reported in Player.log. `"None"` disables the key. |
| `TimeStopTurns` | `4` | Rounds enemies stay frozen (1–20). |
| `TimeStopCooldownTurns` | `60` | Recharge time after time resumes. |
| `BarrageEnabled` | `true` | Turn the ORA barrage on or off. |
| `BarrageUnarmedOnly` | `false` | Only bare-handed hits trigger it. |
| `BarrageExtraHitsUnarmed` | `5` | Extra hits after a bare-handed hit. |
| `BarrageExtraHitsWithWeapon` | `2` | Extra hits after a melee-weapon hit. |
| `BarrageBonusHitsDuringTimeStop` | `2` | Added while time is stopped. |
| `BarrageDamagePercent` | `35` | Damage of each extra hit, as a percentage of the triggering hit's raw damage. |
| `BarrageChancePercent` | `100` | Chance that a hit triggers the barrage. |
| `StandReach` | `2` | Melee reach in tiles (1 = vanilla, up to 3). |
| `StandReachUnarmedOnly` | `false` | The extra reach only applies bare-handed. |
| `ScreenEffects` | `true` | Tint, sphere, shouts and ORA pop-ups. |
| `ShowStandHud` | `true` | The `THE WORLD` ready/recharging line. |
| `CombatLogMessages` | `true` | Star Platinum lines in the combat log. |
| `Sounds` / `SoundVolume` | `true` / `0.7` | Mod sound effects. |
| `CustomSoundVolume` | `1.0` | Volume of your own clips (see below), on top of `SoundVolume`. |
| `TimeStopTintStrength` | `0.25` | Opacity of the purple tint (0–0.9). |
| `HudX` / `HudY` | `0.5` / `0.12` | HUD line position as a fraction of the screen. |
| `TimeStopShout`, `TimeStopSubtitle`, `TimeResumeText`, `OraText`, `FinalOraText` | | On-screen text. Change it to suit, e.g. another language. |

## Custom sounds

The mod ships only original, synthesised sounds. To hear the anime's own sound effects and voice
lines, add your own clips. Drop `.mp3`, `.ogg` or `.wav` files here and restart the game, with no
rebuild needed:

```
%USERPROFILE%\AppData\LocalLow\Magnum Scriptum LTD\Quasimorph_ModConfigs\StarPlatinum\sounds\
```

The mod creates that folder with a `README.txt` in it. A clip named after an event replaces the
built-in sound for that event:

| File (any of the 3 formats) | Plays when |
|--|--|
| `timestop` | Time stops, e.g. the Stand's shout plus the time-stop effect |
| `timeresume` | Time starts moving again |
| `ora` | Voice line over each barrage. It restarts rather than stacking, so a long "ORA ORA ORA…" works. |
| `barrage` | Replaces the synthesised punch flurry |
| `tick` | Each round passes during a time stop |
| `ready` / `denied` | The World recharges / the key is pressed while still recharging |

Player.log confirms each one, for example `[StarPlatinum] Using custom sound 'timestop': … (2.4s)`.
`CustomSoundVolume` sets their volume. WAV can be PCM 8/16/24/32-bit or 32-bit float; MP3 and OGG
are decoded by the game's Unity runtime.

Clips placed in a `sounds\` folder next to this README are packed into the mod at build time
instead. Don't do that with copyrighted clips if you publish to the Workshop. Keep those in the
personal folder above.

## Known limitations

- My implementation removes a stun from enemy when time is moving again. Therefore if a flow like Throw Flash -> Stun Enemy -> "Stun" with The World -> It's not 4 stuns in total, it's only 3 (From The World, or however many you configured)
- I don't think this works on game saving/loading. Regardless, try to complete the level/kill everything before you save 
- Barrage hits go through `Injure` rather than the full melee routin, so I believe any on hit perks don't retrigger?
- If you remove the mod and load a save, its combat log lines show up with a `[[SP]]` prefix, can't be bothered to fix this 

## How it hooks into the game

These were checked against the decompiled game (1.0.4.590s):

| Game member | Used for | Bound at |
|--|--|--|
| `Player.ProcessMeleeAttackOnEnemy(Creature enemy, out DamageHitInfo dmgHit, Creature.MeleeAttackInput input, BasePickupItem weapon)` | Barrage trigger (Harmony postfix) | Runtime, by name. Logs a warning if missing. |
| `MessageLogEntry.GetFormattedOutput()` | Showing our combat log text (Harmony prefix) | Runtime, by name |
| `PlayerInteractionSystem.EvaluatePrimaryCursorAction`, `PlayerInteractionSystem.MovePlayer(…, passMask, ignoreMonsters)`, `PlayerInteractionSystem.ProcessMeleeAttack` | Stand reach (2 Harmony prefixes + the game's own melee routine) | Runtime, by name |
| `PathfindingSystem.RaycastDestinationCell`, `MapGrid.IsPassable`, `CellPosition.Distance` | Reach: what was clicked, and whether the line is clear | Compile time |
| `Creature.Injure(hit, playSounds)`, `DamageHitInfo.Clone`, `DungeonHudScreen.AddFlyingDamage`, `BasePickupItem.IsImplicit` | Extra hits | Compile time |
| `StunEffect(int, log)`, `EffectsController.Add / First / RemoveAllEffects`, `Monster.GetActualActionPoints()` | Freezing (`Monster.ProcessActionPoint` skips stunned creatures) | Compile time |
| `RaidMetadata.TurnNumber`, `TurnSystem.CanProcessPlayerTurn`, `UI.IsAnyShowing(typeof(DungeonHudScreen))` | Round counting, when the hotkey may fire | Compile time |
| `CombatLogSystem.AddMessageEntry`, `Data.Keybinding` | Combat log lines, hotkey clash warning | Compile time |

After a game update, run `.\build.ps1` again. A renamed compile-time member fails the build; a
renamed runtime target logs a `[StarPlatinum]` warning and only that feature switches off.
[`src/StarPlatinum/patch-targets.json`](src/StarPlatinum/patch-targets.json) lists every member
in the format of the verifier in
[Pompeoar/quasimorph-mods](https://github.com/Pompeoar/quasimorph-mods) (`tools/Verify`).

## Publishing to the Steam Workshop

1. Subscribe to the official *Developer Console Mod* on the Workshop and restart the game and
   Steam. It isn't currently loaded. Press `` ` `` in game to open the console.
2. Run `mod_createworkshopitem "C:\QUASIMORPH-JOJO\dist\StarPlatinum"` and note the item ID it
   prints.
3. Run `mod_updateworkshopitem <id> "C:\QUASIMORPH-JOJO\dist\StarPlatinum" TRUE`. `TRUE` uploads
   the thumbnail, and this is also how you push updates.
4. Make the item visible on its Workshop page.
5. Delete the `LocalUserPresets\StarPlatinum` copy. With two mods of the same unique name, the
   game loads only one and disables the other.

This is an unofficial fan mod. The thumbnail and all effects are original, so keep it that way
and don't add official JoJo art or audio to anything you publish.

## Project layout

```
build.ps1                       find game, build, stage, deploy
src/StarPlatinum/
  Plugin.cs                     [Hook] entry points
  ModConfig.cs                  config.json
  Features/TimeStop.cs          The World: freeze, round counting, cooldown, key check
  Features/OraBarrage.cs        Harmony postfix: extra hits
  Features/CombatLogText.cs     free-text combat log lines
  Fx/StandFx.cs                 on-screen effects (IMGUI) + audio source
  Fx/StandSounds.cs, SoundSynth.cs, WavReader.cs, FxTextures.cs
  modmanifest.json, patch-targets.json
media/thumbnail.png             Workshop image (tools/make-thumbnail.ps1 redraws it)
media/sfx-preview/*.wav         the synthesised sounds, for listening
dist/StarPlatinum/              build output = what gets uploaded
```
