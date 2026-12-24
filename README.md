# RWBY mods

One standalone startup utility and three optional gameplay plugins for the Windows Steam version of **RWBY Grimm Eclipse 1.10.0r** with GVK **1.9.0c**.

| Project | In game |
| --- | --- |
| [GVK Startup](gvk-startup/README.md) | Repair startup command arguments and remember plugin toggles, even with no gameplay plugins installed. |
| [Better Controller](better-controller/README.md) | Remap inputs with F7, update action icons and lock onto enemies. |
| [Hold to Sprint](hold-to-sprint/README.md) | Hold Dodge to sprint and tune movement with SprintEditor. |
| [Better Combat Ruby](better-combat-ruby/README.md) | Adjust ranged recoil and dash to a tagged enemy for a free, reduced-damage Crescendo in solo play. [Development paused](better-combat-ruby/README.md#resuming-development). |

## Turn plugins on or off

Open **Mods → Mod Settings → More... → Plugins** and select a plugin. Reopen the menu to check its state. **True** means on and **False** means off.

Leave **GvkStartup** enabled to save choices in `rwby-ge_Data\StartUpCommands.txt`. The repair lets GVK load plugins at launch. The watcher saves changes for plugins placed directly in the Plugins folder. Each gameplay plugin can also be used on its own with manual activation.

## Build and test

Use PowerShell 7.2 or later, the .NET SDK and the Windows .NET Framework 4 compiler. The tests use the game's 32-bit Mono runtime. Close SprintEditor before rebuilding it.

Run from the repository root. Omit `-Test` for a build only.

```powershell
.\Build-All.ps1 -Test
```

To build one project, run its script directly. All build scripts accept `-GamePath` for a custom folder containing `rwby-ge.exe`.

```powershell
.\gvk-startup\Build.ps1 -Test
.\better-controller\Build.ps1 -Test
.\hold-to-sprint\Build.ps1 -Test
.\better-combat-ruby\Build.ps1 -Test
```

## Install

Close the game before adding `-Install`. To install **only GVK Startup**, run `.\gvk-startup\Build.ps1 -Test -Install`. To test and install all four projects in order, run the following command.

```powershell
.\Build-All.ps1 -Test -Install
```

GVK Startup runs first to repair the supported GVK installation. Hold to Sprint links the game to the project's INI for live editing. Better Combat Ruby uses the more recently edited INI from the project or game folder.

## Repository layout

Keep the project directories beside [shared](shared), which contains the build helpers and Mono test host. Only GVK Startup contains the [startup file editor](gvk-startup/src/StartupCommands.cs). The gameplay plugins have no runtime dependency on it.

Use Git from this root. Keep changes to one plugin in its directory and test all four after changing shared code. Each project keeps its generated files in `build` and `dist`. Keep old Better Controller ZIPs marked `-local` private because they contain game files.
