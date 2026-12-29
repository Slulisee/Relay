# Pad mix and loop controls

Open a pad's menu and choose **Edit pad** or press **F2** on a selected sound. Changes apply to the next trigger after saving. Use **Preview** to check the edited sound in headphones before sending it.

| Control | What changes |
| --- | --- |
| Gain and Normalize | Set the shared source level before splitting the two sends. |
| Live send | Scale the pad on the microphone output from 0% to 200%. Set 0% to keep the pad off the live bus. |
| Headphone send | Scale local monitoring during live playback from 0% to 200%. This follows the global monitor switch and local level. |
| Headphone pan | Balance the two local channels. Live left and right remain independent. Exported WAV files include the existing pan adjustment. |
| Volume lock | Disable Gain, Normalize, Live send, Headphone send and Headphone pan. Batch changes preserve these fields. Unlock in the editor to change them. |
| Duck for speech | Turn down this pad on both destinations while speech is detected. Set the amount globally. Leave this off for a sound that should keep its level. |
| Loop crossfade | Blend the final 0–200 ms into the start of the selected loop. The engine caps the overlap at half the selected duration. |
| During playback | Mix normally, mute other sounds temporarily or stop all other live pad IDs on trigger. |
| Stop group | Stop live instances in the named exclusive group. Group matching ignores case and surrounding spaces. The editor uses the saved group. |
| Playback priority | Pick Low for background sounds, Normal for ordinary pads or High for cues that should be able to replace other sounds at capacity. |
| Protect | Keep this playing sound from being replaced automatically when every playback slot is in use. |

**To keep a sound private**, choose Preview. It works while disarmed, uses the global local level and respects headphone pan. It ignores per-pad sends, ducking, exclusive groups, other-pad actions and linked voices. Arming while a preview is playing never converts it to a live trigger. The editor repeats a preview for Loop and Hold loop modes. Closing the editor stops its own preview.

A live trigger with a zero Live send still requires arming and monitoring. It does not engage the pad's linked scene voice or other-pad actions. Disable Live send and leave Headphone send above zero for a sound intended only for your local mix. If both destinations are muted, the desktop rejects the trigger. A local sound can still leak acoustically or be captured by other loopback software.

**Mute other pads** leaves the other playheads advancing silently. They fade back in when the muting sound finishes, pauses or is released. If several muting pads are active, the newest one wins. Copies of the same pad ID remain together. **Stop other pads** ends the other sounds permanently. A group or pad stop leaves private previews alone.

**Crossfade timing.** A positive overlap blends the end and head using complementary linear weights. The first play starts at the selected beginning with the intro fade. Repeats resume after the blended head, shortening each repeat by the overlap. For example, a two-second selection with 100 ms overlap repeats every 1.9 seconds. Crossfade replaces fades at the seam. Zero leaves the existing fade and loop behavior intact. Use the zero-crossing snap and listen for a natural join before saving.

### When the board is full

Relay has 16 simultaneous live playback slots. Every overlap takes a slot. The headphone preview has its own slot. A new play uses a free slot first. If all slots are occupied, it can replace an unprotected sound of equal or lower priority. The mixer prefers quiet or paused sounds, then lower priority, then the oldest copy. Replaced sounds fade out over about 3 ms.

Use **High** and **Protect** together for an important announcement. High lets it replace other eligible sounds. Protect keeps later automatic replacements from interrupting it. Protection still allows explicit stops, a restart or repeat limit on that same pad, exclusive groups, Stop other pads and emergency controls. A sound at any priority can be refused if no suitable slot is available. Relay shows a message and leaves the existing mix playing. Stop a sound or wait for one to end, then trigger again.

At capacity, Relay waits for the engine to confirm the new copy before activating its linked voice or counting the play. A linked voice can therefore start one status update after the sound. Very short clips can finish before that update. Keep a slot open for timing-critical cues.

Older boards and exported packs start at Normal priority without protection, 100% on both sends, speech ducking on, no volume lock, ordinary mixing and zero crossfade. Existing headphone pan is preserved.

## Verification

The [desktop harness](../tests/PadPlaybackTests.cs) uses an isolated database, an off-screen editor and a synthetic engine. The [native tests](../native/tests/MixerTests.cpp) compare both output paths sample by sample. [Pipe smoke tests](../native/tests/Smoke.py) cover both command versions, private playback, bounds checking and 16 concurrent streamed loops with a 200 ms overlap.

~~~powershell
.\native\build.ps1 -Config Test
.\tests\PadPlaybackTests.ps1
.\tests\PriorityTests.ps1 -Config Test
python .\native\tests\Smoke.py ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value) --exe .\native\out\Test\RelayEngine.exe
~~~

All three suites passed with synthetic signals. These checks do not establish end-to-end timing or audible quality in a particular receiving application. See [the engine reference](Engine.md) for command formats and [Check B1](RouteCheck.md) for read-only diagnostics.

To choose a gain relative to your microphone, see [Speech reference](SpeechLevel.md). The action changes the editor draft. Check it in headphones before saving.
