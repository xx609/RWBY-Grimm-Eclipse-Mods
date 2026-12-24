# Better Controller

An in-game controller, keyboard and mouse editor with live action icons and an enemy lock-on camera for **RWBY: Grimm Eclipse** on Windows. Built for the Steam game version 1.10.0r with [GVK's mod loader](https://steamcommunity.com/sharedfiles/filedetails/?id=954097543) 1.9.0c.

## Install once

1. Close the game. In Steam, right-click **RWBY: Grimm Eclipse** and select **Manage → Browse local files**.
2. Open `BetterController-1.4.1-GVK-1.9.0c-local.zip`. Drag its **rwby-ge_Data** folder into **RWBY_GE**, beside `rwby-ge.exe`. Merge the folders and replace the matching files.
3. Launch normally. If **BetterController** is off, select it in **Mods → Mod Settings → More... → Plugins** to turn it on. Click **Key bindings** in the top right or press **F7**.

In **Mods → Mod Settings → More... → Plugins**, click **BetterController** to switch it on or off. Reopen the menu to see the new state. **True** means on and **False** means off. The choice takes effect immediately and carries over to the next launch. Switching off restores the original controls and keeps your saved F7 layout for next time.

**Use this local ZIP only with the GVK 1.9.0c installation it was built from.** It replaces `Managed\Assembly-CSharp.dll` to fix GVK losing the plugin filename at startup. It also includes the original as `Assembly-CSharp.dll.before-better-controller`. Keep the ZIP private because it contains game files.

The plugin saves your choice by adding or removing its own line in `rwby-ge_Data\StartUpCommands.txt`. A ZIP built for a first install includes a snapshot of this file with Better Controller enabled. Keep your newer file if you have since changed any settings. Update ZIPs leave this file alone.

## Unbind or reset controls

Open **F7** and choose **Controller**, **Keyboard & mouse** or **More keys**. Use **Tab** or either bumper to switch tabs. The **More keys** tab includes movement, menus, chat, scoreboard and the second lock-on shortcut.

| Change | Mouse | Keyboard | Xbox / PlayStation |
| --- | --- | --- | --- |
| Clear the selected binding | Unbind | Delete | X / Square |
| Restore the selected default | Reset | R | Y / Triangle |

**Reset controller** restores the gamepad layout. **Reset keyboard** restores both keyboard tabs, including mouse buttons. **Reset all** restores both devices. Choose **Apply & close** to save or **Discard** to keep your previous settings. Nothing is saved when you switch tabs.

Clearing one device keeps the other device's binding. An unbound dynamic prompt shows a dash. Clearing Dodge or Interact disables the controller Ultimate combo until both buttons are assigned. You can still give Ultimate a dedicated button. Reset the Ultimate row to return to the combo.

## Action icons

- **Keyboard and mouse** — Use **F7 → Keyboard & mouse** to save changes. Prompts also follow live changes made in GVK's **Mods → Key Bindings** menu.
- **Controller** — Open **F7**, change a button and choose **Apply & close**. Swapped actions update together. A dedicated Ultimate displays one button. The combo displays both buttons.

The game switches icons as you switch devices. For example, assigning Skills to **K** and **Y / Triangle** makes the **New Skills** prompt show the appropriate one. Steam Input can present a PlayStation controller as an Xbox controller, in which case the game shows Xbox labels.

The mod follows all 14 dynamic prompts, including Counter, Interact, Team Attack, Jump, Skills, power-ups and Ultimate. It reuses the game's artwork and supplies missing icons from the plugin. Mouse buttons are labeled M1 through M9 and the number pad uses an N prefix. Static help illustrations and text with printed button names stay unchanged.

## Lock the camera onto an enemy

Face a nearby enemy and **click the left stick (L3)**. A white diamond marks the target. As you move, the camera turns to keep that enemy in view. Press the same button again to release.

| Action | Controller | Keyboard or mouse |
| --- | --- | --- |
| Lock on or release | LS click / L3 | Middle mouse button or G |
| Switch to the left or right | Flick the right stick sideways | Left / right arrow or scroll the mouse wheel |
| Release and face forward | Center camera (LT / L2 by default) | Use your existing Center camera binding if assigned |

Return the stick to center before flicking it again. The camera favors visible enemies near the middle of the screen, with a preference for closer enemies. Once locked, mouse and stick movement no longer turn the camera freely. Attacks still use the game's own targeting. You can jump and dodge normally.

When a target dies, the camera looks for another visible enemy. It releases if none are nearby, the target moves too far away, a wall blocks the view for more than 0.75 seconds, or you leave gameplay.

To change the controller button, open **F7 → Controller → Lock on / release**. Assigning the right stick click will swap it with **Use power-up** on the default layout. Set or clear **G** under **Keyboard & mouse → Lock on / release** and middle click under **More keys → Lock on / alternate**.

## Edit a layout

1. From the main menu, Settings or the in-game pause menu, press **F7**, click **Key bindings**, or hold **LB + RB** (**L1 + R1**) for about a second.
2. Choose a tab. Select an action with **A** / **Cross**, Enter or a click. Release the selection button, then press the new controller button, key, key combination or mouse button. Esc or Start cancels capture. Capture also times out after ten seconds.
3. On the controller tab, you can also use **left / right** or the on-screen arrows to preview a button and confirm with **A** / **Cross**, Enter or **Use button**. You can do this without a connected gamepad.
4. Choose **Apply & close** to save. **Discard** closes without saving.

Use the D-pad, left stick or arrow keys to move. From the first action, press up to reach the bottom buttons. Outside capture, **B** / **Circle** or Esc backs out of the current step. F7 closes without saving.

### What changes

- Remap light, heavy and ranged attacks, jump, dodge/sprint, counter, interact/revive, center camera, power-up, taunt, skills, Ultimate and lock-on.
- Choose any face button, bumper, trigger, stick click or D-pad direction. An occupied button swaps the two actions. If an unbound action takes an occupied button, its previous owner becomes unbound.
- Ultimate follows **Dodge + Interact** by default. To give it a dedicated button, pick a free one, such as D-pad right on the stock layout. To switch back, cycle Ultimate to the two-button choice.
- Unity stores the primary player's layout under the PlayerPrefs keys `BetterController.v1` and `BetterController.Keyboard.v1`. Previous controller layouts are preserved. F7 and the editor's navigation shortcuts stay available even if you clear gameplay controls.
- Other mods' shortcuts and additional split-screen players are outside the editor.

## Uninstall

To restore defaults first, select **Reset all** and **Apply & close**. Close the game and open `rwby-ge_Data`.

1. Remove the Better Controller line from `StartUpCommands.txt`. If it is the only command you can delete the file.
2. In `Plugins`, remove `BetterControllerPlugin.dll` and `BetterControllerPlugin_description.txt`.
3. Keep the GVK fix if you use automatic loading for other plugins. To undo it, open `Managed`. If you have not replaced GVK or installed another assembly mod since, move `Assembly-CSharp.dll` out of the folder and rename `Assembly-CSharp.dll.before-better-controller` to `Assembly-CSharp.dll`.

## For developers

Use PowerShell 7.2 or later on Windows with the .NET SDK installed. The automated tests also need the Windows .NET Framework 4 compiler and the 32-bit Mono runtime bundled with the game.

```powershell
.\Build.ps1 -Test
.\Build.ps1 -Test -Install
```

Pass `-GamePath 'D:\SteamLibrary\steamapps\common\RWBY_GE'` for a different Steam library. The build creates a ZIP and an unpacked folder in `dist`. Only `-Install` writes to the game directory.

The package builder verifies the exact GVK assembly and backup. If the plugin DLL is already present, the builder treats this as an update and preserves its on/off state. The compiler uses a separate reference under `build\refs` with invalid parameter names cleared so Roslyn can read GVK's assembly. Keep compiler references and test files out of the game.

Tests run the extracted plugin with the game's Mono runtime. They check the stock layout, upgrades from older saves, swaps, special attack bindings, restoring defaults, simulated button input, target selection, stick flicks, camera heading and camera input filtering. The prompt tests cover the 14 action mappings, keyboard and controller changes on the same action, mouse buttons, key combinations and embedded icon coverage. A separate test runs GVK's startup parser with a test plugin and skips the Unity GUI in a disposable assembly copy. These tests leave Steam and your player profile alone.
