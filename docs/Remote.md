# Remote control

Relay has two independent switches. **Pair a phone** opens an encrypted connection on one private network address. **Start bridge** is for a browser on the PC, Stream Deck or [Android over USB](#android-over-usb). Both start off every time. Neither can connect your audio devices, unmute or arm the output.

## Run a set from your phone

Pair the phone first. To try the controls privately, choose a headphones-only route and keep the volume low. Enable local playback, open **Setlists** on the PC and start a list with **Live**. See [the full walkthrough](Handbook.md#run-a-set-from-your-phone).

![Phone preview with an active setlist, two requests and pad actions](images/set-phone.png)

The two lines below the voice shortcuts show the current and next sounds. If you have requested two extra sounds, **+2** appears beside the next one. **Skip** moves ahead. **Finish** takes the outro if you have one. **Stop set** ends the setlist, including its bed. A sound you started separately can keep playing. The bottom **Stop sounds** control stops all sounds.

The phone shows **Headphones only**, **B1 active**, **Output active** or **Simulation** while enabled. A mute, disconnected route or audio error takes priority. A pad displays its next action while it plays. **Wait** means a one-shot is still running. **Toggle** switches each paused copy to playing and each running copy to paused.

## Recover a voice

If the voice field says **Speech muted** or **Radio fallback**, open **Mic voice** and select the effect again. **Clean** sends your normal voice when live. The warning applies to speech. Use **Stop** to end playing sounds.

The state response adds `voiceState`. A value of `waiting` indicates locked speech during preparation or a failed selection, `paused` indicates a paused effect with Voice lock, and `fallback` indicates a paused effect with the radio substitute. Use the existing `voice` index for the selected effect when `voiceState` is `ready` or absent. Check the route and mute flags separately.

## Pair a phone on Wi-Fi

1. Put the phone and PC on the same trusted private network. The PC may use Ethernet. Stay off guest Wi-Fi. Leave live output off while pairing.
2. Click the **phone** icon, or open **Preferences → Remote control → Pair a phone**. Select the PC address for that network. Choose **Start pairing**. You can cancel or leave the panel while Relay prepares the session. Relay listens on that address on TCP port 47633. It leaves Windows Firewall settings alone.
3. Scan the QR code with your phone camera or type the complete HTTPS address into a browser. The QR contains only the address. A new temporary, self-signed certificate identifies each session. The browser may show an untrusted-site warning.
4. **Before sharing any code**, view the certificate details in the browser. Compare the entire SHA-256 fingerprint with the one in Relay. Ignore spaces and separators. If the certificate differs, details are unavailable or the browser blocks the connection, cancel pairing. Leave certificate trust and browser protections unchanged. You can still use the local bridge or the USB route.
5. On the PC, press **Show code**. Type the eight digits into the verified page and tap **Connect**. Relay hides the code once the phone connects. Codes expire in two minutes or after five incorrect eight-digit attempts. Use **Cancel pairing** and start again for a new code.
6. On the PC, connect the chosen route and enable live output when ready. The controller follows the soundboard’s colors and artwork. Tap a pad to fire it, or press and hold a Hold pad. Use the big voice selector for all 26 choices, the three shortcuts for desktop favorites or **Clean** to return to your unprocessed voice. Search scans the library by pad name. The half-filled circle changes appearance.
7. Use **Stop sounds** to end playback. **Mute** turns the send off. Only the PC can turn it back on. **Disconnect** on the phone releases held controls. **Revoke access** on the PC ends this session without interrupting the local bridge. Closing the panel leaves the phone connected.

**If nothing opens**, check the complete address and confirm that the phone is using Wi-Fi on the same IPv4 subnet. Guest isolation, network separation, a firewall or an expired session can prevent access. Only use networks that allow this connection. Leave port forwarding off. Simulation shows a loopback address that works only on this computer.

**What's shared** includes pad names, playback status, art and voice choices. No microphone audio, profile files or local paths go to the phone. The session token stays in the page’s memory. Reloading requires fresh pairing. After an abrupt loss of contact, holds expire in about four seconds. The phone listener closes after two minutes without authenticated requests, after eight hours in total or when Relay exits. One-shots, toggled loops and manually chosen voices continue until stopped or changed.

**Compatibility** depends on the browser’s certificate viewer and support for pointer events and JavaScript. The test uses an encrypted loopback connection with touch emulation. A physical phone and the Windows network prompt are separate field checks. See [Apple’s certificate guidance](https://support.apple.com/en-ca/102279) and [OWASP’s TLS guidance](https://cheatsheetseries.owasp.org/cheatsheets/Transport_Layer_Security_Cheat_Sheet.html) for background.

With Potato strip 1 muted, enable [Pads only](Handbook.md#play-pads-while-your-mic-strip-is-muted) on the desktop before triggering sounds remotely. The browser shows **B1 · Pads only** and disables the voice selector. Voice commands from other controllers also fail in this mode. A remote can still stop sounds or mute the send. Only the desktop can authorize a new session.

## Pair a controller

1. Open **Preferences → Remote control → Start bridge**. Relay binds only to the IPv4 loopback address on this computer. If the port is occupied, the bridge stays off.
2. Select **Open controller** or visit [http://127.0.0.1:47632](http://127.0.0.1:47632) on this PC. Choose **Show / hide** to read the token or **Copy token** to paste it into the controller. Treat this token like a password. Clear clipboard history if you use Copy.
3. Enter the token in the browser or the Stream Deck property inspector. Use the same token for this session. Keep it out of URLs, logs and screenshots.
4. Connect and arm live output in Relay itself when you are ready. With a microphone channel confirmed, the remote voice menu changes the active voice. A pad press uses its normal playback settings. Releasing a Hold or Hold loop pad ends that press. A quick touch selects a pad, while a longer stationary touch begins a hold. The first 150 ms allow a scroll gesture.
5. **Stop sounds** stops playback and previews. **Mute** cannot turn the microphone back on. **Disconnect** on the phone releases its held pads. To revoke access for every client, select **Stop bridge** on the PC or quit Relay. Closing the settings panel keeps the session open. Starting it again creates a fresh token.

A paired client can read all pad names and voice choices. It can trigger live sounds when armed, stop existing playback and mute. Remote requests cannot choose devices, start recording, enable output, unmute, upload files or run commands. Disconnect releases held controls. One-shots, toggled loops and manually selected voices follow normal desktop behavior. Use **Stop sounds** for active loops.

### Android over USB

If you already use [Android Debug Bridge](https://developer.android.com/tools/adb) with an authorized USB device, forward a single loopback port using [Android's reverse forwarding](https://developer.android.com/develop/ui/views/layout/webapps/access-local-server).

~~~powershell
adb reverse tcp:47632 tcp:47632
~~~

Open the same [local address](http://127.0.0.1:47632) in the phone browser. Type the token from the PC. No account or LAN connection is required. Relay does not install ADB, configure a device or change firewall rules. Remove the forwarding when finished.

~~~powershell
adb reverse --remove tcp:47632
~~~

## Local controller protocol

Use HTTP/1.1 at exactly `http://127.0.0.1:47632`. Each request uses its own connection. Only the two public controller assets, `/` and `/controller.js`, are available without authorization. Both contain static application code with no session token or pad metadata.

Send `Authorization: Bearer <token>` on every API request. The token is 32 uppercase hexadecimal characters. Give each independent client an `X-Relay-Client` header such as `deck.42` or `web.17`. Omitting it uses a shared default client. Client and source names must be 1–64 ASCII letters, digits, periods, underscores or hyphens. Use a fresh source per press. Send no request body. Host must match `127.0.0.1:47632`. The optional Origin must match the exact HTTP origin.

| Endpoint | Behavior |
|---|---|
| GET `/v1/state` | Returns the current state and refreshes this client's held-pad timeout |
| POST `/v1/down?id=12&source=key.42` | Press the pad with stable decimal ID 12 |
| POST `/v1/up?source=key.42` | Release that client's press, including a pending load |
| POST `/v1/voice?id=7` | Select Giant while armed, or use ID 0 for Clean |
| POST `/v1/stop` | Stop playback |
| POST `/v1/mute` | Request mute, including if already muted |

Example state with abbreviated lists follows.

~~~json
{"armed":true,"muted":false,"voice":0,"pads":[{"id":"12","name":"Rain","playing":false}],"voices":[{"id":0,"name":"Clean"}]}
~~~

Poll state about once per second while holding controls. Phone clients must include `X-Relay-Held` with comma-separated active sources to renew their holds. The local bridge also supports older clients that omit this header. Sending an empty header renews no holds. Missing heartbeats expire after four seconds on the desktop event loop. Clients should send explicit up requests on release, focus loss or disconnect, preserving down-before-up ordering. Another client's heartbeat does not extend a hold.

A successful POST returns `{"ok":true}` when the desktop accepts the request. Actual playback still follows cooldowns, loading deadlines and device availability. Watch state for live feedback. Expect 400 for malformed inputs, 401 for a missing or invalid token, 403 for a rejected host or origin, 404 for an unknown action or pad, 405 for a wrong method and 409 for conflicting state. Avoid automatically retrying play requests.

## Quick pads

Pick up to six sounds from any part of the library. Your phone remembers their positions until you disconnect or reload the page. These picks leave the desktop library, favorites and shortcuts unchanged.

| Choose quietly | Play |
| --- | --- |
| ![Six selected sounds above a searchable list](images/quick-choose.png) | ![Quick pads with the fixed emergency controls](images/quick-pads.png) |

1. Tap **Quick pads**. Leave output off while choosing sounds. Use **Find a sound** or **Next** to browse the library. Tap the rows in the order you want. The numbers show the positions on the grid.
2. Tap **Done**. For a first test, choose headphones only on the PC and enable local playback. To leave without applying edits, tap **Cancel**.
3. Tap **All sounds** to return to the full library. Tap **Quick pads** again to restore your grid. On short screens, use **Mic voice** to access the voices when the shortcut row is hidden.
4. To change one position, tap the pencil, remove the old sound with **×**, choose its replacement and tap **Done**. You can leave a gap. Tapping **+** in a gap opens the chooser for that position. If the desktop removes a pad, its old position becomes unavailable. The others stay put.
5. To clear the grid, remove every pick with the pencil and tap **Done**. **Disconnect** or reloading also clears the picks. No browser storage is needed.

### Touch and hold

Ordinary touch pads start on lift. Dragging to scroll cancels a pending tap. A stationary finger starts a **Hold** pad after 150 ms. A brief tap on a Hold pad sends a press and release together. While holding, you can use another finger on **Stop sounds**, **Mute** or a voice shortcut. A shortcut changes the voice without releasing your pad. Stop and Mute release held and pending presses. If a pressed pad disappears, the controller releases its press.

## Phone transport

The [listener](../desktop/Remote/Phone.cs) accepts clients on the selected private subnet only. The HTTPS server uses TLS 1.2 with a session-specific RSA certificate. The phone posts its code in an `X-Relay-Code` header and its random client identifier to `/v1/pair`. Success returns a one-session bearer token. Later requests need the same client and peer address. In each one-second window Relay accepts 40 authenticated requests and reserves eight more for releasing a hold, stopping, muting or leaving. A 429 response means the client should slow down. Wait before refreshing state and never replay a pad press automatically. The phone stays paired. The authorization check runs again when dispatching on the desktop. `POST /v1/leave` revokes the phone. The loopback bridge remains independent.

The browser requests 24 pads at a time with zero-based `X-Relay-Page`. The optional `X-Relay-Search` header contains a URL-encoded name fragment up to 64 decoded characters. The result includes a Boolean `more`. Existing local integrations can omit both headers to keep the original full state.

For Quick pads, an authenticated `GET /v1/state` may include `X-Relay-Pads` with one to six unique positive decimal pad IDs separated by commas, such as `17,4,91`. Omit leading zeros, spaces and signs. Omit the page or set it to zero. Leave search empty. The response includes the requested pads in order, omits deleted IDs and sets `more` to false. The browser maps IDs back to their original slots. This request never starts playback.

## Reading performance state

The authenticated state includes an `output` category (`headphones`, `b1`, `output`, `simulation`, `disconnected` or `fault`). Always check `armed`, `muted`, `stripMuted` and `padsOnly` before enabling buttons. A pad’s `action` describes its playback mode. Other rules such as a cooldown still apply.

`transport` is null outside an enabled, non-private setlist. During a performance it contains the current and next pad names, queued request count, stage, Skip and Finish availability and an opaque `id`. Send an authenticated POST to `/v1/set/skip?id=…`, `/v1/set/finish?id=…` or `/v1/set/stop?id=…` with that exact ID. A changed order, a new cue or a replacement run can return 409. Refresh state and let the performer decide. Never retry a tap automatically. Rehearsals expose no setlist transport. The bridge has no command to start a setlist.

## Verify

After building the native binaries, stop any active bridge and run the test from the project root. Add Node 22 or newer to exercise both JavaScript clients.

~~~powershell
.\tests\RemoteTests.ps1 -RequireWeb
.\tests\PhoneTests.ps1
# Optional with Playwright, Node and Chromium available
.\tests\PhoneTests.ps1 -BrowserScript tests/PhoneWeb.cjs
~~~

This test starts a temporary local listener and synthetic audio host. It checks request validation, per-client holds, expiration, scene release, voice controls, mute-only behavior, stop and token rotation. The Node test runs the served JavaScript in a DOM fixture and the Stream Deck plugin against the same HTTP bridge. These checks do not measure USB forwarding, physical Stream Deck hardware or a mobile browser.
