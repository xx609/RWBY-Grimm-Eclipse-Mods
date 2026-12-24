# GVK Startup

GVK Startup remembers plugin choices across launches of **RWBY Grimm Eclipse**. It works on its own with the supported Windows GVK 1.9.0c loader. No gameplay plugins are required.

## Install from the ZIP

1. Install GVK 1.9.0c for RWBY Grimm Eclipse 1.10.0r and close the game.
2. Extract the entire GVK Startup ZIP into a separate folder.
3. Open PowerShell 7.2 or later in that folder and run `.\Install.ps1`. For a different Steam library use `.\Install.ps1 -GamePath 'D:\SteamLibrary\steamapps\common\RWBY_GE'`.

The installer verifies the game assembly before making changes. It only accepts the tested GVK build or that same build with the startup repair already applied. An unrecognized assembly may be the original game, a different GVK version or another assembly mod. The package contains no game assemblies.

## Use the Plugins menu

Open **Mods → Mod Settings → More... → Plugins**. Leave **GvkStartup** enabled and click another plugin to switch it on or off. Reopen the menu to see its state. **True** means on and **False** means off. Turning off the last gameplay plugin leaves GVK Startup available.

The watcher reads GVK's menu flags and saves changes in `rwby-ge_Data\StartUpCommands.txt`. It works with GVK plugins placed directly in `rwby-ge_Data\Plugins`, including third-party DLLs. GVK cannot reliably reload nested plugin paths by filename. The watcher leaves missing plugins and unrelated commands alone.

Switching **GvkStartup** off removes its own startup command and pauses saving. Existing commands still run at launch. Select **GvkStartup** again in the menu to resume. Updating this package preserves a disabled choice.

## Repair and removal

The repair and the watcher have separate jobs. GVK already reads the startup file. The repair lets GVK pass the filename to `/loadPlugin`. It works even with an empty Plugins menu. If you only want the repair, run `.\Repair-GvkStartup.ps1 -Install` without installing the watcher.

Close the game before either removal step.

1. Run `.\Install.ps1 -Uninstall` to remove the watcher, its description and its command. This keeps the repair and your other startup commands.
2. Optionally run `.\Repair-GvkStartup.ps1 -Restore` to restore the original GVK assembly. This affects automatic loading for every plugin. Restore uses the verified `Assembly-CSharp.dll.before-gvk-startup` backup or the legacy `.before-better-controller` backup.

## Build from source

From this project in the repository, run `.\Build.ps1 -Test` with PowerShell 7.2+, the .NET SDK, the .NET Framework 4 compiler and the game installed. Add `-Install` to install just GVK Startup. The ZIP is in `dist`. The tests use a verified GVK assembly in a disposable game layout, the game's Mono runtime and stand-ins for Unity scene objects.
