# Setlists

Use **Setlists** in the sidebar for a sequence in which each sound leads to the next. Use [Scenes](Scenes.md) for absolute cue times and temporary voice changes.

## Make your first list

1. Open a board or search for sounds. Ctrl+click a few pads if you want to limit the selection.
2. Open **Setlists** and choose **From board** or **From selection**. The first 64 playable results become an editable list. **New setlist** starts empty.
3. Choose a row to change its role, loop count, order or alternate takes. Search below the tracks to add another pad. Choose **Save setlist**.
4. Connect an audio route and choose **Rehearse** to hear the main sequence on your monitor. The separate background bed and live voices are skipped. Loop passes are previewed as individual starts.
5. Enable output separately when ready. **Live** starts the selected list. Closing the panel keeps it running. Reopen **Setlists** for controls, or press **Stop sounds** to cancel all playback.

Use **Check sounds** on a saved setlist to [review all its sounds](Scenes.md#check-sounds-before-a-performance) before committing memory. This includes the bed, intro, outro and alternate takes. Individual pad delay under Preferences only applies to direct sends. Setlists use the talk delay saved with the list.

## Structure

| Role | Behavior |
|---|---|
| Intro | Plays before the main section in list order. |
| Track | Follows the chosen play order and number of main passes. |
| Bed | Loops underneath the intro and tracks, then stops at the outro or end. Use one distinct background pad. |
| Outro | Plays at the end in list order. **Finish** jumps to this section. |

For a spoken intro, looping sound and sign-off, add three pads. Set the first role to **Intro**, the middle **Loop count** to 3, and the final role to **Outro**. A stinger over a bed uses an intro and a separate bed. Give them different exclusive groups and keep their pad interaction settings compatible with simultaneous playback.

A setlist temporarily treats ordinary pads as single starts and looping entries as timed loops. It preserves the pad's saved trigger mode. Pad gain, cooldown, groups, sending levels and voice assignments remain in effect. Missing pads are rejected before launch. The list stops if a required sound fails to start.

## Shuffle and alternate takes

- **In order** follows the main tracks in their displayed order.
- **Shuffle** draws each main track once per pass.
- **Weighted shuffle** gives each main track one to eight tickets per pass. A weight of 3 schedules three draws, independently of the loop count.
- **Avoid last** excludes up to the last 16 main pad identities while another eligible ticket remains. If every remaining ticket conflicts, the least recent choice is allowed. A one-track list can repeat.
- **Add take** attaches up to seven alternates to a main track. Draws rotate through the primary sound and its alternate takes. Repeated loops within one draw use the same take.
- **Fixed seed** reproduces the same order with unchanged settings. Disable it for a fresh seed on each run. The performance display shows the seed in use.

Each saved list has 1–64 rows, 1–16 passes, and at most 512 planned plays including loop repetitions. A background bed persists only for the run. There is no recursive scheduling. A restart restores definitions and leaves playback idle.

## Queue and timing

**Queue next** inserts sounds after the current item, in the order requested. Up to 32 additions are accepted per run. Use the + beside a listed track or search across boards. **Clear queue** removes pending additions. **Skip** advances to the next item. **Finish** drops the pending queue and remaining main section, and moves to the outro. Without an outro, it stops immediately. **Stop** in this panel releases the setlist's playback tokens. **Stop sounds** cancels all current sounds.

Tap at least twice to set 40–240 BPM. Relay takes the median of up to six intervals. A pause longer than 1.6 seconds starts a new measurement. Tap and grid changes on the playback page apply to the next run. Change them in **Edit** and save for persistence.

**Talk delay** adds 0–3,000 ms before playback, leaving time to hold your own push-to-talk key. **Count in** adds up to eight visual beats. **Beat grid** aligns the initial and subsequent starts to the next one-, two- or four-beat boundary. A recent tap supplies the grid origin. Free timing starts as soon as the delay and count-in end. Relay never presses the talk key or controls the receiving app.

Timing uses a monotonic Windows clock and a dispatcher timer. It is suitable for performance cues, with scheduling jitter and audio buffer delay. For sample-accurate arrangements, render one clip ahead of time. A start more than 250 ms late cancels the set. Stop, disarm, mute and route changes cancel pending events. No queued audio resumes automatically.

## Checks

Run `powershell -NoProfile -File .\tests\SetlistTests.ps1 -PlanOnly` for deterministic planning checks. After building the native Release engine, omit `-PlanOnly` for isolated tests with a synthetic signal. The suite needs local test pipes. It does not attach to Voicemeeter, a microphone, or speakers. The tests cover weighted bags, exclusion across 250 seeds, all supported tempos, talk delay, private playback, queue order, loops, independent playback, cancellation and restart. [Desktop UI checks](../tests/DesktopUiTests.cs) exercise the editor, alternate take picker, saved list, narrow layout and disconnected controls.
