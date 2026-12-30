# Making a soundboard usable during a call

The original board put seven small commands beside search, repeated a multicolor waveform and a playback-mode badge on every pad, and gave almost every action the same rounded container. On a small window a library task competed with the two actions that matter most during a call, playing a sound and stopping it.

## Finding your mic in Soundcheck

The route comes first. The headphone test has a persistent three-position track with a dot for each channel position. The active point turns into a square, the label gains a play symbol and the background reverses. A center pulse goes to both sides. A one-second gap between starts makes the pattern easy to follow without a moving waveform. The indicators follow the player position. Only the listener can confirm that the right speaker played.

The mic check separates measuring from changing the route. Two live meters show the level on each side. The action names the suggested side and appears only after enough evidence. The setup page retains the manual choices. Short spoken status updates at phase changes avoid reading every level sample. The design draws on [Windows button guidance](https://learn.microsoft.com/en-us/windows/apps/design/controls/buttons), [W3C guidance on status messages](https://www.w3.org/WAI/WCAG22/Understanding/status-messages.html) and the [Windows peak meter model](https://learn.microsoft.com/en-us/windows/win32/coreaudio/peak-meters). Screen-reader speech on a real desktop still needs assessment.

## Playing by sight on a phone

Compare [Ableton Note’s pad grid](https://www.ableton.com/en/note/) with [TouchOSC’s customizable controls](https://hexler.net/touchosc/manual/complete). One emphasizes repeated performance gestures. The other lets performers choose their layout. Relay uses the desktop pad’s color, number and eight geometric prints on the phone, keeps three favorite voices beside the picker and keeps Stop sounds within reach while scrolling. The dark desktop voice strip shares the phone’s orange waveform and clear active state. A filled outline and dot distinguish a playing pad even without color.

A first mobile pass hid the last two starter pads under the bottom controls at 393 × 852 CSS pixels. Adjusting print height and margins instead of shrinking button targets brings all eight into view at that size. The smaller 320 × 568 view scrolls. A stationary touch waits 150 ms for a possible scroll. Moving more than nine pixels during that interval cancels it. [Browser gesture cancellation](https://developer.mozilla.org/en-US/docs/Web/CSS/Reference/Properties/touch-action) and focus loss release the hold. The [44-pixel enhanced touch target](https://www.w3.org/WAI/WCAG22/Understanding/target-size-enhanced.html) informed the toolbar and footer. These checks cover measured dimensions and simulated gestures. They do not measure error rates in real calls.

## What we learned

| Evidence | Decision in Relay | Test to run |
|---|---|---|
| A [Voicemod user](https://www.reddit.com/r/voicemod/comments/1hepka3) described wanting to adjust a sound without firing it. | The pad body triggers. The headphones audition. The ellipsis and F2 edit. Selection has its own mode. | Enter a trim change while armed. The call recording must contain no preview. |
| Players asked for [reordering](https://www.reddit.com/r/voicemod/comments/179180g), [quick access to related voices and sounds](https://www.reddit.com/r/voicemod/comments/18cfi3h) and [persistent favorites](https://www.reddit.com/r/voicemod/comments/1eimqer). | Named boards, drag order, Starred, Recent, voice shortcuts and per-app boards. Starred is a view across boards. | Find the same sound from a second game, on a full board and in compact mode. |
| [Novation's Launchpad custom layouts](https://novationmusic.com/articles/launchpads-custom-modes-expand-your-horizons/) and the [EP–133 guide](https://teenage.engineering/guides/ep-133) put performance actions in stable places and editing in dedicated modes. | Each pad has a number, title and repeatable print. A user can assign the print separately from color. Status and stop stay at the bottom. | Change a pad's position. Check that the artwork follows it and the displayed index updates. |
| [Ableton's Session View](https://www.ableton.com/en/live-manual/12/session-view/) makes launch, stop and playback state apparent in a dense grid. | Active pad names include a play or preview symbol. The playback line can be suppressed independently. | Test loop, one-shot, private cue and keyboard focus without relying on hue. |
| [Linear's redesign report](https://linear.app/now/how-we-redesigned-the-linear-ui) and [essay about settings](https://linear.app/now/settings-are-not-a-design-failure) explain the trade between a focused workspace and individual control. | Library on the left, live controls in a strip, search and import together. Hide sections independently. Collapse the sidebar when width is scarce. | At 640 pixels, reach boards, settings and stop. Reopen after changing preferences. |
| Apple's [2025 awards](https://developer.apple.com/design/awards/2025/) highlighted the approachability of advanced editing in Moises and Feather. | Keep detailed tools one level down. Preserve the edit draft on the return from a caller preview. | Trim, audition a call simulation, return and verify the trim. |
| [Windows typography](https://learn.microsoft.com/en-us/windows/apps/design/signature-experiences/typography) and [WPF automatic layout](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/use-automatic-layout-overview) emphasize a readable hierarchy and room for translated text. | Segoe UI titles, mono timing labels, variable-width controls and localized names. Store command values independently from display strings. | Switch languages while a pad with the same name as a command is visible. Check it remains unchanged. |
| [WCAG 2.2](https://www.w3.org/TR/WCAG22/) provides useful contrast, focus and target-size criteria. | Visible keyboard focus, separate cue controls, accessible names, high-contrast fallback, reduced meter motion and keyboard alternatives for dragging. | Exercise Narrator, keyboard-only navigation, high contrast and 200% Windows scaling. |

Forum reports are examples of friction. They do not measure how common a preference is. Awards are curation, not controlled usability trials. No comparative approval rating or accessibility certification is claimed.

## Visual system

**Paper** uses warm stock, dark type, a fixed charcoal sidebar and an orange three-cut mark. Each generated print has a different silhouette. Rings, waves, bursts, folds, a record, lightning, dots and ripples are drawn from vector primitives in [Print.cs](../desktop/UI/Print.cs). No covers need fetching. Paper and Graphite use the same commands and hit areas.

![The eight starter sounds with print artwork](images/board.png)

**Graphite** suits lower light. The waveform style shows the decoded envelope, and Plain drops the large illustration. Theme, artwork and accent are independent. Changing a theme updates shared brushes. Only visible pads and a small scroll margin have WPF visuals. The audio callback is separate from all of this work.

![Graphite with waveform pads](images/theme-graphite.png)

## Validation still needed

Run the [desktop tests](../tests/DesktopUiTests.cs) to inspect the rendered views. The harness detects cropped label bottoms, overflowing critical buttons, inaccessible pad names and excessive grid realization. Its library and MIDI messages are synthetic.

For a real usability study, recruit first-time users, a streamer, a keyboard-only user and a low-vision participant. Ask them to audition a sound privately, send one cue on a test call, stop it, return to Clean and organize two boards. Alternate the starting style and language across participants. Record time to first success, accidental sends, help requests, mistaken preview/send clicks and which layout they would keep. An accidental send is a release blocker. Keep the results separate from the source research.

## The 0.2 iteration

The left rail now gives performance lists a dedicated shortcut. Less frequent tools such as library maintenance and OBS live inside Preferences. The scroll indicator stays narrow until the pointer reaches it. The entire track remains interactive. Screen tests include live resizing to a narrow setlist view. That transition caught a negative illustration width, now clamped while the layout settles. A screenshot test verifies geometry. A first-time operator still has to judge whether those controls feel easy to reach.

## Controls under pressure

[Live’s launch modes](https://www.ableton.com/en/manual/launching-clips/) and [Logic’s loop controls](https://support.apple.com/en-asia/guide/logicpro/lgcpb461e752/mac) distinguish a press from a hold and a second press. In Relay the five timing choices each show their behavior before assignment. Assigning double tap costs an extra press, so ordinary triggers never wait on it. [Windows keyboard guidance](https://learn.microsoft.com/en-us/windows/apps/develop/input/keyboard-accelerators) supports keeping keyboard access visible and preserving familiar editing controls. The five favorite voices give users a small working set, with Clean fixed at the start and the full bank in Voice studio.

Try two tasks in a private rehearsal. Can someone find a single playing copy, solo it and return to the board without stopping the live original? Can someone replace a preset in the narrow voice row without activating that voice? Time each attempt, count unintended sends and ask the participant which label first confused them. Automated layout checks cannot answer those questions.

## Make the first action clear

In 0.4 the signal panel starts with the selected path and a connection instruction. Once connected it replaces that explanation with measured values. [Ableton’s CPU meter guide](https://help.ableton.com/hc/en-us/articles/360019151379-Live-s-CPU-Meter) explains why time available per audio block matters. Relay keeps that measurement next to the block period and reports late work separately, even if the median looks good.

Two [clipping](https://www.reddit.com/r/voicemod/comments/17hbdkm) and [recorder shortcut](https://www.reddit.com/r/voicemod/comments/1no46gy) requests describe wanting to capture a phrase while staying in a game. **Save recent audio** spends one gesture on an already enabled rolling buffer. An accidental press cannot turn on recording. Relay adds a private draft with no playback. Test this in the foreground and from a game after explicitly enabling global shortcuts.

[Logic’s Stem Splitter](https://support.apple.com/en-mz/guide/logicpro/lgcp61bae908/mac) offers instrument choices before processing. Relay presents only methods that fit a short clip and separates setup, progress and private comparison. Check whether a new user can recover a noisy phrase and compare the discarded layer while keeping the original. Test with and without model files installed.

## Checking the signal at two points

A [person using a soundboard](https://www.reddit.com/r/VoiceMeeter/comments/yncflg) described a chat mix that carried unexpected sources. [Ableton’s routing guide](https://www.ableton.com/en/live-manual/11/routing-and-i-o/) illustrates the difference between listening to an input and listening to a processed output. Relay labels two separate taps, shows which one will be recorded and makes a busy B1 a reason to stop. Nothing plays automatically. **Disarm output** separates audition from live playback. The same panel can compare a mono receiver or speech gate.

Test whether a first-time user can find a sound that only appears after the master fader, identify the affected bus and discard both takes. Repeat with the receiver in use and confirm the person understands why the app stopped. The [Windows capture API](https://learn.microsoft.com/en-us/windows/desktop/api/audioclient/nf-audioclient-iaudiocaptureclient-getbuffer) reports gaps and discontinuities. The panel discards incomplete takes to avoid suggesting that an apparent dropout originated in a user’s voice effect.

## Balance a board without destroying a mix

[Adobe Audition’s matching workflow](https://helpx.adobe.com/audition/desktop/editing-audio-files/match-loudness.html) separates scanning from correction. [EBU guidance for short-form audio](https://tech.ebu.ch/publications/r128s1) also considers short-term peaks in loudness. Relay keeps **Scan sounds** separate from **Apply gains**, shows the proposed level next to the current level and makes every proposed change reversible. A short stinger and a repeated ambience use different measurement windows. The [meter](Loudness.md) and [suggestion rules](Matching.md) explain the tradeoffs.

An early result screen put all its controls above the first sound. In a short window, none of the proposed gains was visible. The current view collapses the settings after a scan and keeps the selected target in sight. People can return to it with the sliders button. Test whether a first-time user can find an outlier, listen privately, skip it and undo the rest of the batch. Count unintended sends, time to the first comparison and how many users can tell a gain change from an output estimate.

## Keep recording actions in reach

A take from a fast game shortcut and a three-second voice audition have different lifetimes. **Capture** keeps quick save as its default and offers a review step with the existing waveform editor. Closing that review leaves the take available. **Try my voice** always discards on close. It keeps both the source and output selection unchanged.

The first short-window layout pushed the headphone preview below the fold. Review now keeps preview, stop, save and discard together at the bottom. The [simulation screenshot](images/review.png) shows an app recording made by the test helper. The rehearsal panel shows **Audio setup** before a route is ready, **Disarm output** when live and **Record 3 seconds** once configured. It then replaces those controls with playback and discard actions.

For a first-use trial, give someone a recorded sentence with two extra words and ask them to keep just the middle. Confirm that they hear the chosen range, save only that range and can identify the destination board. Next ask them to audition a phrase without making a pad. Check the library afterwards and ask which path they expect to keep a take after closing the panel.
