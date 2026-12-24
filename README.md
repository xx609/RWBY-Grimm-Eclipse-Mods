# RWBY mods

Three independent plugins for the Windows Steam version of **RWBY Grimm Eclipse 1.10.0r** with GVK **1.9.0c**. Each project builds its own DLL and has its own settings and version.

| Project | In game |
| --- | --- |
| [Better Controller](better-controller/README.md) | Remap inputs with F7, update action icons and lock onto enemies. |
| [Hold to Sprint](hold-to-sprint/README.md) | Hold Dodge to sprint and tune movement with SprintEditor. |
| [Better Combat Ruby](better-combat-ruby/README.md) | Adjust ranged recoil and dash to a tagged enemy for a free, reduced-damage Crescendo in solo play. [Development paused](better-combat-ruby/README.md#resuming-development). |

## Turn plugins on or off

Open **Mods → Mod Settings → More... → Plugins** and select a plugin. Reopen the menu to check its state. **True** means on and **False** means off.

Each selection adds or removes that plugin's command in `rwby-ge_Data\StartUpCommands.txt`. The choice survives game restarts and plugin updates. New installs start enabled. Automatic loading requires the GVK startup repair included with Better Controller.

## Build and test

Use PowerShell 7.2 or later, the .NET SDK and the Windows .NET Framework 4 compiler. The tests use the game's 32-bit Mono runtime. Close SprintEditor before rebuilding it.

Run from the repository root. Omit `-Test` for a build only.

```powershell
.\Build-All.ps1 -Test
```

To build one project, run its script directly. All four build scripts accept `-GamePath` for a custom folder containing `rwby-ge.exe`.

```powershell
.\better-controller\Build.ps1 -Test
.\hold-to-sprint\Build.ps1 -Test
.\better-combat-ruby\Build.ps1 -Test
```

## Install

Close the game before adding `-Install`. To test and install all three projects in order, run the following command.

```powershell
.\Build-All.ps1 -Test -Install
```

Better Controller runs first so it can apply the startup repair to a supported GVK installation. Hold to Sprint links the game to the project's INI for live editing. Better Combat Ruby uses the more recently edited INI from the project or game folder.

## Repository layout

Keep the project directories beside [shared](shared). The compiler embeds [StartupCommands.cs](shared/StartupCommands.cs) in each plugin. Players can install a single plugin without a shared runtime DLL. The build helpers, Mono test host and startup tests also live in `shared`.

Use Git from this root. Keep changes to one plugin in its directory and test all three after changing shared code. Each project keeps its generated files in `build` and `dist`. **Keep the local Better Controller ZIP private** because it includes game assemblies and may contain a snapshot of startup commands.
