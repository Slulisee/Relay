# MIDI, gamepad and hotkey controls

Relay can listen to one Windows MIDI input, one optional MIDI lighting output and one XInput controller. All three are off initially. The desktop app owns them. Keep Relay running in the tray to use hardware controls while gaming. Keyboard shortcuts have an independent global toggle.

## Assign a button

1. Open **Mixer & preferences → MIDI & gamepad**, or right-click a sound and select **Assign MIDI or gamepad**.
2. Select your MIDI input or gamepad slot, then choose **Apply devices**. Check for the connected status. For a USB controller that is not listed, choose **Refresh list** after Windows detects it.
3. Choose an action and click **Learn**. Press one button or move a fader. Check the detected channel and note, controller number or gamepad button. The learned event is consumed.
4. Choose **Assign**. Relay requests confirmation before replacing an assignment. The × button next to an assignment removes it.
5. Start with **Preview**. Connect the audio route before testing. The sound should reach your monitor alone. Enable live output separately when ready for a **Play** test.

The picker offers the first 24 search results. For a different pad, right-click that pad and open **Assign MIDI or gamepad**. Changes are saved in Relay's local settings. Audio packs do not contain hardware assignments.

## Available mappings

| Control | Behavior |
|---|---|
| Play | Follows the assigned pad's mode. Hold and hold-loop pads stop on release. |
| Preview | Plays only on the local monitor. It never arms broadcast. |
| Hold voice | Applies the chosen voice until release. A channel must be confirmed and live output armed. The last still-held voice takes priority. |
| Scene | Runs a [saved sequence](Scenes.md). Hold scenes end when the button is released. |
| Stop sounds | Stops current playback. |
| Mute only | Latches app mute. Clear mute manually in Relay. A lost audio connection may restore the original mic. Use a hardware mute or Potato master mute for privacy. |
| Clean voice | Restores the original voice. |
| Random pad | Triggers a playable sound from the current board while armed. |
| Continuous MIDI controls | Adjust sound level from −48 to 0 dB, monitor level from −60 to 0 dB, pitch from −12 to +12 semitones, voice amount, tone, room or ducking from 0 to 24 dB. |

Note on with velocity zero counts as release. CC values 64–127 count as pressed for button actions. For continuous actions, the whole 0–127 range is active. Only the assigned channel and number control the action. MIDI mappings follow the selected input. Switching to another controller with the same note numbers keeps those assignments.

For XInput, the D-pad, A/B/X/Y, bumpers, stick clicks, Start, Back and triggers are available. Triggers count as pressed above 90 of 255. Held buttons at connection are ignored until released and pressed again. Relay does not consume controller input from the game. Choose combinations that will not interfere with gameplay.

## Optional controller lights

Choose a MIDI output only if the device accepts note messages as light feedback. Relay sends note-on velocity 127 or 0 on each assigned note's channel and number. A synthesizer may play these messages as notes. Avoid MIDI-thru and loopback routes. Vendor-specific SysEx, color protocols and CC feedback are not included. Set **MIDI lights** to **Off** and apply to disable output.

## Hotkeys and game profiles

Open **Mixer & preferences → Hotkeys**. Click a shortcut field, press a chord, then save. Backspace clears a binding. Esc cancels key capture. Configure pad bindings in **Edit sound**. Use **Global hotkeys** for background use. Avoid chords reserved by Windows or games.

In **App profiles**, enter a file name ending in `.exe`, pick a board and choose **Assign**. Save shortcuts. A foreground application change can select the board. It never starts playback or unmutes the mic.

## Keyboard and mouse gestures

To clip a recent phrase, enable 5, 15 or 30 seconds in **Capture → Instant replay**. Bind **Save recent audio** to **Press**, **On release** or **Double tap**. If you started **App replay** instead, the same shortcut stops it and opens a draft for review. With mic replay it opens a draft or saves the available microphone history, according to **Review before saving**. The gesture never turns replay on, plays a clip or unmutes you. See [session controls](Signal.md#session-controls).

Open **Hotkeys → Gestures**. Pick a side button or click the shortcut field and press a chord. Choose a timing, action and target. Click **Add gesture** for each binding, then **Save shortcuts**. To remove an assignment, use the cross beside it and save. Assignments are local to this library. Search the board first to narrow the 64 pad choices. A saved gesture follows its pad ID when you switch boards.

| Timing | What happens |
|---|---|
| Press | Runs immediately. A normally held pad plays once. |
| On release | Runs once on key up. A missing release cancels the action. |
| Double tap | The second press fires within a configurable 160–700 ms window. A single tap does nothing. |
| While held | Keeps a voice override, private loop or gated pad until release. A live pad loops only if its mode loops. |
| Toggle | The second press releases that override or playback. |

One chord has one action. Regular presses incur no double-tap delay. Hold and toggle work on pads and voices. **Mute only** cannot unmute. The separate default mute shortcut is a toggle. A missing source, Stop, mute or disarm cancels pending gestures. With local shortcuts, leaving the window also cancels holds. Private previews use the monitor, including while disarmed. Use an isolated monitor and keep the global switch off during setup.

Side buttons also reach the foreground app, which may use them to navigate back or forward. Global shortcuts are opt-in. Avoid OS and game shortcuts. Windows reserves F12. If you upgraded from an earlier release, replace that old Clean assignment with an available chord, such as Ctrl+Shift+F9. Global registration failures are reported. Key repeat never counts as a second tap.

See the [gesture tests](../tests/GestureTests.cs), Windows [shortcut registration](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey), [mouse flags](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawmouse) and [input device notifications](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-input-device-change).

## Troubleshooting

- If a MIDI connection changes, recheck the selected device and apply again. Release held actions first. Two identical MIDI devices may be distinguished only by their enumeration order.
- If the controller is absent, verify that it supports XInput. A generic DirectInput-only controller will not appear.
- For a stale mapping after deleting a pad, remove the **Missing pad** assignment. Create a fresh assignment for the new pad.
- Set both devices to **Off** and choose **Apply devices** to stop listening without deleting the mappings.

## Implementation and evidence

[ControlInputs.cs](../desktop/UI/ControlInputs.cs) handles Windows MIDI messages, gamepad edges, release tracking, light output and bounded-rate CC updates. [ControllerPanel.cs](../desktop/UI/ControllerPanel.cs) implements device choices and learn mode. [HotkeyService.cs](../desktop/HotkeyService.cs) owns global shortcuts and app profiles.

Run `powershell -NoProfile -File .\tests\Test-DesktopUI.ps1` from the repository root with Visual Studio Build Tools and .NET Framework 4.8 installed. [DesktopUiTests.cs](../tests/DesktopUiTests.cs) uses a separate test library and checks synthetic MIDI packets, gamepad transitions and WPF rendering. It does not open a controller or an audio callback. Hardware-specific lights, USB reconnect and in-game behavior need a real-device test.

Windows references include [midiInOpen](https://learn.microsoft.com/en-us/windows/win32/api/mmeapi/nf-mmeapi-midiinopen) and [XInputGetState](https://learn.microsoft.com/en-us/windows/win32/api/xinput/nf-xinput-xinputgetstate).
