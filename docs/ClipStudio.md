# Clip Studio

Right-click a pad and choose **Clip Studio**. Opening the editor is silent. You can edit and save pads with the audio engine disconnected. Only listening requires a connected monitor.

## Compare a quick edit

For a single cut or effect change, press **F2** on a pad to open **Edit sound**. Connect a private headphone monitor. Opening the panel never plays audio.

1. Change the trim, fades, pitch or another setting. Choose **A · Original** to hear the entire source at normal speed with its original stereo balance. Choose **B · Edited** to hear the current edit, including headphone pan and any loop crossfade.
2. With focus inside the editor, press **A** or **B** to switch sides. Each starts at its own beginning. The shortcuts leave text fields and hotkey assignment alone. Tab moves between controls and Space activates the focused button.
3. Press the active letter again or use **Stop comparison** to stop listening or cancel measurement. **Esc** closes the panel. **Preview** plays the edit at its actual gain so you can judge a volume change.

Relay measures both versions on the first request. A long source can take a while. It turns down the louder version and reduces both further if needed to leave 3 dB of estimated true-peak headroom, including any positive monitor gain. It never raises either version above its own playback level. Clips shorter than 400 ms use a momentary measurement padded with silence. Very quiet, silent or invalid clips do not start a comparison.

The comparison only goes to the private monitor. It does not change gain settings, trigger a scene voice, create a pad or save an edit. **Save** still commits your actual edit. Pitch, speed and reverse use the usual render cache. For those effects both the selected source and its rendered duration must fit roughly 349 seconds. Longer unprocessed originals can be measured in chunks.

## Make a two-part edit

1. Click the waveform where the second part should begin. **Snap** searches for a nearby zero crossing within five milliseconds. **Split here** or S divides the selected region.
2. Select a region in the running order. Use the up and down arrows to change the order. **Duplicate** repeats a region. **Remove** takes it out of the edit. The original recording stays intact.
3. On **Region**, name each part, drag the highlighted edges or enter **Start** and **End** times. **Start here** and **End here** use the cursor. Give the second part a short **Gap first** to add silence before it.
4. Choose **A · Original** and **B · Edit** to compare in headphones. **Hear region** plays the selection by itself. **Mono** checks how the finished edit folds down.
5. On **Mix**, enter a variant name. **Save variant** makes one new pad in the source board. **Slice to pads** makes a numbered pad for each region. Relay leaves the original pad untouched.

For automatic phrase or transient detection, use **Find similar or transcribe → Slice, isolate & tag**. Clip Studio is for cuts you place and arrange yourself.

## Source and output

The top waveform shows the left and right channels of the saved source trim. Times start at zero within that trim. Scroll over the waveform to zoom, hold Shift and scroll to pan, or use **Fit** for the selected region. **1×** returns to the full range. Close zoom shows individual samples. Click above the bars to position the cursor right beside a trim edge.

The lower timeline shows the rendered running order. Each row gives the output start and end, including any leading gap. The source cursor stays independent of the playback line. Cutting a reversed region keeps its parts in playback order. Splitting adds four-millisecond fades at the new edges. Adjust them if you need a hard cut. Splitting also copies the gain, speed, pitch and percentage-based duck envelope to each new part.

**Markers** are named positions on the source. Press M or choose **Marker**, then name the marker on its tab. Click a marker time to jump to it. Moving a region leaves its markers in place. **Split at markers** divides every region containing an interior marker, including repeated uses of the same range. The following part inherits the marker name. Removing a marker leaves existing cuts intact.

## Adjust the sound

- **Gain** ranges from −60 to +12 dB. A normalized source retains its existing normalization correction. Fades use milliseconds from 0 to 5,000. Gaps accept 0 to 10,000 ms.
- **Speed** adjusts duration between 0.25× and 4×. **Pitch** transposes independently by up to 12 semitones in either direction. Strong settings and very short sounds can produce audible grain artifacts.
- **Duck envelope** lowers a section of the selected region. Set depth below 0 dB and enter the start and end as percentages of its playback duration. The change ramps over up to 20 ms on each side. The original pad’s separate speech ducking setting carries over to new pads.
- **Stereo width** applies across the edit. 100% preserves the original image, 0% produces two equal mono channels and 200% doubles the side component. **Invert right** flips right-channel polarity before the width adjustment.
- The correlation and mono change below the waveform describe the selected source range. **Mix** adds an estimate after polarity and width processing. The phase warning appears if either measurement loses more than 6 dB in mono. The estimate excludes timing and envelope effects. Listen with **Mono** to check the rendered result.
- **A** starts with the saved trim, gain, fades, reverse, speed and pitch. **B** plays the assembled edit. Relay reduces the louder preview to the quieter measured loudness. Matching is skipped below −65 LUFS. The mono check folds the matched edit down without restoring lost level. **Hear region** uses the region’s own render level.
- A/B previews use the private monitor route. They do not arm an output, trigger scene voices, apply live sends or include headphone pan. The monitor must be routed privately in your mixer. New pads retain the source’s headphone pan and live and local sends.

Preview matching never changes saved levels. If a render exceeds full scale, both channels receive a common reduction to a peak of 0.98. This protection applies to the whole joined variant or independently to each separate pad. New pads contain the rendered samples with no second set of fades, no global key and no scene voice. Their triggers remain independent.

## Drafts, undo and limits

Changes save to the local library after a short pause. **Save draft** writes immediately. A draft belongs to this pad, media file and exact saved trim. Reopening the same selection restores the running order, markers and controls without starting playback. A different trim or relinked recording opens its own draft. Drafts are local library metadata. Export a rendered variant to share the result.

The editor keeps 48 undo steps during the session. **Reset** starts again from the saved pad and is undoable. Board-level undo removes the last saved variant or the entire slice batch if it was the last library change. Closing the window cancels pending renders and releases its own private preview.

Source trim and total rendered length are each limited to 180 seconds. The editor reads just the selected range from the media file. For a longer recording, choose **Edit sound**, save a shorter range, then reopen Clip Studio. Up to 64 markers and 64 regions fit in one draft. Repeated regions can reference at most 360 seconds of source material in total.

## Shortcuts

| Keys | Action |
|---|---|
| S / M | Split at cursor / add marker |
| Left / Right on the waveform | Move 10 ms |
| Shift + Left / Right | Move 1 ms |
| Ctrl + Left / Right | Move one sample frame |
| Home / End | Jump to the source boundary |
| Alt + Up / Down | Move the selected region |
| Ctrl + D / Delete | Duplicate / remove the selected region |
| Ctrl + Z / Ctrl + Y | Undo / redo |
| Ctrl + S | Save draft |
| Space on waveform | Play the edit or stop its preview |
| Escape | Cancel a running job or close the window |

## Verification

Run the offline suite on Windows with Visual Studio Build Tools.

~~~powershell
.\tests\ClipStudioTests.ps1 -Offline
~~~

After building the Release engine, run the full suite.

~~~powershell
.\tests\ClipStudioTests.ps1
~~~

The offline checks exercise synthetic stereo and polarity samples, cuts, timing, level matching, state recovery, invalid edits and offscreen WPF controls. The full suite adds private playback using the isolated simulated engine and temporary named pipes. Neither suite records a microphone or sends audio to physical outputs. Screenshots are saved under the build folder in clipstudio-tests.

Run the quick editor checks separately with `.\tests\QuickCompareTests.ps1 -Offline` for synthetic level and file checks, or `.\tests\QuickCompareTests.ps1` to include keyboard navigation, cancellation and simulated private playback on an isolated Windows desktop. Results and images go to `build\quickcompare-tests`.
