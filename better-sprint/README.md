# Better Sprint

Tap **Dodge** for the usual evade. Keep holding it and move to flow into a low sprint as the evade finishes. Release Dodge to ease back to running. The default bindings are **Left Shift**, **LB** on Xbox and **L1** on PlayStation. The plugin follows remaps, including changes made in Better Controller.

The field of view widens smoothly by **15%** at full sprint. For example, 80° becomes 92°. The camera follows **Accelerate** and **Ease out** and returns to your regular FOV when you stop or interrupt a sprint.

The game already accelerates its usual run when Dodge is held. This plugin replaces that speed adjustment and plays an original, editable stride. It leaves the initial dodge, cooldown, Ultimate combo and power-ups under the game's control.

## Install on this PC

Better Sprint replaces Hold to Sprint. The installer renames the startup entry, preserves its enabled or disabled state and removes the old plugin files. To bring settings from another copy of the old project, copy its `HoldToSprint.ini` to `BetterSprint.ini` before opening the editor.

Built for the Windows Steam version of RWBY Grimm Eclipse 1.10.0r with GVK 1.9.0c. Install [GVK Startup](../gvk-startup/README.md) separately for automatic loading and saved menu choices.

1. Close RWBY. If you have the ZIP, extract it to its own folder first. Keep this folder where you want to edit the sprint.
2. Open **SprintEditor.exe**, choose **Game setup** and check the folder containing **rwby-ge.exe**. Click **Install or update**.
3. Launch the game normally. In a mission, move and hold Dodge. Let go, then try tapping Dodge and jumping to check the transitions.

In **Mods → Mod Settings → More... → Plugins**, click **BetterSprint** to switch it on or off. Reopen the menu to see the new state. **True** means on and **False** means off. Your sprint settings stay saved.

The installer copies the plugin and description into `rwby-ge_Data\Plugins` and writes a small `BetterSprint.project` file pointing to this folder's settings. With GVK Startup, switching it on or off adds or removes its line in `rwby-ge_Data\StartUpCommands.txt`. Choose **Install or update** again after moving the project or rebuilding the plugin. Updates preserve your on/off choice.

For a different Steam library, use **Browse** in **Game setup**. With an original, unpatched GVK 1.9.0c loader, use the load command in game after launch. That loader drops plugin filenames at startup.

## Tune the sprint

Open **SprintEditor.exe** beside **BetterSprint.ini**. You can preview changes without launching the game.

- Click **Pause** or drag the bar below the runner to scrub. Click **Speed** to cycle between quarter, half and full preview speed. This button only affects playback in the editor.
- Change a slider or type a value in its number box. Try **Forward lean** and **Arm trail** first. A shorter **Stride length** produces quicker steps at the same movement speed.
- Select **Foot travel**, **Foot lift**, **Toe pitch**, **Arm drive** or **Elbow bend** and drag any of the 16 points vertically. Hold **Shift** before dragging for fine adjustments of 1° per pixel on angle tracks or 0.01 per pixel on the other tracks. Editing pauses on that key. The curve loops back to key 1. The right side follows eight keys later.
- Click **Save to project**. The plugin checks the file every 0.75 seconds, including during a mission. The previous file is saved as `BetterSprint.ini.bak`. **Reload file** discards unsaved changes after confirmation. **Defaults** loads the settings embedded at build time. Save to apply them.

The editor shows a side view of a neutral figure running straight at full speed. It uses the plugin's leg solver. The gold shaft illustrates an estimated two-handed grip. The game supplies each character's own shoulder motion, weapon and grip. Check turning and costume clearance in game.

| Adjustment | What changes |
| --- | --- |
| Hold delay | How long Dodge must be held. The timer runs during the evade. |
| Run speed | Multiplier relative to regular movement. Set it to 1 to keep the pose at normal speed. |
| Accelerate and Ease out | Seconds to reach full sprint and to leave it while moving. |
| Stick threshold | Minimum analog deflection. Raise it to avoid triggering on gentle movement. |
| Forward lean and Turn lean | Each ranges from −90° to 90°. Negative values reverse the direction. |
| Body twist | −90° to 90°. Drive turns the hips and spine. Custom shoulder rotation blends in with custom arm weight. |
| Arm trail and Arm swing | Each ranges from −180° to 180°. Trail sets the resting angle. Swing sets the angle per unit of arm drive. |
| Custom arm weight | At 0, the game controls chest twist, shoulder rotation and grip. Forward lean and turn lean still apply. Raising the weight enables Arm trail, Arm swing and Elbow bend. At 1, the custom arm keys take full effect. |
| Hip bounce | Vertical bob per footfall. |
| Foot travel | The angle from hip to ankle. −90° reaches straight back, 0° points down and +90° reaches straight forward. |
| Foot lift | Target ankle height in fractions of leg length. At steep travel angles the leg straightens and the ankle rises to keep the requested angle. |
| Toe pitch | −180° to 180°. Positive pitch points the toes down. |
| Body drive / Arm drive | The same 16 keys control body twist and custom arm swing. Values range from −2 to 2. The editor calls this Body drive when custom arm weight is zero. |
| Elbow bend | −180° to 180° relative to the upper arm. Positive angles bend the forearm forward. Older settings follow arm drive until you edit the first elbow key. |

You can also edit **BetterSprint.ini** in a text editor. Keep every setting and all 16 numbers per track, using decimal points. Use `FootTravelDegrees` for angles. Older `FootTravel` rows use distances and convert to degrees when you first edit that track. Invalid edits leave the last valid settings active. Look for **[Better Sprint]** in `rwby-ge_Data\output_log.txt` for the settings path or errors.

## Scope and removal

This affects the primary local player. The animation runs on the local client. Other clients do not receive a new animation asset. The sprint yields to dodges, jumps, attacks, hits, interactions, forced walking, cutscenes and menus. Unsupported custom skeletons retain the game's run animation.

To remove the plugin, close RWBY, then choose **Game setup → Uninstall** in the editor. It removes its startup line, DLL, description and project link. Your editor and settings stay here.

## Build from source

Close the editor and run `.\Build.ps1 -Test` from this project folder with PowerShell 7.2+, the .NET SDK, the Windows .NET Framework 4 compiler and the installed game with GVK. Use `-GamePath` for a custom library. The build produces **SprintEditor.exe**, the plugin in **dist\Plugins**, and a ZIP with the installer, editor and settings. Add `-Install` with the game closed to run the editor's installer from PowerShell.

- **src\Sprint.cs** contains the blend, distance-based cycle, periodic splines and two-link leg solver.
- **src\SprintRig.cs** fits the stride to the current skeleton in LateUpdate. It restores the original bone transforms before the next animation evaluation.
- **src\Plugin.cs** handles GVK startup, input, speed and settings reload. **src\Settings.cs** validates the editable file.
- **editor** contains the Windows Forms preview. **tests** runs the compiled plugin under the game's Mono runtime, exercises installation in a temporary folder and checks GVK type discovery on the local loader build. The headless tests stop before creating Unity scene objects.
