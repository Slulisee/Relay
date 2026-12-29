# Scenes and batch editing

Scenes are reusable sequences of sounds and temporary voice changes. Each one can have a keyboard shortcut and a MIDI or gamepad assignment. A scene never connects devices, enables live output or clears mute.

## Build a sequence

1. Open **Scenes** from the board menu or preferences. The first visit offers a radio dispatch draft and a chain of board sounds. **New scene** starts empty.
2. Enter a name and length in milliseconds. Use a length between 100 and 180,000 ms.
3. Choose an absolute start time by typing milliseconds or clicking the timeline. Choose an action and click **Add cue**. Each scene holds up to 64 cues. Simultaneous cues run in list order.
4. Choose **Rehearse** to hear individual sounds privately on A1 or your Windows monitor. Rehearsal skips live voice changes, simultaneous mixing and looping. A connected monitor is required.
5. Assign an optional shortcut and choose **Save scene**. Enable live output separately before performing. **Live** starts a scene, and a second press stops it. An ordinary scene replaces the current performance. Up to four different scenes marked **Hold to run** can play together.

| Cue | Action |
|---|---|
| Play sound | Starts the selected sound. Search by name or tag in **Find sound**, then open the chooser. A blank search uses your current board. The chooser shows the first 80 matches. |
| Stop sound | Releases that scene’s instances of the selected sound. |
| Hold voice | Places a temporary voice over your selected voice. Choose a mic channel in Audio setup first. |
| Restore voice | Releases the temporary scene voice. Any other held voice remains eligible. |

A live scene uses the same clip edits, gain, cooldown, groups and fade settings as the board. A play cue requests a fresh start even for toggle pads. Scene end releases the sounds it started, including loop pads. Leave time for the last sound to finish. A deleted or missing source causes a validation error. Restore the sound or remove its cue.

**Hold to run** applies to the assigned keyboard, MIDI or gamepad button. Releasing it cancels future cues and releases that scene’s sounds and temporary voice. Click **Controllers** to learn a hardware assignment. See [Controller setup](Controllers.md). With two held scenes, the most recent active voice wins. Release the older scene first and the newer voice stays. Release the newer scene first and the older voice returns. A fifth simultaneous held scene is declined. Shared pad groups and the maximum copy limit still apply across scenes.

## Play a click when you let go

1. Edit a scene, enable **Hold to run** and set its length longer than your expected hold. The **Radio dispatch** draft already has hold enabled.
2. Under **Release sound**, select an existing pad. Use the search field above it to narrow the results by name or tag. A short click works well. To make one first, use **Create effect → Radio click** on your board. The headphone button previews that sound by itself. Press again to stop. The × clears the choice without deleting your pad.
3. Assign a shortcut and save, or assign a MIDI or gamepad button through **Controllers**. The optional ending occupies one of the 64 cue slots. Turning off **Hold to run** clears the ending from the draft.
4. With output enabled, hold the assigned control. Let go before the scene times out. Relay releases that scene’s sounds and voice, then plays the selected sound once. The scene list’s **Live** button still toggles playback. Pressing **Stop** or finishing a private rehearsal skips the ending.

The ending follows the pad’s saved audio edits, level, sends, cooldown and copy limits. Loop, linked voice, exclusive group, mute-others and stop-others actions are skipped for this one shot. **Clean** removes voice changes and leaves the release sound available. Use **Stop sounds** to cancel both. If the clip takes over 250 ms to load, Relay skips it.

Only a matching button-up or key-up can play the ending. A timeout, cancellation, lost controller, missed key-up, mute, disarm or route change skips it. A held scene with an ending also cancels when Relay detects a different foreground window. Windows scheduling affects detection. A late release from an old hold cannot finish its replacement.

## Stop a scene or restore your voice

**Clean** clears active and held voices. Playing sounds, scheduled sound cues and private rehearsals continue. Scenes and setlists already in progress skip their remaining voice changes, including voices linked to sounds. You can choose a fresh voice at any time. Starting the scene or setlist again restores its voice cues. Use **Stop sounds** to end playback and cancel pending cues. Muting, disarming and route changes also cancel pending cues.

The desktop dispatcher wakes for each due cue. Windows scheduling and device buffer size affect timing. A cue arriving over 250 ms late cancels the scene to avoid a burst of delayed sounds. Scenes are saved in Relay’s local settings. Packs carry sounds separately. On restart Relay restores the definitions and starts disarmed.

## Edit several sounds

Use Ctrl+click to select pads, Shift+click to extend a range, or Ctrl+A to select search results. **Edit batch** can add tags or a name prefix, adjust gain, move pads, change playback mode, star, normalize, clear shortcuts or delete multiple pads. For up to 11 pads, assign Ctrl+Alt+F1 through Ctrl+Alt+F11 in visible order. Conflicts prevent the assignment. Ctrl+Z reverses one library change, including a batch.

Choose **Build a scene in board order** to turn a selection into a draft. The chain uses edited clip durations and the three-minute limit. Check the end time and cue list before saving long selections. A looping pad continues until the scene ends unless you insert a stop cue.

## Developer verification

After building the current native release, run `powershell -NoProfile -File .\tests\Test-DesktopUI.ps1 -WithScenes`. The WPF tests exercise selection, save and undo, controller messages, cue validation, delayed-cue cancellation and shortcut conflicts. The optional [scene integration suite](../tests/SceneTests.cs) uses a separate temporary database and an isolated synthetic audio engine. It checks Clean during rehearsal and a held scene with both sound and voice cues. It also covers playback, restoration, cancellation during a pending load, mute and restart. It needs permission to open local test pipes. It does not attach to Voicemeeter or open recording devices.

The [native mixer tests](../native/tests/MixerTests.cpp) fill the ordinary queue with 1,024 voice changes during live and private playback. Once the engine receives Clean, the next audio block restores the dry voice while keeping both sounds. A later voice selection or pending voice lock still takes priority.

The [held-ending test](../tests/SceneEndTests.ps1) runs separately with a private simulated engine and temporary library. It checks the actual synthetic mix before, during and after the click, runs 1,000 cancel and re-press cycles with stale releases, and exercises overlapping scenes, interrupted loads, mute, controller loss and four interface languages. It does not measure a physical keyboard, controller, audio device or chat application.
