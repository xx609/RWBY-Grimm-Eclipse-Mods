# Better Combat Ruby

Ruby's **Shoot** action (RT by default) applies the configured backward push on the ground and in the air, including the ranged finisher. Remapped Shoot controls work automatically. Only the primary local Ruby is affected.

In **Mods → Mod Settings → More... → Plugins**, click **BetterCombatRuby** to switch it on or off. Reopen the menu to see the new state. **True** means on and **False** means off. The choice takes effect immediately and carries over to the next launch. Your recoil multiplier stays saved.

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

The headless tests use the game's Mono runtime to exercise ability events, movement, interruptions and settings. They also test repeated installs in a temporary folder and GVK discovery on the local loader build. They do not launch Unity or simulate a full mission.
