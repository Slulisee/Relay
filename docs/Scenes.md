# Scenes and batch editing

Scenes are reusable sequences of sounds and temporary voice changes. Each one can have a keyboard shortcut and a MIDI or gamepad assignment. A scene never connects devices, enables live output or clears mute.

## Check sounds before a performance

1. Save a scene. Open **Scenes → Check sounds** and pick the scene if several exist. For a saved setlist, choose it under **Setlists** and use **Check sounds** before playing.
2. Check missing library items, the ready count and estimated memory. Each pad counts once across repeated cues. The list includes every candidate for **Pick one**, held endings, setlist beds and alternate takes. A missing stop target also needs fixing. The list excludes temporary queue additions. Checking does not draw a take, play audio, start a voice, write a preference or open a route.
3. Choose **Keep ready** to add the entire group to your local [Ready list](Library.md#keep-a-sound-ready). The existing list stays in place. A missing reference, more than 64 combined reservations or a forecast over 64 MiB blocks the addition. Resolve the cause and retry.
4. Connect with output off and wait for confirmation. A paused game profile can defer preparation. **Prepare again** retries the list. A green light on your chat app still depends on the selected mic, talk key and mixer settings.

![The Check sounds panel after five confirmations on a simulated route](../docs/images/check-sounds.png)

The check uses library records and the current sample rate, with 48 kHz assumed offline. The memory estimate covers the resulting list. An edit or change of rate can alter it. The engine verifies actual bytes during preparation. For long sounds only the beginning at the trim point stays in memory. A successful check doesn't verify an external file that disappeared since the last scan or prepare a voice model.

## Keep short cues in time

Use **Audio clock** when the gap between sounds matters, for example a switch click and a short radio response. Relay sends the whole sound sequence to the mixer before playback. Once it starts, the mixer follows the audio samples even while the desktop redraws. Other scenes keep their existing timing.

1. Choose **Scenes → New scene**. Give it a name, set **Length** to **1000** ms and turn on **Audio clock**.
2. Add **Play sound** at **0** for the first pad. Add a different sound at **101**. Pick a short pad in Loop mode for each if you want to test the full sequence.
3. At **223**, add **Fade level** for the first pad. Set the target to **50%** and the fade time to **12** ms. At **407**, add **Stop sound** for the second pad. The first stops at scene end.
4. Save the scene. Choose **Check sounds → Keep ready** to reduce preparation time. Start with **Windows audio** and headphones only if you want to hear the full overlap privately. Enable local playback and use **Live** in Scenes on that local route. The separate **Rehearse** button plays a single private preview at a time using desktop timing.
5. For a live performance, select the intended route and enable it separately. The scene itself cannot arm the output. Stop the scene with its own button. **Stop sounds** ends all playback. Muting or disarming clears pending cues.

![The one-second example in the scene editor with two starts, a fade and a stop](../docs/images/audio-clock.png)

The ruler shows elapsed time. Click a marker to edit the cue, or click empty space to set the start time. When already editing, a second marker supplies its time. Use the cue list to reach overlapping markers by keyboard. In **At · ms**, ↑ and ↓ move 1 ms. Hold Shift to move 10 ms. The last cue must start before the end.

**Which sounds work?** Use clips up to eight seconds long. A longer source also works if the selected audio is entirely within the first quarter second of its prepared trim. A speed, pitch or reverse edit uses the rendered length. Supported actions include **Play sound**, **Pick one**, **Fade level**, **Stop sound** and a spoken cue already saved as audio. A **Show prompt** reminder follows the progress reported to the desktop. It may appear late or expire while the window is busy. Key presses, release sounds and cancellations still need to reach Relay.

Keep Audio clock off for live voice changes, restore actions and pads with a linked voice or cooldown. The ordinary clock remains available for streaming longer clips. If preparation exceeds 250 ms, the audio clock declines the start. Use **Keep ready**, wait for preparation and try again. A missing cached sound also rejects the batch. The next launch can reload it. Editing or replacing a participating pad cancels that running plan. The normal playback limit and protected sounds still apply when each trigger arrives.

## Build a sequence

1. Open **Scenes** from the board menu or preferences. The first visit offers a radio dispatch draft and a chain of board sounds. **New scene** starts empty.
2. Enter a name and length in milliseconds. Use a length between 100 and 180,000 ms.
3. Choose an absolute start time by typing milliseconds or clicking the timeline. Choose an action and click **Add cue**. Each scene holds up to 64 cues. Simultaneous cues run in list order.
4. Choose **Rehearse** to hear individual sounds privately on A1 or your Windows monitor and see timed prompts in Relay. Rehearsal skips live voice changes, simultaneous mixing and looping. A connected monitor is required.
5. Assign an optional shortcut and choose **Save scene**. Enable live output separately before performing. **Live** starts a scene, and a second press stops it. An ordinary scene replaces the current performance. Up to four different scenes marked **Hold to run** can play together.

| Cue | Action |
|---|---|
| Play sound | Starts the selected sound. Search by name or tag in **Find sound**, then open the chooser. A blank search uses your current board. The chooser shows the first 80 matches. |
| Fade level | Changes the gain of this scene’s copies of a pad over time. [Try the example](#lower-a-bed-for-a-spoken-line). |
| Pick one | Starts one of 2–12 different pads at the cue time. Rehearsing leaves the upcoming choice intact. |
| Show prompt | Displays a short line inside Relay for 250–15,000 ms or until the scene ends. |
| Stop sound | Releases that scene’s instances of the selected sound. |
| Hold voice | Places a temporary voice over your selected voice. Choose a mic channel in Audio setup first. |
| Restore voice | Releases the temporary scene voice. Any other held voice remains eligible. |

A live scene uses the same clip edits, gain, cooldown, groups and fade settings as the board. A play cue requests a fresh start even for toggle pads. Scene end releases the sounds it started, including loop pads. Leave time for the last sound to finish. A deleted or missing source causes a validation error. Restore the sound or remove its cue.

## Lower a bed for a spoken line

Try this four-cue scene with the starter **Room tone** loop. Allow about six seconds for the whole scene. The start times below are measured from the beginning of the scene.

| At · ms | Action | What to set |
|---|---|---|
| 0 | Play sound | Choose Room tone and click **Add cue**. |
| 300 | Fade level | Choose the same sound. Set **Target level** to 50% and **Fade time · ms** to 350. |
| 700 | Play sound | Click **Use speech template**, pick **Welcome**, fill in the name, then click **Add spoken cue**. |
| 2100 | Fade level | Set Room tone to 100% over 400 ms. Move this later for a longer announcement. |

![A scene with a fade to half level](../docs/images/fade-level.png)

A fade acts on all current copies of that sound started by this scene. Copies from the board or a different scene keep their level. A fade before a play does nothing. At the same timestamp put **Play sound** first. A later fade begins at the level reached so far. The range is 0–200% of the original level over 1–180,000 ms. Use **0%** to keep a loop moving silently or **Stop sound** to finish it. A pad with locked volume must be unlocked before setting a fade. Scene end can cut a fade short.

### Add a spoken cue

Choose **Play sound → Use speech template**. Relay lists [your saved templates](Speech.md#reusable-templates) and the two starter phrases. Fill each field once. **Preview** needs a connected monitor and plays privately. **Use a pad** returns to the regular sound picker. To replace a line, edit its Play cue, choose **Use speech template** and select **Replace with speech**.

![Filling a saved template for a scene](../docs/images/spoken-cue.png)

**Add spoken cue** renders the line locally with the chosen Windows voice and creates a pad with its filled transcript. While synthesis is running or paused by a game profile, **Cancel speech** returns to the filled fields. Save the scene separately. The pad remains in your library if you discard the scene. The filled values stay out of the template. An exported pad includes its transcript. If a voice is missing or a field is empty, the draft cue stays unchanged. Once created, a spoken cue works like any other recorded pad. Editing a template later leaves existing audio alone.

To hear just the fade, rehearse the loop and the fade cues first. Rehearsal has one private preview at a time. To check overlapping sounds, save the scene and use **Voice studio → Try my voice → Hear scene** for the opening three seconds with a temporary phrase. Use **Check sounds** before a live performance.

## Alternate takes and an on-screen reminder

1. In the scene editor, set **At · ms** to 0 and choose **Pick one**. Use **Add a choice** to select each take. Search by name or tag to include sounds from other boards. The × beside a choice removes it from the cue. Choose **Add cue**.
2. Set **At · ms** back to 0. Choose **Show prompt**, type a reminder such as *Hold talk now* and enter 1500 for **Display time · ms**. Choose **Add cue** again. The prompt and sound share the same scheduled start. Device buffering and a cold clip load can delay the audible sound.
3. Choose **Rehearse**. Repeating the rehearsal gives you the same upcoming choice. Save the scene to use it live. For a private comparison with a temporary recording, **Voice studio → Try my voice → Hear scene** mixes the first three seconds of a saved scene with your phrase. It uses the same sound choices and skips visual prompts.

With the ordinary clock, a live pick advances the draw when the cue is due, even if a cooldown or playback limit prevents an audible start. Cancel before the cue to keep that draw. With **Audio clock**, Relay remembers a pick when it sees the mixer accept the start. If all 16 voices are protected and the start is rejected, the same pick can return. Within each scene Relay avoids the previous pick whenever possible. With two choices this can mean alternating between them. The saved starting sequence returns when you restart Relay. Pick history stays in memory. All candidates must be available. Each group counts as a single cue toward the scene limit.

A prompt accepts one line up to 64 characters. It appears above Relay’s status area without switching windows or sending text to a game, chat or OBS. Keep Relay visible to see it. For overlapping held scenes, the newest scene with an active prompt takes precedence. An older prompt returns only if its own time remains. Within one scene each new prompt replaces the previous one, so the last prompt at a shared time wins. **Stop sounds**, mute, disarm and route loss clear the prompts.

## Hold scenes together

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

With **Audio clock** off, the desktop dispatcher wakes for each due cue. Windows scheduling and device buffer size affect timing. A cue arriving over 250 ms late cancels the scene to avoid a burst of delayed sounds. Scenes are saved in Relay’s local settings. Packs carry sounds separately. On restart Relay restores the definitions and starts disarmed.

## Edit several sounds

Use Ctrl+click to select pads, Shift+click to extend a range, or Ctrl+A to select search results. **Edit batch** can add tags or a name prefix, adjust gain, move pads, change playback mode, star, normalize, clear shortcuts or delete multiple pads. For up to 11 pads, assign Ctrl+Alt+F1 through Ctrl+Alt+F11 in visible order. Conflicts prevent the assignment. Ctrl+Z reverses one library change, including a batch.

Choose **Build a scene in board order** to turn a selection into a draft. The chain uses edited clip durations and the three-minute limit. Check the end time and cue list before saving long selections. A looping pad continues until the scene ends unless you insert a stop cue.

## Developer verification

After building the current native release, run `powershell -NoProfile -File .\tests\Test-DesktopUI.ps1 -WithScenes`. The WPF tests exercise selection, save and undo, controller messages, cue validation, delayed-cue cancellation and shortcut conflicts. The optional [scene integration suite](../tests/SceneTests.cs) uses a separate temporary database and an isolated synthetic audio engine. It checks Clean during rehearsal and a held scene with both sound and voice cues. It also covers playback, restoration, cancellation during a pending load, mute and restart. It needs permission to open local test pipes. It does not attach to Voicemeeter or open recording devices.

The [native mixer tests](../native/tests/MixerTests.cpp) fill the ordinary queue with 1,024 voice changes during live and private playback. Once the engine receives Clean, the next audio block restores the dry voice while keeping both sounds. A later voice selection or pending voice lock still takes priority.

The [held-ending test](../tests/SceneEndTests.ps1) runs separately with a private simulated engine and temporary library. It checks the actual synthetic mix before, during and after the click, runs 1,000 cancel and re-press cycles with stale releases, and exercises overlapping scenes, interrupted loads, mute, controller loss and four interface languages. It does not measure a physical keyboard, controller, audio device or chat application.

The [scene action test](../tests/SceneActionTests.ps1) checks 1,000 reproducible choices, a full 64-cue plan, prompt expiry and priority, late cancellation, saved settings and four localized editors. It also checks the frequency of the selected sound against the two unselected sounds in the simulator’s processed mix.
