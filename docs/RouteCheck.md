# Check B1

This page describes the passive check. The separate **Mix check** button opens a [recording panel](Receiver.md). Selecting a source does not start recording. Only the record button starts a take.


Open **Audio setup → Check B1** in Relay. The panel asks Windows for a fresh snapshot of the Voicemeeter Out B1 recording endpoint. It works while Relay is disconnected. It does not attach to Voicemeeter, arm the board or change any device settings.

- **Client processes** counts distinct process IDs Windows can identify among active capture sessions.
- **Active sessions** counts the sessions reported as active. One application may create several. Processes shared by one session and clients added during enumeration can make the numbers incomplete. A partial snapshot means at least one endpoint, session or process could not be fully identified. Relay does not display process names or IDs.
- **Peak · 1 s** is optional. Press it to query the Windows endpoint meter for about one second. The panel shows the highest reported level in dBFS. A zero reading can indicate silence or an idle endpoint. Some devices expose no usable level meter. The helper does not open a capture stream, play a test tone, keep samples or write an audio file.

**A count of zero is not a privacy guarantee.** Windows can omit recently started sessions. An active session also cannot establish that a specific call is transmitting or that another person can hear it. Use a hardware mic mute or the relevant Voicemeeter master mute for privacy.

If no endpoint is found, check that the B1 capture device is enabled. The check looks for **Voicemeeter Out B1** with an optional Windows device suffix and the older **Voicemeeter Output (VB-Audio Voicemeeter VAIO)** label. A renamed or localized device may not match. If several active devices match, Relay reports the ambiguity and does not choose one.

For an end-to-end check, select Voicemeeter Out B1 in the receiving application's microphone settings and watch its own input meter in a private test. If the Windows meter moves while the application meter stays quiet, check the selected input, voice activation, suppression and push-to-talk options. The Windows meter is separate from the pre-master meter inside Relay.

## Implementation and tests

The [native helper](../native/codec/RouteCheck.cpp) reads active capture endpoint properties and uses Microsoft's [session enumerator](https://learn.microsoft.com/en-us/windows/win32/api/audiopolicy/nf-audiopolicy-iaudiosessionmanager2-getsessionenumerator) and [session process IDs](https://learn.microsoft.com/en-us/windows/win32/api/audiopolicy/nf-audiopolicy-iaudiosessioncontrol2-getprocessid). Only an explicit peak request invokes the [endpoint meter](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nf-endpointvolume-iaudiometerinformation-getpeakvalue). The [panel](../desktop/RouteCheck/RouteCheck.cs) runs the helper off the UI thread with a 4.5-second deadline. Closing the panel cancels the request. Simulation mode uses generated reports for both controls.

~~~powershell
.\native\build.ps1 -Config Test
.\tests\RouteCheckTests.ps1
~~~

The [test harness](../tests/RouteCheckTests.cs) uses fixtures exclusively. It covers shared clients, inactivity, peak selection, empty readings, missing meters, partial results, missing or ambiguous endpoints, malformed output, decimal locales and cancellation. The fixture suite passed. A separate read-only **--status** query succeeded under an ordinary Windows account. The optional physical peak check was not run.
