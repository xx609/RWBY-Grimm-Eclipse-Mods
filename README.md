# Better Controller

An in-game gamepad editor for **RWBY: Grimm Eclipse** on Windows. Built for the Steam game version 1.10.0r with [GVK's mod loader](https://steamcommunity.com/sharedfiles/filedetails/?id=954097543) 1.9.0c.

## Install once

1. Close the game. In Steam, right-click **RWBY: Grimm Eclipse** and select **Manage → Browse local files**.
2. Open `BetterController-1.1.0-GVK-1.9.0c-local.zip`. Drag its **rwby-ge_Data** folder into **RWBY_GE**, beside `rwby-ge.exe`. Merge the folders and replace the matching files.
3. Launch normally. Click **Controller bindings** in the top right or press **F7**. GVK briefly shows the startup command. It disappears on its own.

The mod loads on every launch. No installer, script or trip to the Plugins menu is needed.

**Use this local ZIP only with the GVK 1.9.0c installation it was built from.** It replaces `Managed\Assembly-CSharp.dll` to fix GVK losing the plugin filename at startup. It also includes the original as `Assembly-CSharp.dll.before-better-controller`. Keep the ZIP private because it contains game files and a snapshot of your startup commands.

If you added commands to `rwby-ge_Data\StartUpCommands.txt` after the ZIP was made, keep your newer file when copying. Put `/loadPlugin BetterControllerPlugin.dll` on the first line once.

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

## Uninstall

To clear your saved layout first, select **Defaults** and **Apply & close**. Close the game and open `rwby-ge_Data`.

1. Remove the Better Controller line from `StartUpCommands.txt`. If it is the only command you can delete the file.
2. In `Plugins`, remove `BetterControllerPlugin.dll` and `BetterControllerPlugin_description.txt`.
3. To undo the GVK fix, open `Managed`. If you have not replaced GVK or installed another assembly mod since, move `Assembly-CSharp.dll` out of the folder and rename `Assembly-CSharp.dll.before-better-controller` to `Assembly-CSharp.dll`.

## For developers

Use PowerShell 7.2 or later on Windows with the .NET SDK installed. The automated tests also need the Windows .NET Framework 4 compiler and the 32-bit Mono runtime bundled with the game.

```powershell
.\Build.ps1 -Test
.\Build.ps1 -Test -Install
```

Pass `-GamePath 'D:\SteamLibrary\steamapps\common\RWBY_GE'` for a different Steam library. The build creates a ZIP and an unpacked folder in `dist`. Only `-Install` writes to the game directory.

The package builder verifies the exact GVK assembly and backup, keeps existing startup commands and includes the Better Controller command once. The compiler uses a separate reference under `build\refs` with invalid parameter names cleared so Roslyn can read GVK's assembly. Keep compiler references and test files out of the game.

Tests run the extracted plugin with the game's Mono runtime. They check the stock layout, swaps, saving and loading, special attack bindings, restoring defaults and simulated button input. A separate test runs GVK's startup parser with a test plugin and skips the Unity GUI in a disposable assembly copy. These tests leave Steam and your player profile alone.
