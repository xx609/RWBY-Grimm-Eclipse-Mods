# Better Controller

An in-game gamepad editor for **RWBY: Grimm Eclipse** on Windows. Built for the Steam game version 1.10.0r with [GVK's mod loader](https://steamcommunity.com/sharedfiles/filedetails/?id=954097543) 1.9.0c.

## Enable the plugin

**Each time you launch the game**, open **Mods → More... → Plugins** and click **BetterController** if it shows **False**. Choose **Back** to return to the main menu. The editor reloads your saved layout. GVK 1.9.0c lost the filename when loading this plugin through its startup command, so use the Plugins menu.

## Edit a layout

1. From the main menu, Settings or the in-game pause menu, press **F7**, click **Controller bindings**, or hold **LB + RB** (**L1 + R1**) for about a second.
2. Select an action with **A** / **Cross**, Enter or a click. Release the selection button, then press the desired controller button. Esc or Start cancels capture. Capture also times out after ten seconds.
3. Alternatively, use **left / right** or the on-screen arrows to preview a button and confirm with **A** / **Cross**, Enter or **Use button**. You can do this without a connected gamepad.
4. Choose **Apply & close** to save. **Defaults** stages the original layout. **Discard** closes without saving.

Use the D-pad, left stick or arrow keys to move. From the first action, press up to reach the bottom buttons. Outside capture, **B** / **Circle** or Esc backs out of the current step. F7 closes without saving.

### What changes

- Remap light, heavy and ranged attacks, jump, dodge/sprint, counter, interact/revive, center camera, power-up, taunt, skills and Ultimate.
- Choose any face button, bumper, trigger, stick click or D-pad direction. An occupied button swaps the two actions.
- Ultimate follows **Dodge + Interact** by default. To give it a dedicated button, pick a free one, such as the left stick click on the stock layout. To switch back, cycle Ultimate to the two-button choice.
- The layout is shared by the primary player's controllers on this Windows account. Unity stores it under the PlayerPrefs key `BetterController.v1`. Keyboard and mouse bindings, stick movement, camera axes, menu navigation, pause and scoreboard controls stay unchanged.
- The game's built-in tutorial icons can still show the original buttons. Other mods' shortcuts and additional split-screen players are outside the editor. A pad presented by Steam Input as an Xbox controller will use Xbox labels.

## Install or update

With the game closed and GVK already installed, copy `BetterControllerPlugin.dll` and `BetterControllerPlugin_description.txt` from the release ZIP or your build's `dist` folder into `RWBY_GE\rwby-ge_Data\Plugins`.

To uninstall, close the game and delete those two plugin files. To clear the custom layout first, choose **Defaults** and **Apply & close** before uninstalling.

## Build and test

Use PowerShell 7 on Windows with the .NET SDK installed. The automated tests also need the Windows .NET Framework 4 compiler and the 32-bit Mono runtime bundled with the game.

```powershell
.\Build.ps1 -Test
.\Build.ps1 -Test -Install
```

Pass `-GamePath 'D:\SteamLibrary\steamapps\common\RWBY_GE'` for a different Steam library. Omit `-Install` to build without changing the game folder.

The build targets the game's Unity libraries. It omits invalid parameter names in a local compiler reference under `build\refs` so Roslyn can read GVK's assembly. Do not install or distribute that reference. Only the two files in `dist` are needed.

The tests run the plugin with the original game assemblies using a standalone Mono host. They check the stock layout, swaps, saving and loading, special attack bindings, restoring defaults, and simulated button input. They do not start Steam or modify a player profile.
