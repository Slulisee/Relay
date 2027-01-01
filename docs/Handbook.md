# Relay handbook

Start with headphones and a low monitor level. Pick **one** route below. If other people are listening, wait until you can test privately before enabling a send. Even with Relay disarmed, your existing mixer may still carry your microphone.

[Download the Windows build](https://github.com/Slulisee/Relay/releases/tag/v0.11.0) · [Installation](#installation) · [Headphones only](#headphones-only) · [Voicemeeter Potato](#voicemeeter-potato) · [Windows with a virtual cable](#windows-with-a-virtual-cable) · [Soundcheck](#soundcheck) · [Keyboard and controllers](#keyboard-and-controllers) · [My timbres](#my-timbres) · [Phone remote](#phone-remote) · [App replay](#app-replay) · [Crash recovery](#recover-after-a-desktop-crash) · [Troubleshooting](#troubleshooting)

## Installation

1. Use a Windows 11 x64 PC with desktop audio and .NET Framework 4.8 or later. Windows 10, Windows on ARM, macOS and Linux have no validated release. Windows N users may need the [Media Feature Pack](https://support.microsoft.com/en-us/windows/media-feature-pack-for-windows-n-8622b390-4ce6-43c9-9b42-549e5328e407).
2. On the [release page](https://github.com/Slulisee/Relay/releases/tag/v0.11.0), expand **Assets** and get **RelaySetup.exe**. The GitHub source archives are for developers. The preview installer is unsigned. If Windows reports an unknown publisher, check the source and verify the download against **SHA256SUMS.txt**. Keep security controls in place.
3. Double-click **RelaySetup.exe**. Choose whether to add a desktop shortcut, then **Install Relay**. It installs in `%LOCALAPPDATA%\Programs\Relay` for the current account and adds a Start menu entry. No mixer or driver is installed or reconfigured. To leave setup before starting, choose **Cancel** or press **Escape**.
4. For a portable copy, extract **Relay-Windows-x64.zip** to a writable folder and run **Relay.exe**. Keep the helper programs next to it. Both editions normally use the same local library.
5. The first launch builds eight starter sounds locally. Press **F1** for the guide. The program opens disarmed. The upper **Connect** button opens **Audio setup**. The panel has a second **Connect** button to apply your route.

To check the downloaded file in PowerShell, open the Downloads folder in Terminal and run this command. Compare all 64 hexadecimal digits.

```powershell
Get-FileHash .\RelaySetup.exe -Algorithm SHA256
```

### Updating a large library

Exit Relay from the tray before replacing it. Keep a backup of your library and media. Install the new version or extract the portable ZIP to a fresh folder. Open Relay with the same Windows account. Your boards and pins should already be there.

Before upgrading an older library format, Relay saves a [database snapshot](#restore-a-library-snapshot). An update that uses the same format needs no extra snapshot. If Relay cannot save the copy, it stops before changing the library. Check free disk space and write access to the data folder, then try again.

Version 0.8.7 adds a small index on the first successful open. Later starts can use it automatically. If a cached sound cannot be read, Relay tries the original library record. A damaged original record can still require a backup. Keep the existing library if an error appears. Reimporting files can create duplicates.

## Offline help

Press **F1 → Search handbook**. Type a few words, such as **Voicemeeter Potato**, **loop** or **rack**. Select a result to open the instructions. Clearing the search shows all topics. The installer and portable ZIP include a local Handbook.md with the setup guides in four languages and the detailed chapters in English.

## Headphones only

Use this route to explore voices and sounds without installing anything else.

1. In **Audio setup**, choose **Windows audio**. Choose a physical microphone or the pads-only input. Set **Monitor · A1** to your headphones. Leave **Broadcast output · B1** at **No output · local only**.
2. Click **Connect** at the bottom. Click the **headphones** on a pad. It should play locally. Click the headphones again to stop the preview.
3. Use [Soundcheck](#soundcheck) to test your headphones and, if selected, your mic. Then choose **Enable Local** to operate the pad grid without a broadcast device. Keep **Monitor on** to hear pads. For live microphone audition, use **Listen**. Never monitor your mic through loudspeakers.
4. To let another Windows app hear you, follow one of the next two routes. Ordinary physical microphone inputs do not accept audio playback.

## Voicemeeter Potato

The Potato adapter processes the existing B1 mix in place. It expects one physical microphone on strip 1 feeding B1 and a working A1 monitor. Use the Windows route if your mix is more complex. Take a screenshot or save your mixer configuration before manually changing a routing button.

```text
physical mic → Potato hardware input 1 → B1 → Relay voice + pads → B1 master → Voicemeeter Out B1 → chat
                                             Relay private preview → A1 → headphones
```

1. Open [Voicemeeter Potato](https://vb-audio.com/Voicemeeter/potato.htm). Set **A1** to headphones. Verify your physical mic is the first hardware input. Its **B1** button must be on. Other strips, including the game and chat return, must have **B1** off. Do not select B1 as a new microphone strip.
2. In your game, Discord or OBS mic source, select **Voicemeeter Out B1**. Keep your speaker output separate. Remove duplicate microphone sources from the receiving app. Keep desktop or A1 loopback capture out of the mix if previews should stay private.
3. In Relay choose **Audio setup → Voicemeeter Potato → Connect**. Check the route and meter. No sound is sent by pressing a pad while disarmed. Try a pad's headphones icon first.
4. Run [Soundcheck](#soundcheck) before enabling B1. When alone in a test session, choose **Enable B1**. Speak, trigger a short pad and stop it. Verify the app's input meter responds to each. Choose **Dispatch**, speak again, then **Clean**. A dry second voice usually means the mic was also routed directly to the chat or recording app.
5. **B1 active** disarms Relay's live controls. **Disconnect** releases the insert and Potato continues running. **Stop sounds** stops pads and previews. It leaves the selected voice in place.

### Play pads while your mic strip is muted

Use this when you want to cue a sound in your headphones or play it into a call while your microphone stays muted. This feature is for **Potato**. You can try it without a mixer by running `Relay.exe --simulate`, connecting to the simulated Potato route and clicking **Mute test strip** in **Audio setup**. The simulation has its own library and no physical output.

1. Mute **strip 1** in Potato. Leave its B1 assignment on and the A1 and B1 masters unmuted. Wait for **Mic strip muted** in Relay. Previous playback stops and the live voice resets.
2. Click the **headphones** on Glass ping to preview on A1. You can stop here for private cueing. Keep monitor and desktop capture out of the call.
3. For live pads, click **Preview only** to open **Audio setup**. Turn on **Allow pads with strip 1 muted** and confirm. Relay remembers this preference. The switch alone never sends a sound.
4. Choose **Enable pads** and check for **B1 · Pads only**. Trigger a pad directly on the board or with a paired control. **Stop sounds** ends playback and leaves pads enabled. **Disarm pads** ends the session and turns on **App mute**.
5. To speak again, verify **App mute**, unmute strip 1 in Potato, then choose **Unmute** in Relay when ready. Your clean mic can reach B1 immediately. Choose **Enable B1** separately to resume voice effects and live pads. In the simulator, use **Unmute test strip** in place of the Potato control.

Voice effects, linked voices, speech delay, mic listening, recording, replay and live scenes or setlists are unavailable in this mode. If you only previewed, there is no automatic App mute when you unmute the strip. A master mute, device change or route fault may require a new connection. Check hardware mute before disconnecting.

**Privacy limit.** Relay reads mixer changes at intervals. Its mute depends on the audio host continuing to run. Disconnecting or losing the host may restore your original mic. Use a hardware mic mute for private speech or the B1 master to silence the entire send, including pads. The muted-strip checks so far used simulated audio.

## Windows with a virtual cable

A virtual cable gives your chat app a selectable microphone. Relay does not bundle a kernel driver. If you have an existing mixer or virtual pair, use its corresponding endpoints. If needed, obtain [VB-CABLE from VB-Audio](https://vb-audio.com/Cable/) and follow the vendor's installation instructions, including any administrator and restart prompts. That is a separate installation.

```text
physical mic → Relay → CABLE Input (playback) → CABLE Output (recording) → chat
              Relay → headphones (local monitor)
```

1. Choose **Windows audio**. Pick the physical mic and real headphones. Set **Broadcast output** to **CABLE Input**. Never use your loudspeakers for that output.
2. In the receiving app, select **CABLE Output** as its microphone and your headphones as speakers. Never return the cable to Relay's own mic input. Keep monitor and broadcast devices distinct.
3. Choose **Connect**, check your microphone channel and use the headphones icon on a pad. The receiving meter should stay silent on private preview. Choose **Enable Send** to send the mix. Test speech and a pad in the receiving app.
4. If you need only a soundboard, choose the pads-only input. To return to normal, disarm, disconnect and reselect your physical mic in the other app.

## Soundcheck

Leave calls and stop streaming first. **Potato can still send your original mic to B1 while Relay is disarmed.** Make sure nobody is capturing your headphone output.

1. Connect your route in **Audio setup**. Apply any pending edits. Leave live output off and finish any recording or preview. Open **Audio setup → Soundcheck** or press **F1** on the board and choose **Soundcheck**.
2. Check the monitor at the top. On Potato it should show **A1**. On Windows audio, check the playback device. Turn your headphone volume down, then choose **Test headphones**.
3. Listen for three quiet pulses over three seconds, **left, center, right**. The highlighted label follows playback. If a side is missing or reversed, choose **Stop preview** and check your headphones and output selection. Relay sends these pulses only to the monitor. You can run this step with the Windows pads-only input.
4. With a microphone selected and unmuted, choose **Check microphone**. Stay quiet for two seconds, then speak normally for four. Relay compares levels and how closely the left and right signals match. This check saves no recording.
5. If the suggested side matches your mic, choose **Use left mic** or **Use right mic**. This applies the choice and leaves output off. If both sides match, confirm left only if you know the signal is your microphone. If unsure, isolate the mic and repeat. A changed input or a new connection requires a fresh check.

**Try my voice** opens a separate rehearsal that can record a short phrase. To practice the steps without access to a device, start `Relay.exe --simulate`. Simulation shows example readings and plays no physical sound.

## Check your microphone

**[Check B1](https://github.com/Slulisee/Relay/blob/main/docs/RouteCheck.md)** under **Audio setup** shows how many Windows recording sessions are using B1, plus the Windows recording level and mute state when available. If your pads sound quieter than expected, compare this gain with the Potato master before turning anything up. **Peak · 1 s** reads the endpoint level without opening a stream or sending a tone. A zero count cannot guarantee that nobody is listening.

You can run the same six-second check directly from **Audio setup → Check microphone**. Finish the check or close the panel before enabling output. For manual selection, use **Voice input → Left mic** or **Right mic**, then **Apply route**. Applying a route while active disarms output. After changing microphones or upgrading from a version that did not identify your input, confirm the channel again before using effects.

**Original stereo** preserves the input without voice processing. **Center mic in Clean** is useful for a single mic wired to one side. Use **Both channels** only for matched audio. An opposite-polarity warning means adding the channels could cancel your voice. Relay blocks the mono sum for that input. Choose one channel or correct the routing and repeat [Soundcheck](#soundcheck).

**[Speech reference](https://github.com/Slulisee/Relay/blob/main/docs/SpeechLevel.md)** is optional. First apply the channel and leave live output off. Choose **Measure · 10 s**. Stay quiet for 1.5 seconds and then speak in short phrases. Choose **Use reference** if the reading looks reasonable. Open a pad with **F2**, choose **Match speech level**, adjust **Below speech**, then **Set draft gain**. Audition and save. This estimates peaks, so recheck with headphones. A disarmed board can still pass a dry mic through Potato. Measure in private.

**Mute B1**, **Mute Send** and **Mute Local** apply to Relay while attached. Unmuting leaves playback disarmed. If the engine closes, the original Potato mic can return. For privacy, use your hardware mute or Potato's master mute. A private cue still goes to your local device and can be recorded by any app capturing that output.

## Hear what you send

Open **Audio setup → Mix check**. The first choice, **Relay mix**, records the actual processed voice and live pads. Enable output only on a private route. Select **3 s**, click **Record mix**, then speak and play a sound. The timer stops recording. Choose **Disarm output** before using the headphones button in the result. Try **Mono fold-down** to hear how a mono input changes the mix.

On Potato, [B1 receiver](Receiver.md) checks the Windows recording endpoint. Leave calls and stop streaming first. **Both signals** takes both recordings together so you can compare peaks before and after the Potato master. A competing client or changed device cancels the check. Neither the mix nor the receiver measures delivery inside a game. **Discard take** clears the results.

## Make the board yours

To balance a set, select several pads and use **Edit batch → [Match levels](Matching.md)**. With output disarmed, choose **Scan sounds**. The first number is the current live estimate. The next is the proposed result. A and B let you compare each pad in headphones. Uncheck changes you dislike before **Apply gains**. Ctrl+Z undoes them together. See [clip loudness](Loudness.md) for what the measurements mean.

Open **Preferences → Library tools** to group boards, subscribe to local folders or make private ZIP backups. To keep a live view of short loops, type `loop:true <3s` in search and choose **… → Save search**. Choose **Now playing** from the same menu to stop individual sounds across boards. See [search, batch WAV export and library recovery](https://github.com/Slulisee/Relay/blob/main/docs/Library.md).

- **Preferences → Appearance & language** changes the interface while Relay is running. On a smaller window, click the sliders icon at the upper right. Use System language, English, Deutsch, Français or Español. Some diagnostics, device names, voice names and optional extensions use English or the Windows language.
- **GPU drawing after restart** in the same panel lets Windows accelerate Relay’s interface. The default uses software drawing to reduce memory use in the tray. Try the GPU setting if scrolling on a large display feels slow. Exit Relay from the tray and reopen it to apply the change. The setting affects only the interface.
- **Large libraries** load waveform details when you view, edit or save the pad. Your audio stays on disk. A thumbnail may take a moment to appear on first use. A missing file still needs to be relinked.
- Choose Paper, Graphite, Blueprint, Plum, Frost or System, then one of five accents. Pick **Print** for identifying artwork, **Waveforms** to see envelopes or **Plain** for minimal detail. Pad size, sidebar, voice shortcuts, durations, meters, reduced motion and reopening the last board are independent switches. Windows high contrast takes precedence over custom colors.
- Choose **Import** or drop audio files or a folder. Relay reads common mono and stereo WAV, AIFF, MP3, FLAC, Ogg Vorbis and Ogg Opus files locally. Windows handles additional formats. An existing FFmpeg on PATH can help with video and container timing, including MP4 and WebM. [Check the exceptions](Testing.md#096-import-and-caller-preview).
- **Keeping an older board?** Existing pads still use their saved audio. If an old MP3 starts late, import the original again and compare both pads in headphones before moving a hotkey or deleting anything. Trim marks may need to move.
- **A file failed to import?** Check that it finished downloading and close any editor holding a lock. Open **Review import** above the bottom controls. The circular arrow retries one file. The magnifying glass lets you pick a different one. **Retry failed files** retries the outstanding items together. See [the import report](Library.md#review-an-import) for folders, filters and recovery. A source may be up to four hours long. A five-minute limit per decoder, file size, disk space and sample rate can lower that limit in practice.
- Choose **New board** or use the menu beside the board name. Drag pads in an ordinary unfiltered board to move them. Use the right-click menu to star, duplicate, edit or move a sound without playing it. Use **Ctrl+click** to select several, **Shift+click** for a range and **Edit batch** to change the selection together.
- Search across boards with **Ctrl+K**. Try `tag:effect`, `key:F8`, `board:Favorites`, `loop:true` or `<3s`. Add searchable terms or a transcript in the editor. Recent keeps the last 100 used pads. Compact view prioritizes starred sounds.
- Choose **… → Edit pad** on a sound or press **F2** with the pad focused. Drag the waveform edges to trim. Scroll to zoom, Shift+scroll to pan. Adjust level, pan, fades, pitch, speed, reverse and normalization. Give the sound a key, color, print, cooldown and optional exclusive group. Pads in one exclusive group replace one another. **Preview** auditions the edit locally. **Save** commits it. If the library cannot save your edit, the panel stays open. Fix the issue and try **Save** again before closing the panel. **Export WAV** writes a new 48 kHz stereo PCM file.
- Playback choices include one shot, restart, play/stop, pause/resume, overlap, hold, hold loop and loop. Try restart for short cues, hold loop for a temporary ambience, and a shared exclusive group for mutually exclusive tracks. When you hold a sound from two controls, the second accepted press restarts it. Releasing the first control leaves the newer sound alone. A press blocked by cooldown has no sound to release.
- **Create effect** generates an original sound on the PC. **Text to speech** uses installed Windows desktop voices. [Templates](https://github.com/Slulisee/Relay/blob/main/docs/Speech.md) support editable fields, pauses, pronunciation rules and a headphone preview.
- **[Capture](#capture-and-review)** records a mic or app for up to 30 seconds. For a moment you might miss, start [App replay](#app-replay) or mic replay ahead of time. Both start off.

Right-click a sound and open **Find similar or transcribe** to compare its sound with other pads, or use an installed desktop speech recognizer. Check the draft before saving. Choose **Slice, isolate & tag** to review cut points, phase, center or sides and suggested tags. Stereo channel separation cannot reliably separate individual instruments. Recording quality, language and background music affect recognition. [Discovery guide](https://github.com/Slulisee/Relay/blob/main/docs/Discover.md)

**VST3 effects** opens the offline effect renderer. Use trusted installed plugins only. A worker runs plugin code with your account's permissions. It can fail independently of the live mixer, but is not a security sandbox. [Plugin guide](https://github.com/Slulisee/Relay/blob/main/docs/Vst.md)

## Keep a favorite ready

Open a pad’s **…** menu and choose **Keep ready**. A hollow dot beside the number fills when Relay has loaded the audio. Check **Preferences → Library tools → Ready list** before a game. The list persists across restarts. Connecting prepares the audio without playing it. Use the × to remove a reservation. See [limits and troubleshooting](Library.md#keep-a-sound-ready).

If Relay reports an unexpected audio layout, stop using that route and check the mixer before reconnecting. Relay rejects conflicting headphone and broadcast output buffers. A disconnected insert can pass the original mic again. Use your hardware mute when you need silence.

## Check a slow pad

After you have a working route, open **Audio setup → Signal check → Pad response**. Each direct start measures the time from the desktop command through the first rendered audio block. You can disarm before reading the numbers. See [Measure pad response](Signal.md#measure-pad-response) to compare a pinned pad with an uncached one.

If you replace or edit a sound while Relay is loading it for a press, trigger the updated pad again. Relay discards the obsolete load. An existing sound that is already playing still needs **Stop sounds**.

## Capture and review

Choose **Capture** in the sidebar or **… → Capture and replay** beside the board name. The panel has three tabs. Record only material you have permission to capture. An app can play private calls, notifications or audio from several browser tabs.

| Tab | What to choose | What happens |
|---|---|---|
| Mic | **Record mic** on a connected route | Records a single take of up to 30 seconds. Starting a take clears mic replay. |
| App | **Choose an app… → Record app** | Records up to 30 seconds from that app and its child processes. This also works with Relay disconnected. |
| App replay | **Choose an app…**, a duration and **Start app replay** | Keeps the last 5, 15 or 30 seconds while it runs. You always review before saving. |

**Quick saving applies to Mic and App.** With **Review before saving** off, **Finish & save** or reaching the end of the timer adds a pad immediately. **Discard** cancels. Switch on **Review before saving** before starting to use **Finish & review** or review when the timer ends.

For rolling microphone history choose **Mic → Instant replay → 5 s**, **15 s** or **30 s**. **Save recent audio** adds a pad with quick saving on. With review enabled, **Review recent audio** opens a private draft. **Off** clears the mic buffer. Switching tabs alone leaves it running.

### App replay

Use Relay 0.11.0 on Windows 11 x64 with the matching `RelayCapture.exe` next to `Relay.exe`. [Windows process capture](Testing.md#090-app-replay) requires build 20348 or later and access to the selected app. Relay never falls back to recording the whole desktop. App capture is unavailable in **Simulation**.

1. Connect **Windows audio** or **Voicemeeter Potato** in **Audio setup**. A [headphones-only connection](#headphones-only) works. Leave live output off for a private test. Potato may still pass your ordinary mic to B1. Relay mute and a muted Potato mic strip block app replay. Finish any recording or mix check and save or discard a pending review.
2. Open **Capture → Mic → Instant replay** and select **Off** if needed. Wait for the change to finish. Choose **App replay → Choose an app…**. Check the process name and number (PID). The app and its children are included together. A browser can include more than the tab you want.
3. Choose **5 s**, **15 s** or **30 s**, then **Start app replay**. Wait for **Replay running** before playing the sound. The bar estimates elapsed history. It can fill during silence. New audio replaces old audio continuously, even after the bar fills.
4. **Closing the panel or minimizing Relay keeps recording.** On the board or in compact view, look for **App replay** and the selected history length above the audio route. The record button identifies the selected app and process number in its tooltip and accessible name. Click it to reopen the controls. Right-click the tray icon for the same two stop actions. **Stop sounds** ends playback and leaves replay running.
5. Choose **Stop & review** to end capture and keep the available interval as one [private draft](#review-a-take). You can stop early. **Stop & forget** cancels even during startup or while a review is being prepared. Wait for the recording indicator to clear. To collect more audio, start a new session explicitly.

**Use a shortcut.** In **Hotkeys → Gestures**, bind **Save recent audio** to a press. During an active app replay it requests **Stop & review**, even when quick saving is enabled. Reopen **Capture** if the panel was closed. During mic replay the same shortcut follows **Review before saving**. It never starts either recorder or plays the result.

**When history is lost.** Disarming, muting Relay, changing the Potato strip mute state, losing or reconnecting audio, closing the source, locking or disconnecting the Windows session, suspending the PC or exiting Relay ends an active app replay. Unlocking or reopening an app does not restart recording. If the source restarts, select it again even if its name looks unchanged.

**Memory and privacy.** The helper keeps a rolling 48 kHz stereo buffer in memory. At 30 seconds its 16-bit samples occupy 5.76 MB. Review needs additional memory. The helper transfers the requested interval directly to Relay without writing a recording file. Windows can page process memory to disk. Relay never sends the replay directly to your mic. Check whether your mixer or streaming software already captures the app or your headphone monitor.

### Review a take

1. Name the pad. Drag either edge of the waveform or enter the start and end times in seconds. With the waveform focused, Left and Right move the start. Hold Shift to move the end or Ctrl for a 1 ms step. **Reset** selects the full take.
2. If live output is enabled, choose **Disarm output** before **Private preview**. This keeps the completed take. Use headphones on your monitor. Preview never starts automatically. If you recorded an app offline, save or discard the take before connecting.
3. Choose **Save selection** to add just the highlighted audio to the board or **Discard take** to clear it. Closing the panel stops preview. Reopen **Capture** to finish the pending take before starting another recording.

Mute, a lost connection, reconnecting, locking Windows or quitting Relay clears an unsaved review. Single takes and mic replay use temporary files for transfer. Private preview and saving can also use temporary files for the selection. Relay removes these after use and retries interrupted cleanup at startup. Review what the app actually played before sharing a pad.

## Give push-to-talk a head start

If the first syllable disappears when you trigger a sound and press your game’s talk key together, try a short delay.

1. Open **Preferences → Push-to-talk** under Sound levels. Set **Pad delay** to 150 ms to start. Zero is the default. Choose up to 1,500 ms in 25 ms steps.
2. With output off, focus **Hold Space or press here** and hold Space, or hold the button with your mouse. The silent countdown shows when playback would start. Release to check how long you held it. Space is a practice key only.
3. Choose **Save delay**. Enable your output separately. Hold your own talk key as you trigger a pad and keep holding through the end. Adjust with someone listening at the other end. Relay never presses the key or tests the other application's gate.
4. For a held pad, releasing early cancels its pending launch. One-shot pads still start after the delay even if you release your game’s talk key. Use **Stop sounds** to cancel. Changing the saved delay, muting, disarming and disconnecting also clear pending starts.

The live status shows the approximate time remaining before the next direct send. Very short waits may finish between updates. The setting applies to direct live triggers including shortcuts, gestures and controllers. Previews, local-only playback, monitor-only pads, [scenes](Scenes.md) and [setlists](Setlists.md) keep their own timing. Up to 16 direct launches can wait together. A late load can add time. Relay skips a live pad if the mixer cannot start it within 250 ms of the intended time. This includes time spent waiting on the library and audio controls. If you see **Clip loaded too late**, press again when you want the sound. A delayed reply alone does not repeat the clip. If a brief sound has already finished, Relay counts it once and leaves your voice alone.

## When a voice stops

**Speech muted** means Voice lock is holding back your speech while a voice loads or after a failed selection. An active B1 or Windows output can still carry your pads. **Voice paused** means the selected effect stopped delivering audio. **Radio fallback** means you turned Voice lock off and the radio effect can carry speech instead.

1. Let a new selection finish. If **My timbre** failed, check the selected profile in **My timbres**.
2. Open **Voice studio**. Choose **Retry voice** beside the name of the voice you want. During a hold, scene or setlist, finish the performance first. With **Hold voice buttons** on, press and hold the voice again. From the phone, open **Mic voice** and select the voice again.
3. Check that the warning clears. Stop and use a hardware mute if you need privacy. Choose **Clean** only when you want normal speech to reach the output.

Retry leaves the route, microphone channel, mute and live switch alone. Moving a slider cannot restart a paused worker. If a worker stays frozen, stop the performance and exit Relay before opening it again. Disconnecting can restore the original Potato mic.

## Voice and performance

To change voices temporarily, turn on [Hold voice buttons](Voices.md#hold-a-voice-button) in Voice studio. To prepare all the sounds in a saved scene or setlist, use [Check sounds](Scenes.md#check-sounds-before-a-performance). Both actions leave arming under your control.

For a precise sequence of short sounds, choose **Scenes → New scene → [Audio clock](Scenes.md#keep-short-cues-in-time)**. Click a marker to edit it. Use ↑ or ↓ in the start field to move by 1 ms, or hold Shift for 10 ms. Leave Audio clock off for live voice changes, long audio and cooldowns. **Check sounds → Keep ready** prepares a saved scene.

To [make a spoken intro](Scenes.md#lower-a-bed-for-a-spoken-line), open **Scenes → New scene**. Use **Fade level** to lower an existing loop. Choose **Play sound → Use speech template** to insert an announcement. Relay creates a reusable pad with the filled text.

1. Open **Voice studio → Voice lab**. Choose a recorded pad and a local voice. Compare clean, pitch-only and processed audio before enabling live output. The live worker uses the CPU. CUDA rendering is optional for offline comparison. Move Pitch to +3 semitones and choose **Render**. Timbre uses the live pitch effect and the rack enabled for other voices. Clean and Pitch stay rack-free. For an offline clip without the rack, turn on **Detailed pitch**, render again and choose **Save timbre pad**. Apply live always uses the live effect. [How to compare them](https://github.com/Slulisee/Relay/blob/main/docs/Voices.md#compare-a-recording-in-voice-lab).
2. Press **F2** on a pad. Begin with [Live send and Headphone send](https://github.com/Slulisee/Relay/blob/main/docs/PadMix.md) at 100%. Set Live send to 0% for a headphone-only part. Use Volume lock to protect the mix during bulk changes.
3. In **[Setlists](https://github.com/Slulisee/Relay/blob/main/docs/Setlists.md)**, choose **From board**, review the order and rehearse. Live adds the optional bed. Use **Finish** to move to the outro, or **Stop sounds** to cancel.
4. **Preferences → [OBS Studio](https://github.com/Slulisee/Relay/blob/main/docs/Obs.md)** offers an optional local connection. Link a program scene to an existing board. Switching the scene can switch the board without playing a sound.

For a first try, leave calls, connect headphones and select a microphone channel with Relay output off. Choose **Voice studio → Try my voice** and record a three-second phrase. Compare **Hear Clean** with **Hear voice** and switch characters as often as you like within 90 seconds. Closing the panel discards the phrase. Your mixer may still send your ordinary mic to B1. [Rehearsal details](Voices.md).

With a saved [scene](Scenes.md), choose **Scene mix** on the temporary take. Choose a scene, set **Release at** for a held scene and press **Hear scene**. This private mono preview covers the first three seconds, including loops, voices and the optional ending. [Step-by-step example](Voices.md#hear-a-scene-with-your-phrase).

Use **Voice studio** to choose a live voice after enabling the correct route. The [timing labels](VoiceTiming.md) below the DSP names show how long the default effect took to start in a synthetic test. Your pitch settings, audio devices and chat service can change the delay. **Clean** restores the ordinary signal. **Amount**, **Pitch**, **Tone** and **Room** shape the preset. **Save preset** keeps a variation. The voice rack affects speech before mixing pads. **Listen** monitors your own mic locally. Turn off hardware monitoring first to avoid two copies of your voice.

Right-click a pad and choose **Listen as caller** to test a recording with an effect, bandwidth limit, mono, gate or built-in Opus codec. It approximates a receiving client. The actual call app may have different settings, noise removal or packet loss. Use its own input test before a session.

Relay includes twenty fixed effects, three locally learned spectral colors and a slot for a personal timbre. The learned path changes frequency balance and adds buffering. It does not imitate another speaker's identity. Voice lock can silence speech while a learned effect is unavailable. Switch to **Clean** to restore your own voice intentionally. See the [voice and training guide](https://github.com/Slulisee/Relay/blob/main/docs/Voices.md).

**F2** opens the [quick editor](ClipStudio.md#compare-a-quick-edit). Choose A for the full source or B for the edited sound in headphones. Both sides use a common loudness. **Preview** restores your actual edit gain. [Signal check](Signal.md) separates mic, pad, mix and monitor levels so you can follow the sound. [Held scenes](Scenes.md#play-a-click-when-you-let-go) can play one selected pad on a deliberate release.

Use **Preferences** for separate live and headphone levels, plus ducking. Ducking turns pads down while you speak. Set it to 0 dB to disable it. Save cue sequences in **Scenes** and use **Rehearse** to preview their sounds privately. A live scene requires an enabled output.

## My timbres

Open **Voice studio → My timbres**. The name at the top is the **Active profile** for the **My timbre** voice. The highlighted row is the saved copy you are inspecting. Selecting a row leaves the active profile and live voice unchanged.

![My timbres with the active profile identified separately from the selected saved copy](images/timbres.png)

### Save your first profile

1. Disarm live output on the PC. If you already see **Unsaved profile**, choose **Save a copy** before training or importing again. Enter a name such as *Radio booth* and choose **Save**.
2. To create a profile, select **Train my timbre**. Choose two different recordings of the same phrase, each 3–120 seconds long. Use your own voice as the source and a reference you have permission to use. Avoid music and effects. Choose **Train locally**. If you have a `.rvcprofile` file, choose **Import profile** instead. Voice packages with controls (`.relayvoice`) open in **Voice lab → Import package**.
3. Check the active profile at the top. Training and import replace it. Use **Save a copy** to keep the result in the library. You can save up to 128 distinct timbres. Use a unique name of up to 48 characters. To give the same sound a new name, select its existing row and choose **Rename → Save**.

### Try a different timbre without sending it

1. Connect your headphones as the monitor. Keep live output disarmed and exclude the monitor from any recording or call. Use a pad with a short speech recording so you can hear how the words change.
2. Select a saved timbre and choose **Preview**. Find the pad by name or `#ID`, select it and choose **Play preview**. Use a pad between 0.4 and 60 seconds long. The preview plays through the monitor. Choose **Stop preview**, return to **My timbres** and try the same pad with another profile.
3. To prepare a profile for later, choose **Activate** while disarmed. This sets the active profile. It leaves output off. When you are ready, check the mic channel, enable the route on the PC and select **My timbre** in **Voice studio**.
4. When already live, **Use live** asks for confirmation before changing the voice others hear. Check the selected name and save any unsaved active profile you want to keep. A saved Voice lab setup for this timbre can also change the voice controls. If a switch fails or you hear silence, verify the current voice before speaking. Choose **Clean** if you want to restore your ordinary mic.

**Export** writes the selected saved copy to a `.rvcprofile` file. **Export active profile** is available for an unsaved active profile. **Remove** asks before deleting a saved copy. If you remove the active profile’s saved copy, the active profile remains available as **Unsaved profile**. Keep a separate backup of your profiles. Board packs do not contain them.

## Try the new controls privately

1. From a pad menu open [Clip Studio](ClipStudio.md). Click the waveform, press **S**, reorder two regions, then use **A · Original** and **B · Edit** on an isolated monitor. **Save variant** creates a second pad.
2. In [Voice rack](Rack.md), select **Close mic**, choose a short recording and **Preview rack**. Copy A to B and move an effect. **Apply** commits the current draft. **Rack only** processes the microphone using your chain. **Clean** skips it.
3. Press **Ctrl+J** or use the wave icon by **Stop sounds** to open [Now playing](Transport.md). Pause one copy, drag the position and confirm **Seek**. **Solo** makes a private preview of a live sound. It leaves the live original playing.
4. Open **Preferences → Appearance & language → Pin favorite voices**. Order your five picks from left to right. Choosing a pinned voice swaps it into that position. Clean stays first.
5. Under [Hotkeys → Gestures](Controllers.md#keyboard-and-mouse-gestures), pick **Mouse 4**, **While held** and **Preview pad**, then a sound. Choose **Add gesture → Save shortcuts**. With global keys off, hold the button inside Relay to test. Release it to end the preview.

## Check a sound before sharing it

1. Open **Audio setup** and then [Signal check](Signal.md). Speak at your usual level with Relay disarmed. Check the left and right meters. A missed deadline or a growing drop count deserves a closer look.
2. Open the pad menu and choose [Stem separation](Stems.md) → **Sustain and percussion → Separate**. Preview the attacks and the sustained sound separately. Use the existing pad for comparison. You can try this with a starter sound, without downloading a model.
3. For a spoken pad, go to **Voice studio** → [Listening test](Listening.md). Choose a phrase, leave live output off and compare A, B and X. Keep a vote only after hearing each one.
4. To keep an important sound playing on a busy board, open **Edit sound** → [Playback priority](PadMix.md). Use **Protect** sparingly. If all live slots are protected, a new pad can be refused. Stop and mute remain available.
5. For a private mic draft, turn on **Capture → Mic → Review before saving** and choose a duration under **Instant replay**. Bind **Save recent audio** under Gestures. **Off**, disarm, mute and reconnect clear mic history. For a game sound, use [App replay](#app-replay).

## Keyboard and controllers

When **Done** has focus, press **Enter** or **Escape** to exit selection and return to the selection button. Pressing **Escape** from a selected pad keeps focus on that pad. Neither action plays a sound. In Voice studio, Windows accessibility tools can tell which controls have scrolled completely out of view.

Press **F1** on the board to open the Quick guide. Focus starts on the heading. Use **Page Up** and **Page Down** to read, or **Home** and **End** to jump to the beginning or end from the heading. **Tab** and **Shift+Tab** move between controls. Press **Enter** on **Audio setup** or **Soundcheck** to open it. **Escape** closes the panel and usually returns to the control you started from. **Search handbook** puts focus in the search field.

To pick a mic channel by keyboard, open **Audio setup** and tab to **Voice input**. Press **Enter**, use the arrow keys to highlight a channel and press **Enter** again. The manual choice takes effect when you choose **Apply route** or **Connect**.

Under **Preferences → Appearance & language**, choose a language, theme, accent, pad style and size. **Reduce motion** hides the moving progress bar on each pad and keeps its playing indicator visible.

Use **Ctrl+K**, type a few letters and press **Down** to focus the first match. In a narrow window this returns you to the board. **Escape** closes an open panel, exits selection mode or stops a preview before it clears the query. The **Clear search** button also returns focus to the field. In selection mode, Enter changes the selection. The button tells you the next action and reports its selection state. Press **Escape** before triggering a pad again.

On a pad, **Home** and **End** jump to the first and last sounds in the results. **Page Up** and **Page Down** move by the number of full rows in view. You stay on the same kind of control, so paging from a headphones button keeps you on private preview. If you scroll a focused control completely out of sight, pressing **Enter** or **Space** once reveals it silently. Press again to use it.

When **Escape** clears a search from a pad, Relay returns to that sound on your board, keeping focus on play, preview or the menu. If the sound belongs to a different board, focus returns to search. In a short window, scroll to the end of the editor for **Save**. If the voice shortcuts disappear, use the **…** beside the board name and choose **Voice studio**.

Windows accessibility tools can read the status of each voice and shortcut. The selected voice may report **Muted**, **Speech muted**, **Voice paused** or **Radio fallback**. Check the output status separately before performing.

If Relay reports a failed save, check the available space and write access to your library, then try the edit again. The previous scene and its controller bindings, setlist, voice preset or saved Voice lab settings remain in place. A later unrelated save does not apply the rejected changes.

In the editor, Left and Right move the trim start. Hold Shift to move the end. You can also type the times directly. Screen readers can query the current zoom, trim boundaries and level meters. To find an earlier message, open **Activity**. If the voice strip is hidden, **Preferences → Sound levels** includes Listen for the microphone and Monitor for pads.

| Shortcut or control | Action |
|---|---|
| F1 / Escape | Open guide / dismiss the current view |
| Ctrl+K, then Down | Search and focus a result |
| Arrows, Space, Enter | Move between pads, preview privately, trigger an enabled pad |
| Home / End | First or last pad in the results |
| Page Up / Page Down | Previous or next page of pads |
| F2 | Edit the focused pad |
| Pad … / Shift+F10 / Menu key / right click | Open the pad menu |
| Ctrl+O / Ctrl+V | Import files / paste copied files |
| Ctrl+A / Ctrl+Z | Select visible results / undo a library change |
| Ctrl+M | Toggle the compact, always-on-top board |
| Ctrl+J | Now playing |
| Ctrl+Shift+F10 / F11 / F9 | Stop sounds / mute toggle / Clean on new installs |

Upgrading preserves old bindings. Windows reserves F12, so replace an old Ctrl+Shift+F12 binding in **Hotkeys** before using global keys. Global shortcuts start off. Enable them under **Hotkeys**, resolve any conflicts and test from another window. App profiles can select a board for a foreground game and [pause background work](Library.md#pause-background-work-during-a-game). MIDI and XInput controllers are opt-in. The [controller guide](https://github.com/Slulisee/Relay/blob/main/docs/Controllers.md) covers assignments and feedback. The [remote guide](https://github.com/Slulisee/Relay/blob/main/docs/Remote.md) covers a session-only local web controller and pairing. A remote cannot enable output or unmute.

## Phone remote

You can use one phone as a controller on a **trusted private network**. Relay runs the soundboard and microphone on the PC. Pairing is optional and starts off. The phone can read pad names, so keep the pairing screen and code out of recordings and screen shares.

### Pair on the same network

1. Keep output disarmed for setup. Connect the phone to Wi-Fi on the same private IPv4 subnet as the PC. The PC may use Wi-Fi or Ethernet. Open the **Phone remote** icon in the top bar or use **Preferences → Remote control → Pair a phone**.
2. Select the PC address on that network and choose **Start pairing**. Keep the panel open while **Preparing certificate…** is visible. You can cancel here or close the panel to stop setup. Once the QR code appears, Relay listens on the chosen address over HTTPS on TCP port **47633** for this session. It leaves the firewall unchanged. If you see no address, check the connection and try **Refresh addresses**. Do not forward the port to the internet or use a public or guest network.
3. Scan the QR code on your own PC or type the complete HTTPS address into the phone browser. The QR code contains the address only. Relay creates a new self-signed TLS certificate each session. Your browser may warn that it cannot establish trust.
4. **Before entering the code**, open the certificate details in the phone browser. Compare the certificate’s SHA-256 fingerprint with both lines shown on the PC. All 64 hexadecimal digits must match. **If the browser cannot show the fingerprint, blocks the connection or shows a different value, stop and choose Cancel pairing on the PC.** Keep security checks enabled. Do not install a root certificate. You can still use the separate [local bridge](#this-pc-and-usb).
5. After verifying the fingerprint, choose **Show code** on the PC. Enter all eight digits on the phone, including any leading zeroes, then tap **Connect**. The code expires two minutes after pairing starts. Five wrong attempts also end pairing. Start again with a fresh session and check its new fingerprint.

![Desktop phone pairing panel with address, countdown, certificate fingerprint and code control](images/phone-pair.png)

### Run a set from your phone

1. On the PC, open **Setlists**. Rehearse privately first. Your phone cannot start a performance, change the route or control a rehearsal.
2. With the intended output enabled, choose **Live** on the PC. Check the header on the phone. **Headphones only** means local playback. **B1 active** sends to the Voicemeeter bus. **Output active** uses your chosen Windows send. **Simulation** stays inside the test host.
3. **Now** and **Next** show the actual takes, including requests you queued on the PC. The number beside Next counts outstanding requests. Use **Skip** to advance, **Finish** to go to the outro, or **Stop set** to stop only this sequence. Finish ends a list with no outro. With a beat grid enabled, a transition can wait for the next grid line.
4. If the cue or queue changes during a tap, read the new order before tapping again. **Stop sounds** at the bottom stops all sounds. **Mute** turns off the connected output. Only the PC can turn it back on.

### Set up Quick pads

After **Phone connected** appears on the PC, tap **Quick pads** on your phone. Choose up to six sounds, then tap **Done**. You can search across the library with live output off. Picking sounds here is silent. The pencil lets you change the selection later.

Tap **All sounds** to return to the library. Your six positions last until you disconnect or reload the controller. Removing a sound leaves the other positions in place. To fill a particular opening, tap its **+** and choose a sound. [Illustrated guide](Remote.md#quick-pads).

### Check the controls and end access

Wait for **Phone connected** on the PC. On the phone, try **Find a sound** while disarmed. A page shows up to 24 pads. For a first playback test, use the [headphones-only route](#headphones-only) and enable local playback on the PC.

![Relay browser controller with voice selection, sound pads, mute and stop controls](images/phone.png)

| On the phone | What to expect |
|---|---|
| Tap a pad or hold a Hold pad | A running pad shows what the next press does. For example, a loop says **Stop**, a paused toggle says **Resume** and an active one-shot says **Wait**. Playback requires an enabled, unmuted route. A regular touch plays on lift. A sustained Hold starts after 150 ms. Lift your finger to end that press. |
| **Mic voice** or **Clean** | Change the voice on an enabled route with a confirmed mic channel. The voice selector is unavailable with a muted mic strip or in Pads only mode. |
| **Stop sounds** | Stop sounds and previews. Your mic may still be audible. |
| **Mute** | Mute Relay’s connected output. Only the PC can enable output or unmute it. |

If you see **Too many requests**, pause for a second. The browser releases held pads and retries the status check. It keeps the pairing and skips missed taps. **Stop sounds** and **Mute** remain available. If the connection drops, Relay releases a phone-held pad after about four seconds without confirmation that it is still pressed. Other sounds can keep playing. Check the PC and use **Stop sounds** there if needed.

Use **Disconnect** on the phone or **Revoke access** on the PC when done. Once pairing has started, closing the desktop panel hides the code and leaves the session open. Reopen **Phone remote** to cancel a pending code or revoke access. Access expires after two minutes without contact, eight hours from the start of the session or when Relay quits. If you reload the browser, start a new pairing on the PC.

The phone workflow was tested with simulated audio and local browser sessions. It has not been verified on physical Android or iOS devices. Mobile browsers differ in how they expose certificate details.

### This PC and USB

The local bridge and phone pairing are independent. Both start off. For a browser on the PC, Stream Deck or an authorized Android USB debugging connection, choose **Preferences → Remote control → This PC and USB → Start bridge**. This uses the loopback address `http://127.0.0.1:47632` and a private 32-character session token. Use **Open controller** on the PC or see the [USB and Stream Deck instructions](Remote.md). **Stop bridge** invalidates that token. Revoke Wi-Fi access separately.

## Stop and mute while playing

To control Relay from another application, open **Hotkeys**, enable **Global hotkeys**, choose two distinct keyboard shortcuts and select **Save shortcuts**. Check any conflict in Activity. Global shortcuts start off. Try the following with a generated sound and headphones before joining a call.

1. Start a loop. Press **Ctrl+Shift+F10** to stop sounds. Clips, previews and future scene cues stop. A selected voice stays active.
2. Press **Ctrl+Shift+F11** to mute Relay's output. Wait for the muted state before pressing again. Repeating while the first mute is pending keeps it muted. A delayed unmute request expires after 250 ms. If you still see Mute active, use the on-screen control or press again.
3. Unmuting returns you to disarmed output. Enable pads again when ready.

These are the default bindings on a new installation. Only the two **global keyboard** shortcuts have an independent Windows message queue. They still respect text entry in Relay, shortcut recording, disabled windows and Clip Studio focus. Other pad keys, mouse buttons, local shortcuts, Clean, MIDI and gamepad controls still rely on the desktop. An external app or Windows may reserve a key. The app mute depends on the active route. A disconnected Potato insert can pass the original microphone. Use a hardware or mixer master mute for privacy.

## After deleting a sound

A scene, setlist, shortcut or external button can still reference a deleted pad number. Relay 0.8.6 keeps a running counter in the library so new sounds keep separate numbers across restarts. A new recording won't replace a deleted sound in an existing scene. Use **Check sounds** and edit missing cues. Reassign controls that still point to the old pad. Undoing a deletion restores the original pad with its own number.

**Upgrading from an older library?** Relay checks the saved rows and internal references before allocating new numbers. It cannot infer numbers held solely by external buttons, nor detect every assignment that already changed in an older version. Check Stream Deck, remote, MIDI and gamepad buttons and preview important scenes before going live. Keep the matching data backup when reverting to an older version.

## Save, move and remove

### Share only the audio you selected

**If you used 0.8.8, re-export sensitive cuts before sending them.** Older board packs carry the complete recordings. In 0.8.8 a cached reverse, pitch or speed edit could reuse the wrong cut, and a tiny positive end time could be interpreted as the end of the file. Updating Relay leaves already exported files unchanged.

1. For one pad, right-click it and choose **Export pack…**. For several, Ctrl+click the pads and use **Edit batch → Export pack…**. The board menu exports the board. Check the count and names in the review even if you were searching.
2. Keep **Share copy** selected. Check each source cut and output duration. Click the headphones to hear one pass of the actual rendered audio on your monitor. You can save the pack with no device connected.
3. By default the receiver sees **Shared sounds** with **Sound 001**, **Sound 002** and so on. Turn on **Keep pad names** only after reviewing the names. The audio itself can still contain identifying speech.
4. Choose **Save copy…** and select a location outside the Relay data folder. **Cancel export** can stop the job before the final file is published. Send the resulting `.relaypack` yourself. Relay sends nothing over the network.
5. The recipient chooses **Import pack** and reviews the proposed board before accepting. A naming conflict creates a new board. Resetting trims on a shared copy can only reveal the samples you exported.

Share copy renders a single stereo pass at 48 kHz with the trim, reverse, speed, pitch, gain, normalization, pan and fades applied. It omits the original recording outside the cut, transcript, tags, usage history, local paths, hotkeys and linked actions. Loop repeats and live microphone, ducking, monitor or output routing are excluded. Both edited channels are saved as they are for WAV export. If the selection spans the whole file, all of its audio will be included.

**Editable pack → Save originals…** includes the entire source, even audio outside the cuts. It retains names, transcripts, tags, edits and playback settings for collaboration. Use it only when the recipient should have those originals. [More export choices and limits](Library.md#perform-and-export).

### Back up or restore a library

1. Keep a separate backup for voice profiles, device preferences and controls. A board pack only moves the sounds on that board.
2. Use **Import pack**. Review the proposed name, transcripts and voice actions. Click OK to make a separate board. Reassign hotkeys. Before a major change, close Relay and back up the entire `%LOCALAPPDATA%\Relay` folder. Restore that folder while the app is closed. Keep your copy private.
3. To update, quit Relay from the tray, save a backup and run the newer installer. Keep all portable files from the same version. To go back, use an earlier package with its matching data backup.
4. To remove an installed copy, close Relay and use **Settings → Apps → Installed apps → Relay → Uninstall**. For portable use, remove the extracted program folder. Both leave the local library in place. Restore the original input inside your chat app. Manage external drivers separately.

### Restore a library snapshot

If an upgrade was interrupted, try opening Relay again first. SQLite rolls back unfinished database changes. Restoring an older snapshot takes your boards, pad edits and saved settings back to the time of that copy. Keep snapshots private. Audio files and personal voice profiles need separate backups.

1. Quit Relay from the tray. Keep the whole data folder by renaming it to an unused name. The default location is `%LOCALAPPDATA%\Relay`.
2. In the saved folder, open `Backups`. Choose the copy from just before the upgrade. Look for `Before-library-*.db` or, for a library without a recorded release, `Before-0.2-*.db`. Relay uses UTC for new filenames. Retrying an upgrade can leave more than one copy.
3. Create a fresh folder at the original location. Copy the chosen file into it as `Relay.db` and copy the matching `Media` folder alongside it. Leave `Relay.db-wal` and `Relay.db-shm` in the saved folder.
4. Open Relay and check the boards, shortcuts and selected devices. Preview a few sounds in headphones before enabling live output. If you are returning to an older release, open the restored library with that release first. A newer release may upgrade it again.

## Recover after a desktop crash

**Mute the microphone at the hardware first.** Leave calls and stop streaming before testing. If Relay’s audio engine also stops, Potato restarts or the audio connection fails, your original microphone may reach B1 again. A missing window or a silent meter alone cannot confirm privacy.

| What was running when the desktop exited? | What to expect in Relay 0.11.0 |
|---|---|
| Potato with **B1 active**, **Pads only** enabled or **App mute** on | The surviving engine stops playback, disarms the board and keeps B1 muted while it receives valid audio from Potato. Use the recovery steps below. |
| Potato with output disarmed and App mute off | The engine disconnects. Potato can continue carrying your original mic. Reopen Relay and connect normally. |
| Windows audio, including a virtual cable | Relay closes its Windows audio streams. Reopen Relay, check the devices and connect normally. Check the input selected in your chat app too. |

### Recover a muted Potato session

1. Reopen the same copy of Relay. If the status shows **App mute · Route fault** and Relay reports an interrupted session, open **Audio setup → Recover while muted**. This keeps the existing connection to Potato in place while Relay checks it.
2. If the check fails, keep the hardware mic muted. Restore the original strip 1 mic, B1 assignments and A1 headphones. The [Potato setup](#voicemeeter-potato) requires both master buses unmuted. Retry only when you can do so privately.
3. If you need to abandon that connection, choose **Audio setup → Disconnect** and confirm. This option stays available when the route check fails. Cancelling the confirmation or closing the panel leaves the mute in place. Releasing the connection can expose the original mic immediately. Check your devices before making a new connection.
4. After successful recovery, verify **App mute**. Old sounds stay stopped. Choose **Unmute** only when ready for the clean mic to reach B1. Unmuting leaves the board disarmed. Check the channel privately, then choose **Enable B1** separately to resume live effects and pads.

If only a studio voice paused, choose the voice again to retry. Changing a window preference or editing a parameter leaves the pause in place. The retry starts with fresh effects. Check Voice lock before returning to the call. Users of 0.6.1 should [update](#installation) before retrying a learned voice with Echo in the rack.

## Retry a save

Open **Activity** to read the latest message. Check the cause before trying the same edit again.

| Message | What to do |
|---|---|
| The library is locked | Wait for the other write to finish, then save again. |
| The library is read-only | Check that your Windows account can write to the library folder. |
| The database or disk is full | Check free space on the library drive. If space is available, check the database size limit. Keep the existing library files together. |

A failed change to a saved effects rack, speech template, pronunciation, watched folder or **Pause for app profiles** keeps the last saved value. For example, if **Unwatch** fails, the folder remains on the list and stays watched. A later board save will not apply the rejected change. If **Save pronunciation** fails, the two spellings stay in their fields while the panel remains open. Press **Save pronunciation** again after fixing the problem.

## Troubleshooting

| Symptom | What to check |
|---|---|
| I hear it but others don't | A headphones button is private. Check the enabled route, **Monitor** versus broadcast, B1 master, the receiving mic selector, push-to-talk and the app's input sensitivity. |
| My voice is doubled | Keep one microphone source in chat or OBS. Disable direct monitoring or **Listen**. Do not return the chat output to the mic bus. |
| Effects do nothing | Choose the actual L/R voice channel, apply the route, enable playback and confirm the receiving app uses the mixed mic. |
| No audio, `0x8889000A` | Another app may hold the endpoint exclusively. Use Potato's A1 while Potato owns the headphones, or select a different available playback device. |
| OUT callback is busy | Another client owns the Potato insert. Close it deliberately if appropriate or choose Windows audio. Relay does not take it over. |
| Crackles or a late scene | Check missed callbacks, close heavy jobs, choose a simpler voice and test the device buffer separately. The displayed period is only one device block. |
| Missing sound or failed import | For an existing pad, use [Relink file](Library.md#restore-an-existing-sound). For new files, use **Activity → Import report**. Check codecs and free space or try a short WAV. Four hours is the source ceiling. Pitch, speed and reverse use a 128 MiB processing limit, about 349 s at normal speed. Trim first. |
| App missing or replay unavailable | Open its main window in your unlocked Windows session. Reopen the picker to refresh the list. Relay, Voicemeeter and the Windows audio engine are excluded. Check the audio connection and turn mic replay off. |
| Empty or incomplete app replay | Start a new session and play a short sound in the chosen app. Stop promptly. Silence pushes earlier audio out of the window. An app may play through an unrelated process. Missing timing data can reset the buffer. Relay discards silent or incomplete results. |
| The app vanished | Check the notification area. Restore from the tray, or turn off **Minimize to tray**. |
| Need help | [Open an issue](https://github.com/Slulisee/Relay/issues) with version, Windows build, route type and reproduction steps. Remove personal names, tokens, recordings and paths. |
