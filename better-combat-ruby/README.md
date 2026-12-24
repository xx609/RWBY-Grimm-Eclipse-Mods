# Better Combat Ruby

**Development paused · v0.2.0 · 24 December 2026**

The player tested the tagged dash and confirmed that the basic sequence works. The prototype remains installed. [Resume with the gameplay checks](#resuming-development) before changing the animation or tuning.

Ruby's **Shoot** action (RT by default) applies the configured backward push on the ground and in the air, including the ranged finisher. Remapped Shoot controls work automatically. Only the primary local Ruby is affected.

In **Mods → Mod Settings → More... → Plugins**, click **BetterCombatRuby** to switch it on or off. Reopen the menu to see the new state. **True** means on and **False** means off. The choice takes effect immediately and carries over to the next launch. Your recoil multiplier stays saved.

## Dash to a tagged enemy

In solo play, land the **third shot** of Ruby's ranged combo on a surviving enemy. A red **TAG** with a shrinking timer appears over the enemy the projectile struck. Splash and electric chain hits cannot earn or transfer the tag.

Use **Shoot** again within **1.5 seconds of impact**. Ruby fires behind her, dashes to the enemy's front and immediately starts her equipped Crescendo. It costs no meter and deals **10% of normal damage** on each hit. The game also treats a held Shoot button that repeats as another shot. The dash works at 1× recoil.

The tag disappears on use, expiry or target death. If Ruby gets hit during the dash, loses control or cannot reach the enemy, the follow-up stops. After expiry, Shoot starts the normal combo. This prototype uses the game's shooting and ultimate animations. The follow-up is disabled when other players are connected because their games would not recognize its temporary damage records.

## Adjust recoil

Close RWBY, edit `BetterCombatRuby.ini` in the project and run `.\Build.ps1 -Install`. The installer prints the active multiplier. Use `1` for the original push, `1.5` for 50% more or `3` for triple recoil. Supported values range from 1 to 4.

You can also edit `rwby-ge_Data\Plugins\BetterCombatRuby.ini` directly and restart the game. On install, the most recently edited INI wins. The installer checks the value before copying files. The plugin falls back to 1.5 if the game file is missing or invalid at startup.

For a quick comparison, stand still on open ground, tap Shoot, then try a full combo and a jump shot. Walls can limit actual travel. Check `rwby-ge_Data\output_log.txt` for `[Better Combat Ruby]` to see the startup value and confirmation when the game first receives extra movement.

## Build and install

This project targets RWBY Grimm Eclipse 1.10.0r on Windows with GVK 1.9.0c and the existing GVK startup fix. Close the game and run the following in PowerShell 7.2+ with the .NET SDK installed.

```powershell
.\Build.ps1 -Test -Install
```

Use `-GamePath` to specify a different folder containing `rwby-ge.exe`. Omit `-Install` to build locally. The plugin, description and project settings are in `dist\Plugins`. The first install enables the plugin. Switching it on or off adds or removes its own line in `rwby-ge_Data\StartUpCommands.txt`. Updates preserve that choice. The build and tests keep temporary game references in `build`. Both output folders are ignored by Git.

To uninstall, close the game, remove `/loadPlugin BetterCombatRubyPlugin.dll` from `rwby-ge_Data\StartUpCommands.txt` and remove `BetterCombatRubyPlugin.dll`, `BetterCombatRubyPlugin_description.txt` and `BetterCombatRuby.ini` from `rwby-ge_Data\Plugins`.

## Implementation

`src\Plugin.cs` listens for Ruby's `BasicRanged` and `FinalRanged` abilities. After each physics step, it reads the game's smoothed backward push and adds the extra horizontal movement through `BaseCharacter.Move`. The game handles collisions. If the private speed field is unavailable, the plugin logs a warning and leaves movement unchanged.

`src\ShotTag.cs` matches Ruby's hit event against the direct attack of the `FinalRanged` projectile. `src\TaggedDash.cs` consumes Shoot before normal input handling, fires a backward bullet and queues movement through `BaseCharacter.Move`. `src\DashUltimate.cs` registers temporary copies of the equipped ability and hit data for the game's ID lookups. The plugin releases these copies after the cast or on interruption.

The headless tests use the game's Mono runtime to exercise ability events, tag timing, queued movement, damage lookups, interruptions and settings. They also test repeated installs in a temporary folder and GVK discovery on the local loader build. They do not launch Unity or simulate a full mission.

## Resuming development

### Verified at the pause

- **Build and install** — `.\Build.ps1 -Test -Install` passed. The installed plugin kept `RecoilMultiplier=3` and the existing GVK startup commands.
- **Headless tests** — The Mono tests covered direct and critical hits, splash and chain exclusion, single use, the 1.5-second cutoff, movement requests, character replacement and cleanup. They verified the free cast's damage records for single-hit and upgraded Crescendo and checked that the paid version kept its cost and damage.
- **Live play** — The solo tutorial log confirmed plugin startup, extra recoil and a direct finisher hit. The player separately confirmed basic functionality. The exact damage and meter behavior still need an in-game comparison.

### Next gameplay checks

1. Run `.\Build.ps1 -Test` from this folder. In solo play, choose a Grimm that can survive the full three-shot combo. A lethal finisher gives Ruby no target to dash to.
2. With several enemies nearby, confirm only the directly struck enemy shows **TAG**. Let the timer expire and verify the next Shoot starts a normal combo. Repeat with a fresh tag and use Shoot just before expiry. Check both taps and held Shoot.
3. Start with an empty ultimate meter. Confirm Ruby fires backward, reaches the marked enemy's front and casts once. Compare each hit against a paid Crescendo with the same upgrades and damage multiplier. Check for 10% damage and no meter spent, then verify the next paid cast works normally.
4. Check moving enemies, walls, air shots, interruptions, target death, character changes and plugin toggles. Repeat at 1× and 3× recoil. Check `rwby-ge_Data\output_log.txt` for `[Better Combat Ruby]` during the run. The plugin logs the first tag and the first free cast separately.

The more elaborate animation is deferred. The optional local reference `dash-attack-reference.mp4` is ignored by Git.
