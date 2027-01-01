# Relay

[English](docs/Handbook.md) · [Deutsch](docs/Start-DE.md) · [Français](docs/Start-FR.md) · [Español](docs/Start-ES.md)

A free Windows soundboard and live voice changer. Preview a clip in your headphones, perform it through your chat mic, and get back to a clean voice with one key. No account, subscription or cloud processing.

**[Download the Windows x64 preview](https://github.com/Slulisee/Relay/releases/tag/v0.11.0)** · [Installation and handbook](docs/Handbook.md) · [What's been tested](docs/Testing.md) · [MIT license](LICENSE)

![Relay's eight starter pads in the Paper theme, rendered in the offline test harness](docs/images/board.png)

## First sound in headphones

1. Get **RelaySetup.exe** from [Releases](https://github.com/Slulisee/Relay/releases/tag/v0.11.0) and choose **Install Relay**. The installer follows Windows and has a four-language selector. The preview is unsigned. Checksums and a portable ZIP are included with the release.
2. Open **Audio setup → Windows audio**. Choose headphones for the monitor and leave the broadcast output empty. Click **Connect** in the panel.
3. Click the **headphones** on Glass ping. You should hear a short cue locally. Use **Enable Local** to play the board without a broadcast device.

## Put Relay in your microphone

| If you have | Choose in Relay | Choose in the game or call |
|---|---|---|
| [Voicemeeter Potato](docs/Handbook.md#voicemeeter-potato) | Potato with your physical mic on strip 1 as the only source feeding B1 and headphones on A1 | Voicemeeter Out B1 |
| [Windows and a virtual cable](docs/Handbook.md#windows-with-a-virtual-cable) | Physical mic, headphones and the cable's playback side, for example CABLE Input | The paired recording side, for example CABLE Output |
| [Headphones only](docs/Handbook.md#headphones-only) | Windows audio, no broadcast device | Local use only |

**Voicemeeter is optional.** Windows needs a render-to-capture bridge for other apps to receive the mix. Relay does not install a virtual mic driver. [VB-CABLE](https://vb-audio.com/Cable/) is one separate option.

Press **F1 → Soundcheck** and run **Check microphone**. If the correct side appears, confirm it. Enable the output only when ready. An ordinary pad press now sends audio. The headphones button remains local. **Stop sounds** stops clips, **Clean** removes voice processing. Use a hardware or mixer master mute for privacy because the original Potato mic can return on disconnect.

## New in 0.11.0

**Run a set from your phone.** Start a [setlist](docs/Setlists.md) on the PC. Your [phone](docs/Remote.md#run-a-set-from-your-phone) shows what’s playing and what follows. Skip a cue, finish with the outro or stop just the set. Edit repeated requests individually on the desktop, even when two of them use the same sound.

**Hear the live effect before you switch.** [Voice lab](docs/Voices.md#compare-a-recording-in-voice-lab) now starts with the live pitch effect and your enabled rack on the Timbre track. Detailed pitch remains available for offline clips.

**See what a tap will do.** A playing pad shows its next action on both screens. The phone distinguishes B1, a selected Windows output, headphones and simulation.

## 0.10.2

**Keep your edits under control.** If the library is busy, a failed save can no longer remove a watched folder or change a saved effects rack, speech template or pronunciation the next time you save something else. Both pronunciation fields stay filled so you can retry.

**Find your place after selecting sounds.** Press **Enter** or **Escape** on **Done** to return to the selection button. Windows accessibility tools can follow controls as you scroll through Voice studio.

[How to retry a save](docs/Handbook.md#retry-a-save) · [Test details](docs/Testing.md#0102-save-errors-and-accessible-controls)

## 0.10.1

**Find the right pad by keyboard.** Press **Ctrl+K**, type a few letters and press **Down**. **Home** and **End** jump to the first or last sound. **Page Up** and **Page Down** keep you on the same kind of button, including private preview. If a button has scrolled completely out of sight, the first Enter or Space brings it back silently.

The editor now fits shorter windows, and voice buttons report their state to Windows accessibility tools. If a library write fails, Relay keeps the saved version of your scenes, bindings, setlists and voice presets. [Keyboard guide](docs/Handbook.md#keyboard-and-controllers) · [Test details](docs/Testing.md#0101-keyboard-navigation-and-save-recovery)

## 0.10.0

**Put six sounds under your thumb.** Open [Phone remote](https://github.com/Slulisee/Relay/blob/v0.11.0/docs/Handbook.md#phone-remote) on the PC. After pairing, tap [Quick pads](https://github.com/Slulisee/Relay/blob/v0.11.0/docs/Remote.md#quick-pads) on your phone. Choose sounds from across the library without playing them. Stop and Mute stay within reach, even while you hold a sound with another finger.

![Six Quick pads in landscape with the microphone voice, Clean, Mute and Stop sounds](docs/images/quick-landscape.png)

## 0.9.9

**Keep the last syllable.** Choose a recording in **Voice studio → Voice lab**, move Pitch and select **Render**. The new [Detailed pitch switch](https://github.com/Slulisee/Relay/blob/main/docs/Voices.md#compare-a-recording-in-voice-lab) helps preserve short endings and high “s” sounds when you make a voice pad. As of 0.11.0, turn this option on explicitly to try it.

Pitch-guided studio also tracks notes more reliably when a higher harmonic dominates the recording. [See the tests and remaining limitations](https://github.com/Slulisee/Relay/blob/main/docs/Testing.md#099-detailed-pitch).

## 0.9.8

- **Check how fast a pad starts.** Open [Signal check → Pad response](docs/Signal.md#measure-pad-response) to see the last start and the time that covers 95% of recent starts. Reset the readings and compare the same sound after a change.
- **Avoid playing an outdated cut.** If a library sound changes during a pending load, Relay drops the old request. Press again to play the new version. This also covers a direct press from the phone.

## New in 0.9.7

- **Retry just the files that failed.** Open **Review import** to see names, folders and reasons. Find a replacement for one file or retry the remaining failures together. Successful pads stay on the board.
- **Keep editing while files load.** Changing boards no longer pulls you back when the import finishes. If you rename or remove the destination, Relay asks where to retry.
- **Keep the cut you made.** Relinking rejects a source too short for the saved trim. Restoring an exact original can repair a damaged shared copy while preserving the previous bytes. [Import and recovery guide](docs/Library.md#review-an-import)

![Relay showing two identically named sounds from different folders with separate recovery actions](docs/images/import-report.png)

## 0.9.6

- **Keep the first hit on time.** Drop an MP3, FLAC, WAV, AIFF, Ogg Vorbis or Opus clip straight onto a board. Relay includes local decoders for these formats. MP3s with gapless metadata keep their intended start and end.
- **Hear the call before you send.** Right-click a pad and choose [Listen as caller](docs/Caller.md). Try 16, 24 or 48 kb/s Opus in your headphones, even without FFmpeg. The same choices work in [mix review](docs/Receiver.md).
- **Catch a broken import.** Relay reports missing selections and rejects detectable incomplete streams before they reach the board. See [format support and test results](docs/Testing.md#096-import-and-caller-preview) for video, very short clips and older pads.

## 0.9.5

- **Skip a missed cue.** If the audio engine is too busy to start a live pad within 250 ms of its intended time, Relay skips it. A tap that already played still counts, even when the reply arrives late. Stop and loop toggles work while you wait.
- **Keep the voice you picked.** A delayed pad reply can no longer replace a newer voice choice. A sound that has already finished won’t switch your voice.
- **Recover an older library.** Relay saves a [database snapshot](docs/Handbook.md#restore-a-library-snapshot) before upgrading its format. Back up your audio separately.
- **Replace a WAV reliably.** A temporary Windows file error during export gets up to three short retries. Canceling an export or holding a file lock leaves the old WAV in place.
- **Exit setup before installing.** Cancel and Escape now close the installer in all four languages.

## 0.9.4

**Recover a voice without guessing what's live.** If conversion stops, the desktop and phone show when speech is muted or the radio effect has taken over. Your pads still work. Open **Voice studio → Retry voice** or pick the same voice on the phone. Choose **Clean** if you want your unprocessed mic back.

Relay checks that a stalled voice processor actually answers before resuming. Switching voices at large buffer sizes also clears leftover audio sooner. See [what happens when a voice stops](docs/Handbook.md#when-a-voice-stops) and the [test results](docs/Testing.md).

**Quicker first pad.** When audio connects, Relay prepares the playback code in the background without triggering a pad or changing its play count.

![Voice studio offering Retry voice for Ember in a headphones-only simulation](docs/images/voice-recovery.png)

## Soundcheck in 0.9.3

**Check your headphones and mic in one place.** Connect the route, leave calls and keep live output off. Lower your headphone volume. In **F1 → Soundcheck**, select **Test headphones** to follow three quiet pulses from left through center to right. Relay sends these only to the monitor. In Potato, the original microphone can still reach B1.

Choose **Check microphone**. Stay quiet for two seconds and speak for four. If Relay finds a clear channel, confirm it with **Use left mic** or **Use right mic**. The output stays off and the check saves no speech. If the result is unclear, check your routing and try again. A new input needs a new check.

<img src="docs/images/soundcheck.png" width="370" alt="Soundcheck in Graphite with the center pulse highlighted on the A1 monitor in simulation">

**Keyboard and phone.** Page Down works from the guide title. Search handbook places the cursor in the search box. You can leave the phone pairing screen during setup without waiting for the temporary certificate.

## Phone control and personal voices in 0.9.2

**Use your phone as a controller.** Click the phone icon or open **Preferences → Remote control → Pair a phone**. Choose this PC’s private address, start pairing and follow the [certificate and pairing steps](docs/Remote.md#pair-a-phone-on-wi-fi). The QR code contains only a local address. Tap a voice shortcut, hold a pad or stop playback from the browser. Enable output and unmute on the PC.

<img src="docs/images/phone.png" width="270" alt="Relay phone controller in Paper with the eight starter sounds and three voice shortcuts"> <img src="docs/images/phone-dark.png" width="270" alt="The same phone board with dark appearance">

**Keep several personal voices.** In **Voice studio → My timbres**, name and save the current sound, preview a different one with a pad and confirm a switch. Training and import use a temporary copy. Your voice library stays on this PC unless you export a profile.

**Know what was checked.** The [tests](docs/Testing.md) cover real encrypted requests on this PC and touch input in a desktop browser. Physical phones, browser certificate details and your network’s firewall still need a device check. The desktop and phone can also use the existing [Android USB route](docs/Remote.md#android-over-usb).

## Recovery in 0.9.1

**Recover a muted B1 session after a desktop crash.** If the audio engine survives with live output or App mute on, it stops playback and keeps B1 muted. Open **Audio setup → Recover while muted**. Relay checks the microphone, headphones and audio clock without releasing the Potato insert. Unmute and enable B1 separately when ready. [See the recovery guide](docs/Handbook.md#recover-after-a-desktop-crash).

**Read the compact board at a glance.** English, German, French and Spanish status lines now fit more of the active route, playback, recording and replay details. A mute or route fault takes priority. The full message remains available to screen readers.

![The Paper board in simulation with the recovery action in Audio setup and both outputs disarmed](docs/images/recovery.png)

## New in 0.9.0

**Keep the last few seconds of one app.** With audio connected and mic replay off, open **Capture → App replay**. Pick a running app, choose 5, 15 or 30 seconds, then click **Start app replay** before the moment you want to catch. Windows includes the app’s child processes, so a browser can include more than one tab.

**Stop & review** opens a private draft. Listen, trim and save only what you want to keep. **Stop & forget** drops the history. Closing the panel keeps replay running. The board and tray indicate when it’s on. Requires Windows build 20348 or newer, typically Windows 11. [Compatibility and tests](docs/Testing.md#090-app-replay).

![App replay running for 15 seconds of history in the simulated Paper board, with controls to review or forget](docs/images/app-replay.png)

## New in 0.8.9

**Share just the part you meant to send.** Open **Export pack…** on one pad, a selection or a board. The new **Share copy** mode lets you audition each edit and save just the rendered audio under neutral names. For collaboration, **Editable pack** keeps the original recordings and transcripts. [Compare the two options](docs/Handbook.md#share-only-the-audio-you-selected).

**Re-export sensitive cuts made with 0.8.8.** An edited WAV could include excluded samples if two edits used the same cached time values. A very short positive end time could also select the rest of the recording. The fix applies to newly created files. Older board packs contain the original audio by design. [Tests and limits](docs/Testing.md#089-sharing-and-trim-boundaries).

<details>
<summary>Preview the sharing controls in Graphite</summary>

![Share copy showing three cropped sounds, neutral names and the A1 audition buttons](docs/images/share-copy.png)

</details>

## Muted microphone strip in 0.8.8

**Play a sound while your mic is muted.** In Voicemeeter Potato, mute just the microphone strip. Relay keeps your headphone previews available on A1. To send a pad to B1, turn on **Allow pads with strip 1 muted** in Audio setup, then choose **Enable pads** on the board. The switch starts off. Disarming turns on App mute.

[Try it in simulation first](docs/Handbook.md#play-pads-while-your-mic-strip-is-muted) or read the [test results and limits](docs/Testing.md#088-muted-microphone-strip). The new behavior has been tested with simulated audio. Use a hardware mute for private conversations.

<details>
<summary>See the new controls in Audio setup</summary>

![Relay simulation showing the Pads only status, Disarm pads control and permission in Audio setup](docs/images/pads-only.png)

</details>

## Library improvements in 0.8.7

**Open large libraries faster.** In six paired trials with 50,000 sounds, the board took a median 0.63 seconds to draw, down from 1.31 seconds. The first open after updating takes longer while Relay adds a small index. No reimport is needed.

**Search right after playing a sound.** Relay moves recently played pads into place without sorting the whole library again. Search results still favor stars, recent plays and frequently used sounds. [See the measurements and limits](docs/Performance.md#startup-and-search-in-087).

## Shortcuts and library fixes in 0.8.6

- **Stop sounds and Mute while the editor is busy.** With [global shortcuts](docs/Handbook.md#stop-and-mute-while-playing) enabled, the two keyboard commands go straight to the engine. A delayed sound can't restart while Relay clears the queue. Wait for mute confirmation before pressing again to unmute.
- **Deleted pads stay missing.** A new recording gets its own number even after restarting Relay. An old scene pointing to a deleted sound needs a replacement before it can play. [Check your assignments after an upgrade](docs/Handbook.md#after-deleting-a-sound).
- Failed imports now clean up newly copied audio and preserve shared sounds. The private preview meters also read input and output from the same audio block. [Tests and limits](docs/Testing.md#086-global-shortcuts-pad-numbers-and-meters) cover the changes.

## Cue timing in 0.8.5

**[Audio clock](docs/Scenes.md#keep-short-cues-in-time)** keeps short sounds, fades and stops in time when the desktop is busy. Turn it on in the scene editor. Click a marker to edit the cue, or click the ruler to set a start time. In the time field, use ↑ or ↓ for one millisecond and hold Shift for ten.

In a simulated 48 kHz performance, a second sound set for 101 ms started exactly 4,848 samples after the first, even during a half-second editor stall. This measures the gap between sounds. Microphone and call latency need separate measurements. Keep the default clock for voice changes, linked voices, cooldowns and long files.

## Live controls in 0.8.4

- **Hold a pad from two controls.** Releasing the first button leaves the newer sound alone. A press blocked by cooldown can no longer end another button’s loop.
- **Open the pad menu with …** to edit a sound, keep it ready or assign a controller. F2 still goes straight to the editor. If a save fails, your draft stays open for another attempt.
- **Check the microphone with output off.** Finish the check or close Audio setup before enabling output. On Potato a dry microphone can still pass through B1.
- **Cancel a recording during export.** The engine now checks that the exact recording or replay is still current before it keeps the WAV file.

## Scene tools added in 0.8.3

**[Build a spoken intro](docs/Scenes.md#lower-a-bed-for-a-spoken-line)** inside the scene editor. Start a background loop, use **Fade level** to lower it, then bring it back. Only copies started in that scene change. Add a line with **Use speech template**, fill its fields and preview it through your monitor. Relay saves the words as a pad before the performance.

![A scene turning a background sound down to half level over 350 ms](docs/images/fade-level.png)

Search now checks small summaries of tags, file names, boards and groups before comparing text. Colored pads also draw their symbols with fewer controls. [See how the search tests work](docs/Performance.md).

## Earlier in 0.8.2

- **[Hold a voice](docs/Voices.md#hold-a-voice-button)** with your mouse, Space or Enter. Let go to return to your previous voice.
- **[Give push-to-talk a head start](docs/Handbook.md#give-push-to-talk-a-head-start)** on individual pads. Practice the timing silently, then choose your delay.
- **[Check sounds](docs/Scenes.md#check-sounds-before-a-performance)** for a whole scene or setlist. Include every alternate take and release sound in one pass. See the expected memory cost before adding anything.
- **Cancel before sound starts.** A release can now get past a full queue of ordinary controls. [See the simulated tests](docs/Testing.md).

## Earlier in 0.8.1

- **Keep a sound ready.** Choose **… → Keep ready** on a pad. The dot fills when the engine confirms its audio is in memory. [Manage your ready list](docs/Library.md#keep-a-sound-ready) across boards, with a meter showing the memory it uses.
- **Safer preview and mute.** Relay stops processing if headphone and broadcast outputs share conflicting memory. It also keeps identifiable B1 channels muted when another buffer fails on the expected 64-channel layout. [Test coverage](docs/Testing.md)
- **Less repetition for assistive tools.** Sidebar buttons now expose each name once and preserve custom board names when changing languages. [Measurements](docs/Performance.md)

## Earlier in 0.8.0

- **Hear a scene before you send it.** Save a scene, then record a temporary phrase in [Try my voice](docs/Voices.md#hear-a-scene-with-your-phrase). Switch to **Scene mix** to hear three seconds of speech, overlapping sounds, loops and a closing click. Set the release time without holding a key.
- **Vary a cue and see a reminder.** [Pick one](docs/Scenes.md) chooses from two to twelve sounds. Rehearsal keeps the next choice. **Show prompt** puts a short line inside Relay at the time you choose.
- **Catch a brief sound on a meter.** In [Signal check](docs/Signal.md), turn on **Hold peaks for 1 s**. Each source keeps its own maximum alongside its current reading.
- **Search a large board.** [Search and drawing changes](docs/Performance.md) reduce temporary allocations. The test compares the rendered board as well as result ordering.

![A temporary phrase and a held scene in Relay’s simulated headphone preview](docs/images/scene-mix.png)

## Earlier in 0.7.0

- **Compare a cut at equal loudness.** Press F2 on a pad. Use **A · Original** and **B · Edited** to compare in headphones. Choose **Preview** to check the actual volume before saving. [Quick edit guide](docs/ClipStudio.md#compare-a-quick-edit)
- **See where a sound disappears.** [Signal check](docs/Signal.md) shows speech, pads, the combined mix and headphones together. The Windows route also reports capture interruptions and missing or discarded frames.
- **Play a closing click.** Pick a [release sound](docs/Scenes.md#play-a-click-when-you-let-go) for a held scene. Releasing the assigned key plays it once. Stop and mute cancel the ending.
- **Keep heavy jobs out of games.** Link a game to a board in **Hotkeys**. Relay can [pause background work](docs/Library.md#pause-background-work-during-a-game) automatically while you play.

![Quick editor comparing a trimmed pad with the full source on a simulated route](docs/images/compare.png)

## Earlier fix in 0.6.5

If a private backup failed with “unable to open database file” in a deeply nested library, try **Library tools → Back up to ZIP** again. Temporary database and ZIP filenames now stay short. Relay checks the database before replacing the backup. [Backup and recovery guide](docs/Library.md#back-up-and-restore).

## Earlier changes in 0.6.4

- **Hear the same phrase in different voices.** Connect with output off and open **Voice studio → Try my voice**. Record three seconds, then choose **Hear Clean** or **Hear voice**. Switching characters reuses the same take. Close the panel to discard it. [Private rehearsal](docs/Voices.md).
- **Keep just the good part.** Turn on **Review before saving** under **Capture** to trim a recording or replay before adding a pad. Quick saving remains the default. [Recording guide](docs/Handbook.md#capture-and-review).
- **Rescue missing clips.** Point [Recover missing audio](docs/Library.md#recover-missing-audio) at an old backup or board pack. Relay restores matching audio while keeping your current edits, boards and settings.
- **Keep the loop going.** Press **Clean** during a held scene to drop the voice effect. The sounds continue until you release them or press **Stop sounds**. [Scene controls](docs/Scenes.md).

![Recording review in the Windows simulator, with waveform, start and end times, private preview and save controls](docs/images/review.png)

## Earlier changes in 0.6.3

**Keep the first syllable.** A short sound after a pause could disappear when a learned voice shifted down. The live path now preserves those attacks. Automaton, Submarine and Tremolo also ease into modulation so the start of a word comes through. [How to compare voices](docs/Voices.md).

**Leave more memory for the game.** Relay prepares recording buffers when you request them and loads large libraries’ waveform details as needed. Software drawing is now the default. For hardware drawing, enable **Preferences → Appearance & language → GPU drawing after restart**, then exit and reopen Relay. [Memory and search tests](docs/Performance.md).

## Earlier fixes in 0.6.2

**Update before retrying a learned voice.** In 0.6.1, a delay placed before the voice could replay a short piece of audio received while the voice worker was down. Relay now drops that history on recovery. Use a hardware or mixer master mute whenever you need silence. [How to recover](docs/Voices.md#recover-after-a-paused-voice).

**Use the board from the keyboard.** Shift+F10 opens the focused pad's menu. In selection mode, Enter selects or deselects. Screen readers can query the selection, trim points, zoom and meters. With the voice strip hidden, open **Preferences → Sound levels** for Listen and Monitor.

**Load a larger library.** Identical waveform data can be shared across edits. [Tests with 50,000 pads](docs/Performance.md#search-during-a-performance) now exercise live loops, Dispatch, drawing and mute together. [Signal check](docs/Signal.md) clears old levels after losing a verified route.

## Microphone setup and recovery

**Find a quiet microphone.** Open **Audio setup → [Check B1](docs/RouteCheck.md)** to see the Windows input level and mute state. A Windows setting can lower what reaches chat even when the Potato master reads 0 dB. **Check microphone** now identifies a mirrored pair and warns about inputs that cancel each other.

**Keep control during a session.** F2 puts the keyboard inside the editor. Escape returns to the pad. A paused voice worker stays paused when you change unrelated settings. After desktop loss, Windows audio streams close. A surviving Potato engine holds an armed or muted B1 session in silence. If that engine also stops, the original microphone may return. [Recovery instructions](docs/Handbook.md#recover-after-a-desktop-crash).

## Level matching and voice timing

**[Match levels](docs/Matching.md)** balances a board without editing the audio files. Select pads, open **Edit batch → Match levels** and scan. Compare A and B in headphones, exclude sounds you want to keep and undo the batch with Ctrl+Z. Use a loudness target, a reference sound or your saved speech level.

**[Voice studio](docs/VoiceTiming.md)** shows measured onset times for the default DSP effects. Giant and Velvet preserve short attacks after quiet gaps. The Tone control now works on Choir at its default pitch. [Search tests](docs/Performance.md) include rapid typing across 50,000 records.

## Check the signal

**[Mix check](docs/Receiver.md)** lets you hear your processed microphone and overlapping sounds together. Open **Audio setup → Mix check** and record a few seconds. On Potato you can check the Windows B1 receiver too. Leave your call first. Disarm before listening. Neither recording becomes a pad.

Large libraries now use a rebuildable local cache. The board updates search results without the previous fixed delay. [Performance tests](docs/Performance.md) measure the time until a usable result is drawn.

## More ways to listen

- **[Stem separation](docs/Stems.md)** pulls out percussion or learns room noise offline. Add your own supported speech or vocal model for two more methods. Preview the parts and keep the original pad.
- **[Listening test](docs/Listening.md)** lets you compare voices blind, rate what you heard and measure delay from a paired recording.
- **[Playback priority](docs/PadMix.md)** protects a cue when all live slots are occupied. The mixer now handles common playback loops in batches.
- **[Signal check](docs/Signal.md)** shows callback timing, limiter action and available B1 master settings. Mute has a dedicated connection.
- Bind **Save recent audio** to a key or mouse button. It clips active mic history or stops an active app replay for review. It never starts recording or plays a clip.

## Editing and performance

- **[Clip Studio](docs/ClipStudio.md)** lets you split and rearrange a recording. Compare the cut privately and save a new pad or a whole set of slices.
- **[Voice rack](docs/Rack.md)** lets you move the voice effect between processors, compare two versions and save your own chains. **Clean** bypasses the rack.
- **[Now playing](docs/Transport.md)** gives each playing copy its own controls. Press **Ctrl+J** to seek, pause, fade or solo a copy in headphones.
- **[Gestures](docs/Controllers.md#keyboard-and-mouse-gestures)** support the keyboard and mouse side buttons. Pin your five favorite voices and layer up to four [held scenes](docs/Scenes.md).
- Press **F1 → Search handbook** for offline help, including the four setup guides.

## More tools

**[Speech reference](docs/SpeechLevel.md)** in 0.2.1 estimates your speech level from ten seconds of meter readings. You can set a pad a few dB below your voice without recording a sample. This update also protects saved settings if startup fails and reports a full database correctly.

- **[Voice lab](docs/Voices.md)** lets you compare your clean, pitched and converted voice at matched levels, adjust formants independently and save local voice packages.
- **[Pad mixer](docs/PadMix.md)** gives each pad separate headphone and live levels, speech ducking and loop crossfades. **[Check B1](docs/RouteCheck.md)** reads client counts and peak levels without playing a sound.
- **[Setlists](docs/Setlists.md)** add alternate takes, weighted shuffle, queue next, beds, beat starts and talk delay. **[OBS Studio](docs/Obs.md)** can follow a local program scene.
- **[Library tools](docs/Library.md)** group boards, save searches, watch folders and back up your sounds. Review shared boards before importing them.

## Make it yours

- **[Soundboard and editor](docs/Handbook.md#make-the-board-yours)** — drag in folders, search tags and transcripts, trim a waveform, change pitch or speed, batch-edit sounds, record an application, create effects and share portable boards. [Find similar sounds and transcribe speech](docs/Discover.md) offline or [render a VST3 effect](docs/Vst.md).
- **[Voice studio](docs/Voices.md)** — Clean, twenty DSP effects, three learned timbres and a personal timbre trained on the CPU. [Listen as caller](docs/Caller.md) checks your edits in a simulated voice call.
- **[Scenes](docs/Scenes.md)** — rehearse cues privately, launch sequences and restore a temporary voice. [Hotkeys, MIDI and XInput](docs/Controllers.md) work alongside the keyboard. Pair a [local controller](docs/Remote.md) or [Stream Deck](streamdeck/README.md).
- **[Appearance and language](docs/Design.md)** — five themes plus system appearance, five accents, three pad styles and three sizes. The [desktop](docs/Languages.md) offers English, German, French and Spanish. Create spoken cues with [speech templates](docs/Speech.md). Press **F1** for help or **Ctrl+M** for compact mode.

## Building and contributing

Windows 11 x64 is the primary target. See [Build, tests and limitations](docs/Testing.md), the [audio engine guide](docs/Engine.md) and [component notices](NOTICE.md). When [reporting an issue](https://github.com/Slulisee/Relay/issues), include the release, route type and steps. Keep recordings, tokens and personal device IDs private.

Relay is an independent project. The MIT license covers Relay's code and original assets. Third-party products, drivers and user media have separate terms.
