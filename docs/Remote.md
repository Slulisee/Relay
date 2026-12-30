# Remote control

Use a local browser, a Stream Deck action or an Android phone over a USB debugging connection to trigger Relay. Relay must already be running. The bridge starts **off** on each launch. Enabling it does not connect audio, unmute or arm live output.

With Potato strip 1 muted, enable [Pads only](Handbook.md#play-pads-while-your-mic-strip-is-muted) on the desktop before triggering sounds remotely. The browser shows **B1 · Pads only** and disables the voice selector. Voice commands from other controllers also fail in this mode. A remote can still stop sounds or mute the send. Only the desktop can authorize a new session.

## Pair a controller

1. Open **Preferences → Remote control → Start bridge**. Relay binds only to the IPv4 loopback address on this computer. If the port is occupied, the bridge stays off.
2. Select **Open controller** or visit [http://127.0.0.1:47632](http://127.0.0.1:47632) on this PC. Choose **Show / hide** to read the token or **Copy token** to paste it into the controller. Treat this token like a password. Clear clipboard history if you use Copy.
3. Enter the token in the browser or the Stream Deck property inspector. Use the same token for this session. Keep it out of URLs, logs and screenshots.
4. Connect and arm live output in Relay itself when you are ready. With a microphone channel confirmed, the remote voice menu changes the active voice. A pad press uses its normal playback settings. Releasing a Hold or Hold loop pad ends that press. A quick touch selects a pad, while a longer stationary touch begins a hold. The first 150 ms allow a scroll gesture.
5. **Stop sounds** stops playback and previews. **Mute only** cannot turn the microphone back on. **Disconnect** on the phone releases its held pads. To revoke access for every client, select **Stop bridge** on the PC or quit Relay. Closing the settings panel keeps the session open. Starting it again creates a fresh token.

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

## Controller protocol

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

Poll state about once per second while holding controls. A client can optionally include `X-Relay-Held` with comma-separated active sources. Sending an empty header renews no holds. Missing heartbeats expire after four seconds on the desktop event loop. Clients should send explicit up requests on release, focus loss or disconnect, preserving down-before-up ordering. Another client's heartbeat does not extend a hold.

A successful POST returns `{"ok":true}` when the desktop accepts the request. Actual playback still follows cooldowns, loading deadlines and device availability. Watch state for live feedback. Expect 400 for malformed inputs, 401 for a missing or invalid token, 403 for a rejected host or origin, 404 for an unknown action or pad, 405 for a wrong method and 409 for conflicting state. Avoid automatically retrying play requests.

## Verify

After building the native binaries, stop any active bridge and run the test from the project root. Add Node 22 or newer to exercise both JavaScript clients.

~~~powershell
.\tests\RemoteTests.ps1 -RequireWeb
~~~

This test starts a temporary local listener and synthetic audio host. It checks request validation, per-client holds, expiration, scene release, voice controls, mute-only behavior, stop and token rotation. The Node test runs the served JavaScript in a DOM fixture and the Stream Deck plugin against the same HTTP bridge. These checks do not measure USB forwarding, physical Stream Deck hardware or a mobile browser.
