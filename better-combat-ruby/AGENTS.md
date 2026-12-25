# Better Combat Ruby

These instructions apply to `better-combat-ruby/`. Read `README.md` for player controls and setup. Keep Ruby-specific changes here. The sibling plugins Better Controller and Better Sprint also use `../shared/`.

See [Resuming development](README.md#resuming-development) for prior verification and outstanding gameplay checks.

## Adding combat features

- Target the primary local `Ruby` during `GameState_Main` while player control is enabled. Follow game actions and ability events so remapped controls work.
- Put each new mechanic in a focused class directly under `src/`. The build collects top-level `*.cs` files there. Use C# 3 and the game's Unity Mono libraries.
- Keep the global `BetterCombatRubyPlugin` class and its static `Start()` and `Stop()` entry points for GVK. Handle repeated toggles, player replacement and scene transitions. Unsubscribe events and release temporary state on disable.
- Keep feature switches independent. At 1× recoil the opening dodge still needs physics ticks. Keep tagged dash input, movement and cleanup independent of the recoil coroutine.
- For the solo tagged dash, match `event_OnHit` to the finisher projectile's direct attack. The auto-aim target can differ from the victim. Preserve the separate ability and hit IDs used by `DashUltimate` so the game's database lookups leave ordinary Crescendo casts unchanged.

## Recoil and settings

- `BasicRanged` and `FinalRanged` identify Shoot. Several melee abilities also play `ShootFX`. Preserve the distinction and stop extra recoil on interruption.
- Both of the first two shots use `BasicRanged`. Match `RangedCombo[0].ID` to grant protection only on the opening kick. Preserve other sources of invincibility.
- After `WaitForFixedUpdate`, read `m_smoothPushSpeed` and queue only the extra horizontal displacement through `BaseCharacter.Move`. The game already applies the original push and handles collisions and gravity.
- Keep tuning in `BetterCombatRuby.ini`. The installer and plugin share `src/RecoilSettings.cs`. Preserve existing INI files when adding settings. Document new options and controls in `README.md`.
- The newer project or installed INI wins on install, with ties going to the project. Check the reported multiplier. The runtime reads the installed INI at startup.

## Build and verify

Run from this directory in PowerShell 7.2+ with the .NET SDK and a GVK-enabled game installation.

- Run `.\Build.ps1 -Test` for code changes. For local deployment, close RWBY and run `.\Build.ps1 -Test -Install`. Use `-GamePath` for a different folder containing `rwby-ge.exe`.
- Preserve the user's GVK toggle and other startup commands. A missing startup line on an existing install can mean the user disabled the plugin.
- Keep generated files in `build/` and `dist/`. Never install temporary game assemblies from `build/` or edit the game's managed DLLs for this plugin.
- For movement changes, test normal play, cancellation and character switches. For recoil, compare 1× with the selected multiplier on open ground, in the air and on the finisher. Check `rwby-ge_Data\output_log.txt` for `[Better Combat Ruby]`.
- Report headless tests and live gameplay checks separately. The Mono tests verify queued movement. Actual travel depends on the Unity scene and collisions.
